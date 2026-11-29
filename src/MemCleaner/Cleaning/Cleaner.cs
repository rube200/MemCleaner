using System.Collections.Generic;
using System.Diagnostics;

namespace MemCleaner.Cleaning;

internal sealed class Cleaner(IMemory memory, IPrivileges privileges)
{
    private readonly (string Name, Func<string?> Run)[] _steps =
    [
        ("working sets", memory.EmptyWorkingSets),
        ("system cache", memory.FlushSystemFileCache),
        ("modified list", memory.FlushModifiedList),
        ("standby list", memory.PurgeStandbyList),
        ("page combining", memory.CombinePages),
        ("registry cache", memory.FlushRegistryCache)
    ];

    public bool EnablePrivileges()
    {
        return privileges.Enable(PInvoke.SE_PROF_SINGLE_PROCESS_NAME, PInvoke.SE_INCREASE_QUOTA_NAME);
    }

    public MemoryStatus? ReadStatus()
    {
        return memory.GetStatus();
    }

    public CleanResult Clean()
    {
        var started = Stopwatch.GetTimestamp();
        var before = memory.GetStatus();
        var failures = new List<string>();
        foreach (var (name, run) in _steps)
            if (run() is { } problem)
                failures.Add($"{name} ({problem})");

        return new CleanResult(before, memory.GetStatus(), failures, Stopwatch.GetElapsedTime(started));
    }
}
