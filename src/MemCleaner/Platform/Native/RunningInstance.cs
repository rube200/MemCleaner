using System.ComponentModel;
using Windows.Win32.System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MemCleaner.Platform.Native;

internal sealed class RunningInstance : IRunningInstance
{
    public const string WindowClass = App.Name + "Tray";

    public string? ExePath()
    {
        return FindProcessId() is { } processId ? ProcessPath.Of(processId) : null;
    }

    public bool SignalClean()
    {
        return Signal(WindowMessages.RemoteClean);
    }

    public bool Stop(uint timeoutMs)
    {
        using var process = Open();
        if (process is null)
            return true;

        if (!Signal(WindowMessages.RemoteExit) && !PInvoke.FindWindow(WindowClass).IsNull)
            return false;

        return PInvoke.WaitForSingleObject(process, timeoutMs) == WAIT_EVENT.WAIT_OBJECT_0;
    }

    private static bool Signal(uint message)
    {
        var hwnd = PInvoke.FindWindow(WindowClass);
        return !hwnd.IsNull && PInvoke.PostMessage(hwnd, message, default, default);
    }

    private static unsafe uint? FindProcessId()
    {
        var hwnd = PInvoke.FindWindow(WindowClass);
        uint processId;
        return hwnd.IsNull || PInvoke.GetWindowThreadProcessId(hwnd, &processId) == 0 ? null : processId;
    }

    private static SafeFileHandle? Open()
    {
        if (FindProcessId() is not { } processId)
            return null;

        var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE, false, processId);
        if (!process.IsInvalid)
            return process;

        var error = Marshal.GetLastPInvokeError();
        process.Dispose();
        return error == (int)WIN32_ERROR.ERROR_INVALID_PARAMETER ? null : throw new Win32Exception(error);
    }
}
