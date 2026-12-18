using Trynet.Api.Api;
using Trynet.Api.Candidates;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Data;

namespace Trynet.Api.Ai.CvImport;

public sealed record CandidateCvDraftDto(
    string Name,
    IReadOnlyList<Guid> TermIds,
    IReadOnlyList<string> NewTerms,
    IReadOnlyList<WorkExperienceEntry> WorkExperiences,
    IReadOnlyList<string> Educations,
    IReadOnlyList<string> Certificates,
    string Description,
    string Summary,
    IReadOnlyList<string> Uncertain,
    bool IsFake,
    string HomeLocation = "");

public static class CvDraftBuilder
{
    private const int MaxNameLength = 200;
    private const int MaxFreeTextLength = 4000;

    public static CandidateCvDraftDto Build(CvExtraction extraction, ICompetenceVocabulary vocabulary,
        IReadOnlyDictionary<string, Guid> termIdsByName, DateOnly today, bool isFake)
    {
        var uncertain = (extraction.Uncertain ?? []).Select(u => u.Trim()).Where(u => u.Length > 0).ToList();

        var name = (extraction.Name ?? "").Trim();
        if (name.Length > MaxNameLength) name = name[..MaxNameLength];
        if (name.Length == 0 && !uncertain.Any(u => u.Contains("namn", StringComparison.OrdinalIgnoreCase)))
        {
            uncertain.Add("Namnet hittades inte i CV:t.");
        }

        var termIds = new List<Guid>();
        var newTerms = new List<string>();
        var seenNew = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in extraction.Competences ?? [])
        {
            if (vocabulary.TryResolve(raw, out var canonical) && termIdsByName.TryGetValue(canonical, out var id))
            {
                if (!termIds.Contains(id)) termIds.Add(id);
                continue;
            }
            if (VocabularyNameRules.Validate(raw, out var typed, out var normalized) is not null) continue;
            if (seenNew.Add(normalized)) newTerms.Add(VocabularyNameRules.CapitalizeFirst(typed));
        }

        var work = new List<WorkExperienceEntry>();
        foreach (var row in extraction.WorkExperiences ?? [])
        {
            var entry = new WorkExperienceEntry((row.Title ?? "").Trim(), Blank(row.Company), row.FromYear, row.FromMonth,
                row.ToYear, row.ToMonth, row.Ongoing);
            if (entry.Title.Length == 0)
            {
                uncertain.Add("En anställning utan titel togs inte med" + (entry.Company is null ? "." : $" ({entry.Company})."));
                continue;
            }
            if (CandidateProfileLists.Normalize([entry], [], [], today, out var clean, out _, out _) is null)
            {
                work.AddRange(clean);
                continue;
            }
            var withoutPeriod = entry with { FromYear = null, FromMonth = null, ToYear = null, ToMonth = null, Ongoing = false };
            if (CandidateProfileLists.Normalize([withoutPeriod], [], [], today, out clean, out _, out _) is null)
            {
                work.AddRange(clean);
                uncertain.Add($"Perioden för {entry.Title} gick inte att tolka och lämnades tom.");
            }
            else
            {
                uncertain.Add($"Anställningen {entry.Title} kunde inte läggas in och togs inte med.");
            }
        }

        var educations = Texts(extraction.Educations);
        var certificates = Texts(extraction.Certificates);
        if (work.Count > CandidateProfileLists.MaxRows) work = work.Take(CandidateProfileLists.MaxRows).ToList();

        var freeText = (extraction.FreeText ?? "").Trim();
        if (freeText.Length > MaxFreeTextLength) freeText = freeText[..MaxFreeTextLength];

        var homeLocation = (extraction.Location ?? "").Trim();
        if (homeLocation.Length > CandidateProfileEntity.HomeLocationMaxLength)
            homeLocation = homeLocation[..CandidateProfileEntity.HomeLocationMaxLength];

        var summary = (extraction.Summary ?? "").Trim();
        if (summary.Length == 0)
        {
            summary = uncertain.Count == 0 ? "Jag har fyllt i fälten från CV:t." : "Jag har fyllt i det jag kunde läsa ut ur CV:t.";
        }

        return new CandidateCvDraftDto(name, termIds, newTerms, work, educations, certificates, freeText, summary,
            uncertain.Distinct().ToList(), isFake, homeLocation);
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static List<string> Texts(IReadOnlyList<string>? texts) =>
        (texts ?? []).Select(t => t.Trim()).Where(t => t.Length > 0)
            .Select(t => t.Length > CandidateProfileLists.MaxTextLength ? t[..CandidateProfileLists.MaxTextLength] : t)
            .Distinct().Take(CandidateProfileLists.MaxRows).ToList();
}
