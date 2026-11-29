using System.ComponentModel;
using Windows.Win32.System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MemCleaner.Platform;

internal static unsafe class RunningInstance
{
    public const string WindowClass = App.Name + "Tray";
    public const uint CleanMessage = PInvoke.WM_APP + 3;
    public const uint ExitMessage = PInvoke.WM_APP + 4;

    public static bool SignalClean()
    {
        return Signal(CleanMessage);
    }

    public static bool Stop(uint timeoutMs)
    {
        using var process = Open();
        if (process is null)
            return true;

        _ = Signal(ExitMessage);
        return PInvoke.WaitForSingleObject(process, timeoutMs) == WAIT_EVENT.WAIT_OBJECT_0;
    }

    private static bool Signal(uint message)
    {
        var hwnd = PInvoke.FindWindow(WindowClass);
        return !hwnd.IsNull && PInvoke.PostMessage(hwnd, message, default, default);
    }

    private static SafeFileHandle? Open()
    {
        var hwnd = PInvoke.FindWindow(WindowClass);
        uint processId;
        if (hwnd.IsNull || PInvoke.GetWindowThreadProcessId(hwnd, &processId) == 0)
            return null;

        var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE, false, processId);
        if (!process.IsInvalid)
            return process;

        var error = Marshal.GetLastPInvokeError();
        process.Dispose();
        return error == (int)WIN32_ERROR.ERROR_INVALID_PARAMETER ? null : throw new Win32Exception(error);
    }
}
