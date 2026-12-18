namespace Trynet.Api.Data;

public class RoleEntity
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public required string Area { get; set; }

    public const string SeedActor = "rollista.json (första fyllning)";

    public string? UpdatedBy { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<RoleSynonymEntity> Synonyms { get; set; } = [];
}

public class RoleSynonymEntity
{
    public Guid Id { get; set; }

    public Guid RoleId { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }
}
