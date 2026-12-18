namespace Trynet.Api.Matching;

public static class AssignmentRelevance
{

    public static bool IsRelevant(IReadOnlyList<string> roles, IReadOnlyList<string> terms) =>
        roles.Count > 0 || terms.Count >= 2;
}
