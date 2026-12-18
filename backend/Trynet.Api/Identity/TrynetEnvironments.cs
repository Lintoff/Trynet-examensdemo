namespace Trynet.Api.Identity;

public static class TrynetEnvironments
{
    public const string Test = "Test";

    public static bool IsTest(string environmentName) =>
        string.Equals(environmentName, Test, StringComparison.OrdinalIgnoreCase);
}
