namespace Trynet.Api.Candidates.Vocabulary;

public sealed record VocabularyEntry(string Term, IReadOnlyList<string> Synonyms, bool CaseSensitive = false);
