using Windows.Win32.Security;
using Windows.Win32.System.SystemInformation;
using SystemInformationClass = Windows.Wdk.System.SystemInformation.SYSTEM_INFORMATION_CLASS;

namespace MemCleaner;

internal static unsafe class Memory
{
    private const int MegabyteShift = 20;
    private const ulong Gigabyte = 1UL << 30;

    private static readonly ulong PageSize = (ulong)Environment.SystemPageSize;

    public static MemoryStatus? GetStatus()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)sizeof(MEMORYSTATUSEX) };
        if (!PInvoke.GlobalMemoryStatusEx(ref status))
            return null;

        var (cached, modified, free) = GetPageLists();
        return new MemoryStatus(status.ullTotalPhys, status.ullAvailPhys, (int)status.dwMemoryLoad, cached, modified,
            free);
    }

    private static ulong PagesToBytes(nuint pages)
    {
        return pages * PageSize;
    }

    private static (ulong? Cached, ulong? Modified, ulong? Free) GetPageLists()
    {
        MemoryListInformation lists;
        var status = Windows.Wdk.PInvoke.NtQuerySystemInformation(
            (SystemInformationClass)Native.SystemMemoryListInformation, &lists, (uint)sizeof(MemoryListInformation),
            null);
        if (status != NTSTATUS.STATUS_SUCCESS)
            return (null, null, null);

        var cached = lists.ModifiedPageCount;
        foreach (var pages in lists.PageCountByPriority)
            cached += pages;

        return (PagesToBytes(cached), PagesToBytes(lists.ModifiedPageCount),
            PagesToBytes(lists.FreePageCount + lists.ZeroPageCount));
    }

    public static string FormatBytes(ulong bytes)
    {
        return bytes >= Gigabyte
            ? $"{bytes / (double)Gigabyte:0.0} GB"
            : $"{bytes >> MegabyteShift} MB";
    }

    public static bool EnablePrivileges(params ReadOnlySpan<string> names)
    {
        HANDLE token;
        if (!PInvoke.OpenProcessToken(PInvoke.GetCurrentProcess(), TOKEN_ACCESS_MASK.TOKEN_ADJUST_PRIVILEGES, &token))
            return false;

        try
        {
            var allEnabled = true;
            foreach (var name in names)
                allEnabled &= EnablePrivilege(token, name);
            return allEnabled;
        }
        finally
        {
            _ = PInvoke.CloseHandle(token);
        }
    }

    private static bool EnablePrivilege(HANDLE token, string name)
    {
        if (!PInvoke.LookupPrivilegeValue(null, name, out var luid))
            return false;

        var privileges = new TOKEN_PRIVILEGES { PrivilegeCount = 1 };
        privileges.Privileges[0] = new LUID_AND_ATTRIBUTES
        {
            Luid = luid,
            Attributes = TOKEN_PRIVILEGES_ATTRIBUTES.SE_PRIVILEGE_ENABLED
        };

        return PInvoke.AdjustTokenPrivileges(token, false, &privileges, 0, null, null)
               && (WIN32_ERROR)Marshal.GetLastPInvokeError() != WIN32_ERROR.ERROR_NOT_ALL_ASSIGNED;
    }
}
