using System.ComponentModel;
using Windows.Win32.System.SystemInformation;
using SystemInformationClass = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;

namespace MemCleaner.Cleaning.Native;

internal static unsafe class Memory
{
    private const uint NoCacheLimitFlags = 0;

    private static readonly ulong PageSize = (ulong)Environment.SystemPageSize;
    private static readonly nuint FlushFileCache = nuint.MaxValue;

    public static MemoryStatus? GetStatus()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)sizeof(MEMORYSTATUSEX) };
        if (!PInvoke.GlobalMemoryStatusEx(ref status))
            return null;

        var (cached, modified, free) = GetPageLists();
        return new MemoryStatus(status.ullTotalPhys, status.ullAvailPhys, (int)status.dwMemoryLoad, cached, modified,
            free);
    }

    public static string? EmptyWorkingSets()
    {
        return RunMemoryListCommand(NtDll.MemoryEmptyWorkingSets);
    }

    public static string? FlushSystemFileCache()
    {
        return PInvoke.SetSystemFileCacheSize(FlushFileCache, FlushFileCache, NoCacheLimitFlags)
            ? null
            : Describe(Marshal.GetLastPInvokeError());
    }

    public static string? FlushModifiedList()
    {
        return RunMemoryListCommand(NtDll.MemoryFlushModifiedList);
    }

    public static string? PurgeStandbyList()
    {
        return RunMemoryListCommand(NtDll.MemoryPurgeStandbyList);
    }

    public static string? CombinePages()
    {
        var info = new MemoryCombineInformationEx();
        return SetSystemInformation(NtDll.SystemCombinePhysicalMemoryInformation, &info,
            (uint)sizeof(MemoryCombineInformationEx));
    }

    public static string? FlushRegistryCache()
    {
        return SetSystemInformation(NtDll.SystemRegistryReconciliationInformation, null, 0);
    }

    private static ulong PagesToBytes(nuint pages)
    {
        return pages * PageSize;
    }

    private static (ulong? Cached, ulong? Modified, ulong? Free) GetPageLists()
    {
        MemoryListInformation lists;
        var status = Windows.Wdk.PInvoke.NtQuerySystemInformation(
            (SystemInformationClass)NtDll.SystemMemoryListInformation, &lists, (uint)sizeof(MemoryListInformation),
            null);
        if (status != NTSTATUS.STATUS_SUCCESS)
            return (null, null, null);

        var cached = lists.ModifiedPageCount;
        foreach (var pages in lists.PageCountByPriority)
            cached += pages;

        return (PagesToBytes(cached), PagesToBytes(lists.ModifiedPageCount),
            PagesToBytes(lists.FreePageCount + lists.ZeroPageCount));
    }

    private static string? RunMemoryListCommand(int command)
    {
        return SetSystemInformation(NtDll.SystemMemoryListInformation, &command, sizeof(int));
    }

    private static string? SetSystemInformation(int informationClass, void* data, uint size)
    {
        var status = (NTSTATUS)NtDll.NtSetSystemInformation(informationClass, data, size);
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
