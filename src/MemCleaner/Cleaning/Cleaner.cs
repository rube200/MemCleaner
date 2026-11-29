using System.Collections.Generic;
using System.Diagnostics;
using MemCleaner.Cleaning.Native;

namespace MemCleaner.Cleaning;

internal static class Cleaner
{
    private static readonly (string Name, Func<string?> Run)[] Steps =
    [
        ("working sets", Memory.EmptyWorkingSets),
        ("system cache", Memory.FlushSystemFileCache),
        ("modified list", Memory.FlushModifiedList),
        ("standby list", Memory.PurgeStandbyList),
        ("page combining", Memory.CombinePages),
        ("registry cache", Memory.FlushRegistryCache)
    ];

    public static bool EnablePrivileges()
    {
        return Privileges.Enable(PInvoke.SE_PROF_SINGLE_PROCESS_NAME, PInvoke.SE_INCREASE_QUOTA_NAME);
    }

    public static MemoryStatus? ReadStatus()
    {
        return Memory.GetStatus();
    }

    public static CleanResult Clean()
    {
        var started = Stopwatch.GetTimestamp();
        var before = Memory.GetStatus();

        var failures = new List<string>();
        foreach (var (name, run) in Steps)
            if (run() is { } problem)
                failures.Add($"{name} ({problem})");

        return new CleanResult(before, Memory.GetStatus(), failures, Stopwatch.GetElapsedTime(started));
    }
}
