using System.ComponentModel;
using System.Runtime.CompilerServices;
using Windows.Win32.System.SystemInformation;
using SystemInformationClass = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;

namespace MemCleaner.Cleaning.Native;

internal sealed class Memory : IMemory
{
    private const uint NoCacheLimitFlags = 0;

    private static readonly ulong PageSize = (ulong)Environment.SystemPageSize;
    private static readonly nuint FlushFileCache = nuint.MaxValue;

    public MemoryStatus? GetStatus()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Unsafe.SizeOf<MEMORYSTATUSEX>() };
        if (!PInvoke.GlobalMemoryStatusEx(ref status))
            return null;

        var (cached, modified, free) = GetPageLists();
        return new MemoryStatus(status.ullTotalPhys, status.ullAvailPhys, (int)status.dwMemoryLoad, cached, modified,
            free);
    }

    public string? EmptyWorkingSets()
    {
        return RunMemoryListCommand(NtDll.MemoryEmptyWorkingSets);
    }

    public string? FlushSystemFileCache()
    {
        return PInvoke.SetSystemFileCacheSize(FlushFileCache, FlushFileCache, NoCacheLimitFlags)
            ? null
            : DescribeWin32Error(Marshal.GetLastPInvokeError());
    }

    public string? FlushModifiedList()
    {
        return RunMemoryListCommand(NtDll.MemoryFlushModifiedList);
    }

    public string? PurgeStandbyList()
    {
        return RunMemoryListCommand(NtDll.MemoryPurgeStandbyList);
    }

    public unsafe string? CombinePages()
    {
        var info = new MemoryCombineInformationEx();
        return SetSystemInformation(NtDll.SystemCombinePhysicalMemoryInformation, &info,
            (uint)sizeof(MemoryCombineInformationEx));
    }

    public unsafe string? FlushRegistryCache()
    {
        return SetSystemInformation(NtDll.SystemRegistryReconciliationInformation, null, 0);
    }

    public static string DescribeNtStatus(NTSTATUS status)
    {
        var error = PInvoke.RtlNtStatusToDosError(status);
        return error is (uint)WIN32_ERROR.ERROR_MR_MID_NOT_FOUND or > int.MaxValue
            ? $"0x{status.Value:X8}"
            : DescribeWin32Error((int)error);
    }

    private static unsafe (ulong? Cached, ulong? Modified, ulong? Free) GetPageLists()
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

    private static ulong PagesToBytes(nuint pages)
    {
        return pages * PageSize;
    }

    private static unsafe string? RunMemoryListCommand(int command)
    {
        return SetSystemInformation(NtDll.SystemMemoryListInformation, &command, sizeof(int));
    }

    private static unsafe string? SetSystemInformation(int informationClass, void* data, uint size)
    {
        var status = (NTSTATUS)NtDll.NtSetSystemInformation(informationClass, data, size);
        return status == NTSTATUS.STATUS_SUCCESS ? null : DescribeNtStatus(status);
    }

    private static string DescribeWin32Error(int error)
    {
        return new Win32Exception(error).Message.TrimEnd('.');
    }
}
