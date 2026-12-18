namespace Trynet.Api.Ai;

public sealed class CandidateMaskingTimeoutException : Exception
{
    public CandidateMaskingTimeoutException()
        : base("Maskeringen av kandidattext tog för lång tid och avbröts.")
    {
    }
}
