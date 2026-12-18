namespace Trynet.Api.Data;

public class VocabularyTermEntity
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public bool CaseSensitive { get; set; }

    public const string SeedActor = "kompetenslista.json (första fyllning)";

    public string? UpdatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<VocabularySynonymEntity> Synonyms { get; set; } = [];
}

public class VocabularySynonymEntity
{
    public Guid Id { get; set; }

    public Guid TermId { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }
}
