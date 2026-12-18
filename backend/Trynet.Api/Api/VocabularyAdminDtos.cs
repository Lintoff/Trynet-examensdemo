using System.Text.Json.Serialization;

namespace Trynet.Api.Api;

public sealed record VocabularyAdminTermDto(
    Guid Id,
    string Name,
    bool CaseSensitive,
    IReadOnlyList<VocabularyAdminSynonymDto> Synonyms,
    string? UpdatedBy,
    DateTimeOffset UpdatedAt,
    bool UpdatedBySystem);

public sealed record VocabularyAdminSynonymDto(Guid Id, string Name);

public sealed record CreateVocabularyTermRequest(string? Name, bool CaseSensitive = false);

public sealed record UpdateVocabularyTermRequest(string? Name, bool CaseSensitive, bool KeepOldNameAsSynonym);

public sealed record AddVocabularySynonymRequest(string? Name);

public sealed record AdminNameConflictDto(string Message, Guid ExistingId, Guid? ExistingSynonymId = null);

public sealed record VocabularyMergeRequest(Guid SourceId, string? Fingerprint = null);

public sealed record VocabularyMergePreviewDto(
    string SourceName,
    string TargetName,
    int ProfilesMoved,
    int ProfilesWithBoth,
    IReadOnlyList<string> SynonymsAdded,
    IReadOnlyList<string> SynonymsLost,
    string Fingerprint);

public sealed record MoveVocabularySynonymRequest(Guid SynonymId);

public sealed record VocabularyPromotedDto(Guid Id, string Name);

public sealed record VocabularyTermUsageDto(int ProfileCount);

public sealed record VocabularyExportEntryDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("term")] string Term,
    [property: JsonPropertyName("synonyms")] IReadOnlyList<string> Synonyms,
    [property: JsonPropertyName("caseSensitive")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool CaseSensitive);
