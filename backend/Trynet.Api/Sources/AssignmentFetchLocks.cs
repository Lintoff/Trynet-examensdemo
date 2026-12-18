using System.Collections.Concurrent;
using Trynet.Api.Data;

namespace Trynet.Api.Sources;

public sealed class AssignmentFetchLocks
{
    private readonly ConcurrentDictionary<AssignmentSource, SemaphoreSlim> _locks = new();

    public SemaphoreSlim GetLock(AssignmentSource source) =>
        _locks.GetOrAdd(source, _ => new SemaphoreSlim(1, 1));
}
