using System.Text.RegularExpressions;

namespace Trynet.Api.Mail;

public sealed record ForwardedMail(string? SenderAddress, string Subject, string Body)
{
    private static readonly Regex HeaderLine = new(
        @"^[\s ]*\*{0,2}(?<name>Från|Skickat|Datum|Till|Kopia|Ämne|Prioritet|Bilagor|From|Sent|Date|To|Cc|Subject|Importance|Attachments)\*{0,2}:\*{0,2}[ \t ]*(?<value>.*)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex Address = new(@"[^\s<>""]+@[^\s<>""]+", RegexOptions.CultureInvariant);

    public static ForwardedMail? Find(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var start = lines.Length - 1; start >= 0; start--)
        {
            if (HeaderLine.Match(lines[start]) is not { Success: true } first || !IsFrom(first.Groups["name"].Value))
            {
                continue;
            }

            string? from = null;
            string? subject = null;
            var end = start;
            for (; end < lines.Length && HeaderLine.Match(lines[end]) is { Success: true } header; end++)
            {
                var name = header.Groups["name"].Value;
                var value = header.Groups["value"].Value.Trim();
                if (IsFrom(name))
                {
                    from ??= value;
                }
                else if (name.Equals("Ämne", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Subject", StringComparison.OrdinalIgnoreCase))
                {
                    subject ??= value;
                }
            }

            if (from is not null && subject is not null)
            {
                var address = Address.Match(from);
                return new ForwardedMail(
                    address.Success ? address.Value : null, subject, string.Join('\n', lines[end..]));
            }
        }

        return null;
    }

    private static bool IsFrom(string name) =>
        name.Equals("Från", StringComparison.OrdinalIgnoreCase) || name.Equals("From", StringComparison.OrdinalIgnoreCase);
}
