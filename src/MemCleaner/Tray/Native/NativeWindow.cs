using System.Runtime.CompilerServices;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tray.Native;

internal sealed class NativeWindow : INativeWindow
{
    private static Func<uint, WPARAM, LPARAM, bool>? _onMessage;

    private readonly HINSTANCE _instance = PInvoke.GetModuleHandle(default(PCWSTR));

    public HWND Handle { get; private set; }

    public bool Exists => PInvoke.IsWindow(Handle);

    public unsafe int? RegisterClass(Func<uint, WPARAM, LPARAM, bool> onMessage)
    {
        _onMessage = onMessage;
        fixed (char* className = RunningInstance.WindowClass)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = _instance,
                lpszClassName = className
            };
            return PInvoke.RegisterClassEx(in windowClass) == 0 ? Marshal.GetLastPInvokeError() : null;
        }
    }

    public unsafe int? Create()
    {
        fixed (char* className = RunningInstance.WindowClass, windowName = App.Name)
        {
            Handle = PInvoke.CreateWindowEx(0, className, windowName, 0, 0, 0, 0, 0, default, default, _instance,
                null);
        }

        return Handle.IsNull ? Marshal.GetLastPInvokeError() : null;
    }

    public uint RegisterMessage(string name)
    {
        return PInvoke.RegisterWindowMessage(name);
    }

    public int? AllowMessage(uint message)
    {
        return PInvoke.ChangeWindowMessageFilterEx(Handle, message, WINDOW_MESSAGE_FILTER_ACTION.MSGFLT_ALLOW)
            ? null
            : Marshal.GetLastPInvokeError();
    }

    public bool RegisterHotkey(int id, HOT_KEY_MODIFIERS modifiers, uint key)
    {
        return PInvoke.RegisterHotKey(Handle, id, modifiers, key);
    }

    public void UnregisterHotkey(int id)
    {
        _ = PInvoke.UnregisterHotKey(Handle, id);
    }

    public unsafe int? StartTimer(nuint id, uint intervalMs, uint toleranceMs)
    {
        return PInvoke.SetCoalescableTimer(Handle, id, intervalMs, null, toleranceMs) != 0
            ? null
            : Marshal.GetLastPInvokeError();
    }

    public void StopTimer(nuint id)
    {
        _ = PInvoke.KillTimer(Handle, id);
    }

    public bool RegisterSessionNotifications()
    {
        return PInvoke.WTSRegisterSessionNotification(Handle, PInvoke.NOTIFY_FOR_THIS_SESSION);
    }

    public void UnregisterSessionNotifications()
    {
        _ = PInvoke.WTSUnRegisterSessionNotification(Handle);
    }

    public void RunMessageLoop()
    {
        while (PInvoke.GetMessage(out var msg, default, 0, 0) > 0)
        {
            _ = PInvoke.TranslateMessage(in msg);
            PInvoke.DispatchMessage(in msg);
        }
    }

    public MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows)
    {
        return TrayMenu.Show(Handle, x, y, cleaning, startWithWindows);
    }

    public int? Post(uint message)
    {
        return PInvoke.PostMessage(Handle, message, default, default) ? null : Marshal.GetLastPInvokeError();
    }

    public int? Destroy()
    {
        return PInvoke.DestroyWindow(Handle) ? null : Marshal.GetLastPInvokeError();
    }

    public (int X, int Y)? CursorPosition()
    {
        return PInvoke.GetCursorPos(out var cursor) ? (cursor.X, cursor.Y) : null;
    }

    public void Quit()
    {
        PInvoke.PostQuitMessage(0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        return _onMessage is { } onMessage && onMessage(msg, wParam, lParam)
            ? default
            : PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }
}
