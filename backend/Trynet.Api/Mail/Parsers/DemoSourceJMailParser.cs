using System.Text.RegularExpressions;
using Trynet.Api.Candidates;
using Trynet.Api.Data;
using Trynet.Api.Sources;

namespace Trynet.Api.Mail.Parsers;

public sealed partial class DemoSourceJMailParser : IMailAssignmentParser
{
    public string Name => "demosourcej";

    public AssignmentSource Source => AssignmentSource.DemoSourceJ;

    public bool Handles(string senderDomain) => senderDomain == "demosourcej.invalid";

    public IReadOnlyList<FetchedAssignment> Parse(ForwardedMail mail, DateTimeOffset receivedAt)
    {
        var title = Title(mail.Subject);
        var lines = mail.Body.Split('\n').Select(line => Invisible().Replace(line, "").TrimEnd()).ToList();

        var start = StartOfAd(mail.Body.Split('\n'));
        var end = start;
        while (end < lines.Count && !IsEndOfAd(lines[end].Trim()))
        {
            end++;
        }

        var description = Description(lines[start..end]);
        if (title.Length == 0 || description is null)
        {
            return [];
        }

        var reference = lines.Skip(end)
            .Select(line => Reference().Match(line.Trim()))
            .FirstOrDefault(match => match.Success)?.Groups["number"].Value;

        return
        [
            new FetchedAssignment(
                NativeId: reference,
                Url: null,
                Title: title,
                Company: null,
                Description: description,
                Location: Location(description),
                PublishedAt: receivedAt,
                DetailsFetched: true),
        ];
    }

    private static string Title(string subject)
    {
        var title = TitlePrefix().Replace(subject, "").TrimEnd('!', ' ').Trim();
        return title.Length == 0 ? title : char.ToUpperInvariant(title[0]) + title[1..];
    }

    private static int StartOfAd(string[] rawLines)
    {
        var index = 0;
        while (index < rawLines.Length)
        {
            var line = rawLines[index].Trim();
            if (line.Length == 0 || line.Contains('͏') || Greeting().IsMatch(line))
            {
                index++;
                continue;
            }

            break;
        }

        return index;
    }

    private static bool IsEndOfAd(string line) =>
        Signature().IsMatch(line)
        || Reference().IsMatch(line)
        || ImageLink().IsMatch(line)
        || line.StartsWith("Avsluta prenumerationen", StringComparison.Ordinal);

    private static string? Description(List<string> lines)
    {
        var cleaned = lines.Select(line =>
        {
            line = Escape().Replace(line, "");
            var bullet = Bullet().Match(line);
            return bullet.Success ? "• " + line[bullet.Length..].Trim() : line.Trim();
        });

        var text = BlankLines().Replace(string.Join('\n', cleaned), "\n\n").Trim();
        return text.Length == 0 ? null : text;
    }

    private static string? Location(string description)
    {
        foreach (Match match in PlaceAfterI().Matches(description))
        {
            var words = match.Groups["place"].Value;
            if (SwedishLocations.IsKnown(words))
            {
                return words;
            }

            var first = words.Split(' ', '-')[0];
            if (SwedishLocations.IsKnown(first))
            {
                return first;
            }
        }

        return null;
    }

    [GeneratedRegex(@"^\s*DemoSourceJ\s+söker\s+(?:en|ett)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitlePrefix();

    [GeneratedRegex("[\u034F\u00AD\u200B-\u200D\uFEFF]")]
    private static partial Regex Invisible();

    [GeneratedRegex(@"^Hej\b[^.!?]{0,60},$", RegexOptions.CultureInvariant)]
    private static partial Regex Greeting();

    [GeneratedRegex(@"^/\s*\p{L}[\p{L} .-]{0,40}$", RegexOptions.CultureInvariant)]
    private static partial Regex Signature();

    [GeneratedRegex(@"^#(?<number>\d{1,6})$", RegexOptions.CultureInvariant)]
    private static partial Regex Reference();

    [GeneratedRegex(@"^\[[^\]]*\]\s*<https?://", RegexOptions.CultureInvariant)]
    private static partial Regex ImageLink();

    [GeneratedRegex(@"\\(?=[\p{P}\p{S}]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex Escape();

    [GeneratedRegex(@"^\s*[*•·-]\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Bullet();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"(?<!\p{L})i\s+(?<place>\p{Lu}\p{L}+(?:[ -]\p{Lu}\p{L}+)?)", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceAfterI();
}
