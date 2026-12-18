namespace Trynet.Api.Data;

public class VocabularyImportEntity
{
    public Guid Id { get; set; }

    public required string UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int AddedCount { get; set; }
    public int RenamedCount { get; set; }
    public int RemovedCount { get; set; }
    public int MergedCount { get; set; }
    public int SynonymsAddedCount { get; set; }
    public int SynonymsRemovedCount { get; set; }
}
