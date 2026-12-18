using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Data;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MimeKit;
using Trynet.Api.Graph;

namespace Trynet.Api.Mail;

public sealed class GraphMailboxReader(HttpClient httpClient, IGraphUserToken userToken, IOptions<MailOptions> options, TrynetDbContext? db = null)
    : IMailboxReader
{
    public async Task<MailboxReadResult> ReadInboxAsync(DateTimeOffset receivedFrom, int maxMessages, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxMessages);
        var token = userToken.GetAccessToken();
        var mailbox = Uri.EscapeDataString(options.Value.Mailbox);
        var from = receivedFrom.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        var listUrl = $"users/{mailbox}/mailFolders/inbox/messages" +
            $"?$filter=receivedDateTime ge {from}&$orderby=receivedDateTime asc" +
            $"&$select=id,receivedDateTime&$top={maxMessages + 1}";

        var known = db is null ? new HashSet<string>() : (await db.MailMessages
            .Where(m => m.ReceivedAt >= receivedFrom).Select(m => m.SourceMessageId).ToListAsync(ct)).ToHashSet();
        var listed = new List<(string Id, DateTimeOffset ReceivedAt)>();
        string? next = listUrl;
        var pages = new HashSet<string>();
        while (next is not null && listed.Count <= maxMessages)
        {
            if (!pages.Add(next)) throw new MailboxUnavailableException(MailboxFailure.RepeatedPage);
            using var list = (await SendAsync(next, token, ct))!;
            await using var stream = await list.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            listed.AddRange(json.RootElement.GetProperty("value").EnumerateArray()
                .Select(m => (Id: m.GetProperty("id").GetString()!, ReceivedAt: m.GetProperty("receivedDateTime").GetDateTimeOffset()))
                .Where(m => !known.Contains(m.Id)));
            next = json.RootElement.TryGetProperty("@odata.nextLink", out var link) ? link.GetString() : null;

            if (next is not null && (!Uri.TryCreate(next, UriKind.Absolute, out var page)
                || page.Scheme != "https" || page.Host != httpClient.BaseAddress!.Host || !page.IsDefaultPort || page.UserInfo.Length > 0
                || page.Fragment.Length > 0))
                throw new MailboxUnavailableException(MailboxFailure.InvalidNextLink);
        }

        var messages = new List<MailboxMessage>();
        foreach (var (id, receivedAt) in listed.Take(maxMessages))
        {
            messages.Add((await LoadMessageAsync(mailbox, id, receivedAt, token, allowMissing: false, ct))!);
        }

        return new MailboxReadResult(messages, listed.Count > maxMessages);
    }

    public Task<MailboxMessage?> ReadMessageAsync(string sourceMessageId, DateTimeOffset receivedAt, CancellationToken ct) =>
        LoadMessageAsync(
            Uri.EscapeDataString(options.Value.Mailbox), sourceMessageId, receivedAt, userToken.GetAccessToken(), allowMissing: true, ct);

    private async Task<MailboxMessage?> LoadMessageAsync(
        string mailbox, string id, DateTimeOffset receivedAt, string token, bool allowMissing, CancellationToken ct)
    {
        using var mime = await SendAsync($"users/{mailbox}/messages/{Uri.EscapeDataString(id)}/$value", token, ct, allowMissing);
        if (mime is null)
        {
            return null;
        }

        await using var stream = await mime.Content.ReadAsStreamAsync(ct);
        var message = await MimeMessage.LoadAsync(stream, ct);
        return MimeMailboxMessage.From(message, id, receivedAt);
    }

    private async Task<HttpResponseMessage?> SendAsync(string relativeUrl, string token, CancellationToken ct, bool allowMissing = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
        request.Headers.Authorization = new("Bearer", token);

        HttpResponseMessage response;
        try
        {
            response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new MailboxUnavailableException(ex is TaskCanceledException ? MailboxFailure.Timeout : MailboxFailure.Network);
        }

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = response.StatusCode;
        response.Dispose();
        if (allowMissing && status == HttpStatusCode.NotFound)
        {
            return null;
        }

        throw status switch
        {
            HttpStatusCode.Unauthorized => new GraphLoginRequiredException(),
            HttpStatusCode.Forbidden or HttpStatusCode.NotFound => new MailboxAccessDeniedException(options.Value.Mailbox),
            _ => new MailboxUnavailableException(MailboxFailure.Http, (int)status),
        };
    }
}
