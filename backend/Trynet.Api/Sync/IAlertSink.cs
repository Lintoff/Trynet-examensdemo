namespace Trynet.Api.Sync;

public interface IAlertSink
{

    Task RaiseAsync(string source, string message, CancellationToken ct);
}
