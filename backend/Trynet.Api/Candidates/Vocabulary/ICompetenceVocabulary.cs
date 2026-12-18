namespace Trynet.Api.Candidates.Vocabulary;

public interface ICompetenceVocabulary
{

    bool TryResolve(string rawSkill, out string canonicalTerm);

    IReadOnlyList<VocabularyEntry> Entries { get; }

    string VersionId { get; }
}
