using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace MemCleaner.Tests.Mocks.Cleaning;

internal sealed class MemoryMock : IMemory
{
    private readonly Lock _lock = new();
    private readonly ConcurrentQueue<string> _ran = new();

    public MemoryStatus? Status
    {
        get
        {
            lock (_lock)
            {
                return field;
            }
        }
        set
        {
            lock (_lock)
            {
                field = value;
            }
        }
    }

    public MemoryStatus? StatusAfterClean { get; set; }

    public Dictionary<string, string?> Problems { get; } = [];

    public Exception? Throws { get; set; }

    public TaskCompletionSource? Gate { get; set; }

    public IReadOnlyList<string> Ran => [.. _ran];

    public MemoryStatus? GetStatus()
    {
        return Status;
    }

    public string? EmptyWorkingSets()
    {
        return Step(nameof(EmptyWorkingSets));
    }

    public string? FlushSystemFileCache()
    {
        return Step(nameof(FlushSystemFileCache));
    }

    public string? FlushModifiedList()
    {
        return Step(nameof(FlushModifiedList));
    }

    public string? PurgeStandbyList()
    {
        return Step(nameof(PurgeStandbyList));
    }

    public string? CombinePages()
    {
        return Step(nameof(CombinePages));
    }

    public string? FlushRegistryCache()
    {
        var problem = Step(nameof(FlushRegistryCache));
        if (StatusAfterClean is { } after)
            Status = after;
        return problem;
    }

    private string? Step(string name)
    {
        _ran.Enqueue(name);
        Gate?.Task.Wait(TestContext.Current.CancellationToken);
        return Throws is null ? Problems.GetValueOrDefault(name) : throw Throws;
    }
}
