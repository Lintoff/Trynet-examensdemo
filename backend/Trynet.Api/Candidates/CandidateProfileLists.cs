using System.Globalization;
using System.Text.Json.Serialization;

namespace Trynet.Api.Candidates;

public sealed record WorkExperienceEntry(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("company")] string? Company,
    [property: JsonPropertyName("fromYear")] int? FromYear,
    [property: JsonPropertyName("fromMonth")] int? FromMonth,
    [property: JsonPropertyName("toYear")] int? ToYear,
    [property: JsonPropertyName("toMonth")] int? ToMonth,
    [property: JsonPropertyName("ongoing")] bool Ongoing);

public sealed record CandidateWorkExperience(string Title, string? Company, string? Period);

public static class CandidateProfileLists
{
    public const int MaxRows = 50;
    public const int MaxTextLength = 200;
    public const int FirstYear = 1950;

    public static string? Normalize(
        IReadOnlyList<WorkExperienceEntry?> workExperiences, IReadOnlyList<string?> educations, IReadOnlyList<string?> certificates,
        DateOnly today,
        out List<WorkExperienceEntry> cleanWork, out List<string> cleanEducations, out List<string> cleanCertificates)
    {
        cleanWork = [];
        cleanEducations = CleanTexts(educations);
        cleanCertificates = CleanTexts(certificates);

        foreach (var entry in workExperiences)
        {
            if (entry is null) continue;
            var title = (entry.Title ?? "").Trim();
            var company = string.IsNullOrWhiteSpace(entry.Company) ? null : entry.Company.Trim();
            var row = entry with { Title = title, Company = company };
            if (title.Length == 0 && company is null && row.FromYear is null && row.ToYear is null && !row.Ongoing) continue;
            if (CheckRow(row, today) is { } rowError) return rowError;
            cleanWork.Add(row);
        }

        if (cleanWork.Count > MaxRows || cleanEducations.Count > MaxRows || cleanCertificates.Count > MaxRows)
            return $"Högst {MaxRows} rader per lista.";
        if (cleanEducations.Concat(cleanCertificates).Any(t => t.Length > MaxTextLength))
            return $"En utbildning eller ett certifikat får vara högst {MaxTextLength} tecken.";
        return null;
    }

    private static List<string> CleanTexts(IReadOnlyList<string?> texts) =>
        texts.Select(t => (t ?? "").Trim()).Where(t => t.Length > 0).ToList();

    private static string? CheckRow(WorkExperienceEntry row, DateOnly today)
    {
        if (row.Title.Length == 0) return "Varje rad under Arbetslivserfarenhet behöver en titel.";
        if (row.Title.Length > MaxTextLength || (row.Company?.Length ?? 0) > MaxTextLength)
            return $"Titel och företag får vara högst {MaxTextLength} tecken.";
        if (row.FromMonth is not null && row.FromYear is null || row.ToMonth is not null && row.ToYear is null)
            return "Välj år när du väljer månad.";
        if (row.FromMonth is < 1 or > 12 || row.ToMonth is < 1 or > 12) return "Ogiltig månad.";
        if (row.FromYear is not null && (row.FromYear < FirstYear || row.FromYear > today.Year)
            || row.ToYear is not null && (row.ToYear < FirstYear || row.ToYear > today.Year))
            return $"Välj ett år mellan {FirstYear} och {today.Year}.";
        if (row.Ongoing && row.ToYear is not null) return "Välj antingen Till eller Pågår.";
        if ((row.ToYear is not null || row.Ongoing) && row.FromYear is null) return "Till och Pågår kräver Från.";
        if (IsAfter(row.FromYear, row.FromMonth, today.Year, today.Month)) return "Från kan inte vara senare än i dag.";
        if (row.ToYear is not null && IsAfter(row.ToYear, row.ToMonth, today.Year, today.Month)) return "Till kan inte vara senare än i dag.";
        if (row.ToYear is not null && IsAfter(row.FromYear, row.FromMonth, row.ToYear.Value, row.ToMonth))
            return $"Till kan inte vara före Från ({row.Title}).";
        return null;
    }

    private static bool IsAfter(int? year, int? month, int otherYear, int? otherMonth) =>
        year is not null && (year > otherYear || year == otherYear && month is not null && otherMonth is not null && month > otherMonth);

    public static string? Length(WorkExperienceEntry row, DateOnly today)
    {
        if (row.FromYear is not { } fromYear) return null;
        int endYear; int? endMonth;
        if (row.Ongoing) (endYear, endMonth) = (today.Year, today.Month);
        else if (row.ToYear is { } toYear) (endYear, endMonth) = (toYear, row.ToMonth);
        else return null;

        if (row.FromMonth is { } fromMonth && endMonth is { } toMonth)
        {
            var months = Math.Max(0, (endYear * 12 + toMonth) - (fromYear * 12 + fromMonth) + 1);
            var (years, rest) = (months / 12, months % 12);
            return years == 0 ? $"{rest} mån" : rest == 0 ? $"{years} år" : $"{years} år {rest} mån";
        }

        var wholeYears = endYear - fromYear;
        return wholeYears <= 0 ? "under 1 år" : $"{wholeYears} år";
    }

    public static string? Period(WorkExperienceEntry row, DateOnly today)
    {
        if (row.FromYear is null) return null;
        var from = Point(row.FromYear.Value, row.FromMonth);
        if (!row.Ongoing && row.ToYear is null) return "från " + from;
        var to = row.Ongoing ? "pågår" : Point(row.ToYear!.Value, row.ToMonth);
        return $"{from} – {to} ({Length(row, today)})";
    }

    private static string Point(int year, int? month) =>
        month is null ? year.ToString(CultureInfo.InvariantCulture) : $"{year:D4}-{month:D2}";
}
