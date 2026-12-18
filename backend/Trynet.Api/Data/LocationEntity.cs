namespace Trynet.Api.Data;

public static class LocationKinds
{

    public const string County = "county";

    public const string Place = "place";

    public const string Remote = "remote";

    public const string Hybrid = "hybrid";
}

public class LocationEntity
{
    public const int NameMaxLength = 200;

    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public required string Kind { get; set; }

    public string? Code { get; set; }

    public Guid? CountyId { get; set; }

    public bool CaseSensitive { get; set; }

    public string? UpdatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public const string SeedActor = "SCB:s kommunlista (första fyllning)";

    public List<LocationSynonymEntity> Synonyms { get; set; } = [];
}

public class LocationSynonymEntity
{
    public Guid Id { get; set; }

    public Guid LocationId { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }
}
