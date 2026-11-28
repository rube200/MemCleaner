using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;

namespace MemCleaner;

internal static unsafe class Cleaner
{
    private const uint NoCacheLimitFlags = 0;

    private static readonly nuint FlushFileCache = nuint.MaxValue;

    private static readonly (string Name, Func<string?> Run)[] Steps =
    [
        ("working sets", static () => RunMemoryListCommand(Native.MemoryEmptyWorkingSets)),
        ("system cache", FlushSystemFileCache),
        ("modified list", static () => RunMemoryListCommand(Native.MemoryFlushModifiedList)),
        ("standby list", static () => RunMemoryListCommand(Native.MemoryPurgeStandbyList)),
        ("page combining", CombinePages),
        ("registry cache", FlushRegistryCache)
    ];

    public static bool EnablePrivileges()
    {
        return Memory.EnablePrivileges(PInvoke.SE_PROF_SINGLE_PROCESS_NAME, PInvoke.SE_INCREASE_QUOTA_NAME);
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

    private static string? RunMemoryListCommand(int command)
    {
        return SetSystemInformation(Native.SystemMemoryListInformation, &command, sizeof(int));
    }

    private static string? FlushSystemFileCache()
    {
        return PInvoke.SetSystemFileCacheSize(FlushFileCache, FlushFileCache, NoCacheLimitFlags)
            ? null
            : Describe(Marshal.GetLastPInvokeError());
    }

    private static string? CombinePages()
    {
        var info = new MemoryCombineInformationEx();
        return SetSystemInformation(Native.SystemCombinePhysicalMemoryInformation, &info,
            (uint)sizeof(MemoryCombineInformationEx));
    }

    private static string? FlushRegistryCache()
    {
        return SetSystemInformation(Native.SystemRegistryReconciliationInformation, null, 0);
    }

    private static string? SetSystemInformation(int informationClass, void* data, uint size)
    {
        var status = (NTSTATUS)Native.NtSetSystemInformation(informationClass, data, size);
        return status == NTSTATUS.STATUS_SUCCESS ? null : Describe(status);
    }

    private static string Describe(NTSTATUS status)
    {
        var error = PInvoke.RtlNtStatusToDosError(status);
        return error == (uint)WIN32_ERROR.ERROR_MR_MID_NOT_FOUND ? $"0x{(uint)status:X8}" : Describe((int)error);
    }

    private static string Describe(int error)
    {
        return new Win32Exception(error).Message.TrimEnd('.');
    }
}
