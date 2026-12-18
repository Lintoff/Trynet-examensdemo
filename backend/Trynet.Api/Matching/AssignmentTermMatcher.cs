using System.Globalization;
using System.Text.RegularExpressions;
using Trynet.Api.Candidates.Vocabulary;

namespace Trynet.Api.Matching;

public sealed class AssignmentTermMatcher
{
    private static readonly CompareInfo SwedishCompareInfo = CultureInfo.GetCultureInfo("sv-SE").CompareInfo;

    private readonly ICompetenceVocabulary? _vocabulary;
    private readonly object _rebuildLock = new();
    private volatile IReadOnlyList<CompiledSurfaceForm> _patterns;
    private volatile string? _builtForVersionId;

    public AssignmentTermMatcher(ICompetenceVocabulary vocabulary)
    {
        _vocabulary = vocabulary;
        _patterns = BuildPatterns(vocabulary.Entries);
        _builtForVersionId = vocabulary.VersionId;
    }

    internal AssignmentTermMatcher(IReadOnlyList<VocabularyEntry> entries)
    {
        _vocabulary = null;
        _patterns = BuildPatterns(entries);
        _builtForVersionId = null;
    }

    public string? VocabularyVersionId => _vocabulary?.VersionId;

    private static IReadOnlyList<CompiledSurfaceForm> BuildPatterns(IReadOnlyList<VocabularyEntry> entries) =>
        entries
            .SelectMany(entry => SurfaceForms(entry).Select(form => CompilePattern(entry.Term, form, entry.CaseSensitive)))
            .Where(p => p is not null)
            .Select(p => p!)
            .ToList();

    private void EnsureUpToDate()
    {
        if (_vocabulary is null)
        {
            return;
        }

        var latestVersionId = _vocabulary.VersionId;
        if (latestVersionId == _builtForVersionId)
        {
            return;
        }

        lock (_rebuildLock)
        {
            if (latestVersionId == _builtForVersionId)
            {
                return;
            }

            _patterns = BuildPatterns(_vocabulary.Entries);
            _builtForVersionId = latestVersionId;
        }
    }

    private static IEnumerable<string> SurfaceForms(VocabularyEntry entry) =>
        new[] { entry.Term }.Concat(entry.Synonyms);

    public IReadOnlyList<string> Match(string? title, string? description, string? company)
    {
        EnsureUpToDate();

        var raw = string.Join(' ', title, description, company);
        var foldedLower = TextNormalization.Norm(raw);
        var foldedCaseKept = TextNormalization.FoldDiacritics(raw);

        var spans = new List<(int Start, int Length, string Term)>();
        foreach (var pattern in _patterns)
        {
            var haystack = pattern.CaseSensitive ? foldedCaseKept : foldedLower;
            foreach (Match m in pattern.Regex.Matches(haystack))
            {
                spans.Add((m.Index, m.Length, pattern.CanonicalTerm));
            }
        }

        return ResolveWinningSpans(spans)
            .Select(s => s.Term)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, Comparer<string>.Create((a, b) => SwedishCompareInfo.Compare(a, b)))
            .ToList();
    }

    private static List<(int Start, int Length, string Term)> ResolveWinningSpans(
        List<(int Start, int Length, string Term)> spans)
    {
        var winners = new List<(int Start, int Length, string Term)>();
        foreach (var span in spans.OrderByDescending(s => s.Length))
        {
            var containedInWinner = winners.Any(w =>
                span.Start >= w.Start
                && span.Start + span.Length <= w.Start + w.Length
                && (span.Start != w.Start || span.Length != w.Length));

            if (!containedInWinner)
            {
                winners.Add(span);
            }
        }
        return winners;
    }

    private sealed record CompiledSurfaceForm(string CanonicalTerm, Regex Regex, bool CaseSensitive);

    private static CompiledSurfaceForm? CompilePattern(string canonicalTerm, string surfaceForm, bool entryCaseSensitive)
    {
        var trimmed = surfaceForm.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var isAutomaticAbbreviation = trimmed.Length <= 4
            && trimmed.Any(char.IsLetter)
            && trimmed.All(c => !char.IsLower(c));

        var caseSensitive = entryCaseSensitive || isAutomaticAbbreviation;

        var matchText = caseSensitive
            ? TextNormalization.FoldDiacritics(trimmed)
            : TextNormalization.Norm(trimmed);

        var tokens = matchText
            .Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Regex.Escape)
            .ToList();
        if (tokens.Count == 0)
        {
            return null;
        }

        var body = string.Join(@"[\s\-]+", tokens);
        var pattern = $@"(?<![\p{{L}}\p{{N}}]){body}(?![\p{{L}}\p{{N}}])";
        var regex = new Regex(pattern, RegexOptions.Compiled);

        return new CompiledSurfaceForm(canonicalTerm, regex, caseSensitive);
    }
}
