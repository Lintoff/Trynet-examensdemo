namespace Trynet.Api.Ai;

public sealed class AiClientException : Exception
{
    public AiClientException(string message, int? httpStatus = null)
        : base(message)
    {
        HttpStatus = httpStatus;
    }

    public int? HttpStatus { get; }
}
