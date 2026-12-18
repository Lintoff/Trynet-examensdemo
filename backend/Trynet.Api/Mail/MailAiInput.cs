using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace Trynet.Api.Mail;

public static class MailAiInput
{
    public const int MaxCharacters = 100_000;

    private static readonly Regex Invisible = new("[\u200B-\u200D\u2060\uFEFF\u00AD]", RegexOptions.CultureInvariant);

    public static string Build(MailboxMessage message)
    {
        var body = message.TextBody;
        if (string.IsNullOrWhiteSpace(body) && !string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            var doc = new HtmlParser().ParseDocument(message.HtmlBody);
            var text = new StringBuilder();
            void Append(INode node)
            {
                if (node is IText t) { text.Append(t.Data); return; }
                if (node is IElement e && e.LocalName is "script" or "style" or "head") return;
                var block = node is IElement b && b.LocalName is "p" or "div" or "br" or "li" or "tr" or "h1" or "h2" or "h3";
                if (block) text.AppendLine();
                foreach (var child in node.ChildNodes) Append(child);
                if (node is IElement a && a.LocalName == "a" && a.GetAttribute("href") is { } href)
                    text.Append(" <").Append(SafeLinks.UnwrapUrl(href)).Append('>');
                if (node is IElement td && td.LocalName is "td" or "th") text.Append(" | ");
                if (block) text.AppendLine();
            }
            Append(doc.Body ?? (INode)doc);
            body = text.ToString();
        }
        body = Invisible.Replace(SafeLinks.UnwrapAll(body ?? ""), "");
        if (!string.IsNullOrWhiteSpace(message.TextBody) && !string.IsNullOrWhiteSpace(message.HtmlBody))
        {
            var doc = new HtmlParser().ParseDocument(message.HtmlBody);
            var links = doc.QuerySelectorAll("a[href]")
                .Select(a => (Text: a.TextContent.Trim(), Url: SafeLinks.UnwrapUrl(a.GetAttribute("href")!)))
                .Where(a => !body!.Contains(a.Url, StringComparison.Ordinal))
                .Distinct().Select(a => a.Text + " <" + a.Url + ">");
            body += "\n\nLänkar i mejlets HTML-version:\n" + string.Join("\n", links);
        }

        var sender = ForwardedMail.Find(body)?.SenderAddress ?? message.FromAddress;
        return $"Ämne: {message.Subject}\nAvsändardomän: {Data.MailMessageEntity.SenderDomainOf(sender)}\n\n{body}";
    }

    public static string Normalize(string text) => Regex.Replace(text, @"\s+", " ").Trim();
}
