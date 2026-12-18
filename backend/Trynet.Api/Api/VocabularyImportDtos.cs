using System.Text.Json;

namespace Trynet.Api.Api;

public sealed record VocabularyImportPreviewDto(
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Added,
    IReadOnlyList<VocabularyImportRenameDto> Renamed,
    IReadOnlyList<VocabularyImportCaseChangeDto> CaseChanged,
    IReadOnlyList<VocabularyImportSynonymChangeDto> SynonymChanges,
    IReadOnlyList<VocabularyImportMergeDto> Merged,
    IReadOnlyList<VocabularyImportMissingDto> Missing,
    string Fingerprint);

public sealed record VocabularyImportRenameDto(string OldName, string NewName);

public sealed record VocabularyImportCaseChangeDto(string Name, bool CaseSensitive);

public sealed record VocabularyImportSynonymChangeDto(string Name, IReadOnlyList<string> Added, IReadOnlyList<string> Removed);

public sealed record VocabularyImportMergeDto(string Name, string IntoName, int CandidateCount, IReadOnlyList<string> LostSynonyms);

public sealed record VocabularyImportMissingDto(Guid Id, string Name, int CandidateCount);

public sealed record VocabularyImportApplyRequest(JsonElement File, IReadOnlyList<Guid>? RemoveTermIds, string? Fingerprint);

public sealed record VocabularyImportSummaryDto(
    string? ImportedBy,
    DateTimeOffset ImportedAt,
    int Added,
    int Renamed,
    int Removed,
    int Merged,
    int SynonymsAdded,
    int SynonymsRemoved);
