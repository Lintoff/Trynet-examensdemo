using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Trynet.Api.Ai;
using Trynet.Api.Data;
using Trynet.Api.Mail.Parsers;
using Trynet.Api.Sources;
using Trynet.Api.Events;
using Microsoft.Extensions.Logging.Abstractions;

namespace Trynet.Api.Mail;

public sealed class MailAiImportService(TrynetDbContext db, AssignmentIngestService ingest,
    IMailExtractionClient client, IEnumerable<IMailAssignmentParser> legacyParsers,
    ILogger<MailAiImportService>? logger = null, TrynetEventRecorder? events = null)
{
    public async Task<MailImportResult> ImportAsync(IReadOnlyList<MailboxMessage> messages, CancellationToken ct)
    {
        int interpreted = 0, failed = 0, skipped = 0, created = 0, updated = 0, ignored = 0, partial = 0, aiErrors = 0;
        var subjects = new List<string>();
        var partialSubjects = new List<string>();
        var reasons = new List<string>();
        var partialReasons = new List<string>();
        var handled = new HashSet<string>();
        var elapsed = Stopwatch.StartNew();
        bool hasMore = false;
        foreach (var message in messages)
        {
            ct.ThrowIfCancellationRequested();
            var hash = MailMessageEntity.HashMessageId(message);
            if (!handled.Add(hash)) { skipped++; continue; }
            var row = await db.MailMessages.SingleOrDefaultAsync(m => m.MessageIdHash == hash, ct);

            if (row?.Status is MailInterpretationStatus.Interpreted or MailInterpretationStatus.Ignored
                or MailInterpretationStatus.PartiallyInterpreted) { skipped++; continue; }

            if (elapsed.Elapsed > TimeSpan.FromSeconds(90)) { hasMore = true; break; }

            var forwarded = ForwardedMail.Find(message.TextBody);
            var sender = forwarded?.SenderAddress ?? message.FromAddress;
            var domain = MailMessageEntity.SenderDomainOf(sender);
            var parser = forwarded is null || domain is null ? null : legacyParsers.FirstOrDefault(p => p.Handles(domain));
            var parsed = parser is null ? [] : parser.Parse(forwarded!, message.ReceivedAt);
            var mapped = new List<(AssignmentSource Source, FetchedAssignment Item)>();
            var parserName = parser?.Name;
            MailExtraction extraction = new("Tolkad", false, "", []);
            bool aiError = false, invalid = false, unreadable = false;
            if (parsed.Count > 0)
            {

                mapped.AddRange(parsed.Select(item => (parser!.Source, item)));
            }
            else
            {
                parserName = MailExtractPrompt.Version;
                var input = MailAiInput.Build(message);
                forwarded = ForwardedMail.Find(input);
                sender = forwarded?.SenderAddress ?? message.FromAddress;
                domain = MailMessageEntity.SenderDomainOf(sender);
                try
                {
                    if (input.Length > MailAiInput.MaxCharacters || string.IsNullOrWhiteSpace(message.TextBody) && string.IsNullOrWhiteSpace(message.HtmlBody))
                    { extraction = new("Kunde inte tolkas", false, "", []); unreadable = true; }
                    else extraction = await client.ExtractAsync(input, ct);
                }
                catch (Exception ex) when (ex is AiClientException or HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
                {

                    extraction = new("Kunde inte tolkas", false, "", []); aiError = true; aiErrors++;
                }
                foreach (var item in extraction.Assignments)
                {
                    var mappedItem = Map(item, input, message, domain, forwarded);
                    if (mappedItem is { } valid) mapped.Add(valid); else invalid = true;
                }
            }
            mapped = mapped.DistinctBy(x => (x.Source, Assignment.ComputeSourceRef(x.Source, x.Item.NativeId, x.Item.Url, x.Item.Title, x.Item.Location).Value)).ToList();
            var status = mapped.Count > 0
                ? extraction.Partial || invalid ? MailInterpretationStatus.PartiallyInterpreted : MailInterpretationStatus.Interpreted
                : extraction.Status == "Inget uppdrag" && !invalid ? MailInterpretationStatus.Ignored : MailInterpretationStatus.NotInterpreted;

            await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
            var ids = new HashSet<Guid>();
            foreach (var group in mapped.GroupBy(x => x.Source))
            {
                var fetched = group.Select(x => x.Item).ToList();

                var existing = await db.Assignments.Where(a => a.Source == group.Key).ToListAsync(ct);
                for (var i = 0; i < fetched.Count; i++)
                {
                    var f = fetched[i];
                    var key = Assignment.ComputeSourceRef(group.Key, f.NativeId, f.Url, f.Title, f.Location).Value;
                    var old = existing.SingleOrDefault(a => a.SourceRef == key);
                    if (old is not null) fetched[i] = f with { Url = f.Url ?? old.Url, Company = f.Company ?? old.Company,
                        Location = f.Location ?? old.Location, Description = f.Description ?? old.Description };
                }
                var result = await ingest.IngestAsync(group.Key, fetched, ct);
                created += result.Created; updated += result.Updated;
                var keys = fetched.Select(f => Assignment.ComputeSourceRef(group.Key, f.NativeId, f.Url, f.Title, f.Location).Value).ToArray();
                foreach (var id in await db.Assignments.Where(a => a.Source == group.Key && keys.Contains(a.SourceRef)).Select(a => a.Id).ToListAsync(ct)) ids.Add(id);
            }
            var now = DateTimeOffset.UtcNow;
            if (row is null)
            {
                row = MailMessageEntity.Create(message, status, parserName, ids.Count, now, sender);
                db.MailMessages.Add(row);
            }
            var previousIds = await db.AssignmentMailRefs.Where(x => x.MailMessageId == row.Id).Select(x => x.AssignmentId).ToListAsync(ct);
            row.Status = status; row.Parser = parserName;
            row.SenderDomain = domain; row.ImportedAt = now;
            row.Subject = status is MailInterpretationStatus.NotInterpreted or MailInterpretationStatus.PartiallyInterpreted
                ? message.Subject[..Math.Min(message.Subject.Length, MailMessageEntity.SubjectMaxLength)] : null;
            row.AssignmentCount = ids.Union(previousIds).Count();
            foreach (var id in ids.Except(previousIds))
                db.AssignmentMailRefs.Add(new AssignmentMailRefEntity { MailMessageId = row.Id, AssignmentId = id });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            ingest.NotifyCommitted();

            var reason = aiError ? "AI-tolkningen kunde inte slutföras – provas igen vid nästa tryck."
                : unreadable ? "Mejlet är tomt eller för långt för att läsas."
                : !string.IsNullOrWhiteSpace(extraction.Issue) ? Shorten(extraction.Issue.Trim())
                : invalid ? "Ett uppdrag i mejlet kunde inte sparas." : "";

            if (status is MailInterpretationStatus.NotInterpreted or MailInterpretationStatus.PartiallyInterpreted)
            {
                var notInterpreted = status == MailInterpretationStatus.NotInterpreted;
                var eventReason = !notInterpreted ? null
                    : aiError ? TrynetEventReasons.AiError
                    : unreadable ? TrynetEventReasons.Unreadable
                    : invalid ? TrynetEventReasons.InvalidAssignment
                    : TrynetEventReasons.NoAssignment;
                await (logger ?? NullLogger<MailAiImportService>.Instance).LogEventAsync(events,
                    new TrynetEvent(notInterpreted ? TrynetEventCodes.MailNotInterpreted : TrynetEventCodes.MailPartial)
                    { MailMessageId = row.Id, Reason = eventReason }, null,
                    "Mejl {MailMessageId} tolkades inte helt ({Status}, {Reason})", row.Id, status, eventReason);
            }
            switch (status)
            {
                case MailInterpretationStatus.Interpreted: interpreted++; break;
                case MailInterpretationStatus.Ignored: ignored++; break;
                case MailInterpretationStatus.PartiallyInterpreted: partial++; partialSubjects.Add(row.Subject ?? "(utan ämne)"); partialReasons.Add(reason); break;
                default: failed++; subjects.Add(row.Subject ?? "(utan ämne)"); reasons.Add(reason); break;
            }

            if (aiError) { hasMore = true; break; }
        }
        return new(interpreted, failed, skipped, created, updated, subjects, ignored, partial, partialSubjects, aiErrors, hasMore, reasons, partialReasons);
    }

    public const int ReasonMaxLength = 300;
    private static string Shorten(string text) => text.Length <= ReasonMaxLength ? text : text[..ReasonMaxLength];

    internal (AssignmentSource Source, FetchedAssignment Item)? Map(MailExtractedAssignment a, string input,
        MailboxMessage message, string? domain, ForwardedMail? forwarded)
    {
        var evidence = MailAiInput.Normalize(input);
        bool Present(string text) => evidence.Contains(MailAiInput.Normalize(text), StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(a.Title) || a.Title.Length > 1000) return null;
        string? url = null;
        if (!string.IsNullOrWhiteSpace(a.Url))
        {
            var candidate = SafeLinks.UnwrapUrl(a.Url.Trim());
            if (Present(candidate) && Uri.TryCreate(candidate, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && uri.UserInfo.Length == 0 && !IsPersonalLink(uri)) url = candidate;
        }
        string? reference = string.IsNullOrWhiteSpace(a.Reference) || !Present(a.Reference) ? null : Empty(a.Reference.Trim().TrimStart('#'));
        var source = domain switch { "demosourcej.invalid" => AssignmentSource.DemoSourceJ, "demosourcek.invalid" => AssignmentSource.DemoSourceK, _ => AssignmentSource.Mail };
        if (source == AssignmentSource.DemoSourceK && url is not null)
        {
            var link = DemoSourceKMailParser.DemoSourceLJobLink(url);
            if (link.Url is not null) { url = link.Url; reference = link.JobId; }
        }
        var f = new FetchedAssignment(reference, url, a.Title.Trim(), Empty(a.Company), Empty(a.Description), Empty(a.Location),
            message.ReceivedAt, true, Empty(a.Broker) ?? domain);

        var oldParser = legacyParsers.FirstOrDefault(p => p.Handles(domain ?? ""));
        var old = forwarded is null || oldParser is null ? [] : oldParser.Parse(forwarded, message.ReceivedAt);
        var identity = reference is not null ? old.FirstOrDefault(x => x.NativeId == reference)
            : url is not null ? old.FirstOrDefault(x => x.Url == url) : null;
        if (reference is null && url is null)
        {
            var titled = old.Where(x => MailAiInput.Normalize(x.Title).Equals(MailAiInput.Normalize(a.Title), StringComparison.OrdinalIgnoreCase)).ToList();
            if (titled.Count == 1) identity = titled[0];
        }
        if (identity is not null)
        {
            var key = Assignment.ComputeSourceRef(source, identity.NativeId, identity.Url, identity.Title, identity.Location).Value;
            f = f with { NativeId = key };
        }
        if (source == AssignmentSource.Mail)
        {

            var demosourcem = url is null ? null : DemoSourceMRequestId(new Uri(url));
            var scope = demosourcem is not null ? "demosourcem.invalid" : domain ?? "unknown:" + MailMessageEntity.HashMessageId(message);
            var stable = demosourcem is not null ? "demosourcem:" + demosourcem
                : reference is not null ? "ref:" + reference : url is not null ? "url:" + CanonicalUrl(url)
                : "text:" + MailAiInput.Normalize(a.Title) + "|" + MailAiInput.Normalize(a.Description);
            f = f with { NativeId = Hash(scope + "|" + stable) };
        }
        if (f.NativeId?.Length > 512 || f.MailBroker?.Length > 255) return null;
        return (source, f);
    }
    private static readonly Regex DemoSourceMRequestPath = new(
        @"^/[^/]+/network/(?:partner-network/requests|requests/received)/(?<id>\d{1,12})/?$", RegexOptions.CultureInvariant);

    private static string? DemoSourceMRequestId(Uri uri) =>
        uri.Host == "app.demosourcem.invalid" && DemoSourceMRequestPath.Match(uri.AbsolutePath) is { Success: true } match
            ? match.Groups["id"].Value : null;

    private static bool IsPersonalLink(Uri uri) =>
        uri.Host == "app.demosourcen.invalid" && uri.AbsolutePath.StartsWith("/notifications/", StringComparison.Ordinal);

    private static string? Empty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string CanonicalUrl(string url)
    {
        var uri = new Uri(url);
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal);
        return uri.GetLeftPart(UriPartial.Path) + "?" + string.Join('&', query);
    }
}
