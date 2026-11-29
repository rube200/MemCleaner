using Windows.Win32.Security;

namespace MemCleaner.Cleaning.Native;

internal sealed class Privileges : IPrivileges
{
    public unsafe bool Enable(params ReadOnlySpan<string> names)
    {
        HANDLE token;
        if (!PInvoke.OpenProcessToken(PInvoke.GetCurrentProcess(), TOKEN_ACCESS_MASK.TOKEN_ADJUST_PRIVILEGES, &token))
            return false;

        try
        {
            var allEnabled = true;
            foreach (var name in names)
                allEnabled &= Enable(token, name);
            return allEnabled;
        }
        finally
        {
            _ = PInvoke.CloseHandle(token);
        }
    }

    private static unsafe bool Enable(HANDLE token, string name)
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
