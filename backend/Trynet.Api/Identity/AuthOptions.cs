namespace Trynet.Api.Identity;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public bool AllAuthenticatedAreMatchingGroup { get; set; }

    public List<string> AdminObjectIds { get; set; } = [];

    public List<string> SuperAdminObjectIds { get; set; } = [];

    public bool IsValid() => AdminObjectIds.Concat(SuperAdminObjectIds).All(id => Guid.TryParse(id, out _));

    public bool IsAdminObjectId(string objectId) => Contains(AdminObjectIds, objectId);

    public bool IsSuperAdminObjectId(string objectId) => Contains(SuperAdminObjectIds, objectId);

    private static bool Contains(List<string> ids, string objectId) =>
        Guid.TryParse(objectId, out var candidate)
        && ids.Any(id => Guid.TryParse(id, out var listed) && listed == candidate);
}
