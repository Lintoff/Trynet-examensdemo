namespace Trynet.Api.Ai;

public sealed record ModelId(string Deployment, string ModelVersion)
{
    public override string ToString() => $"{Deployment}@{ModelVersion}";
}
