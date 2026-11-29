using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using MemCleaner.Reporting;

namespace MemCleaner.Tray.UI;

internal static unsafe class TrayWindow
{
    public const string HotkeyName = "Ctrl+Alt+M";

    private const string TaskbarCreatedMessage = "TaskbarCreated";

    private const uint CleanDone = PInvoke.WM_APP + 2;
    private const uint KeySelect = PInvoke.NIN_SELECT | PInvoke.NINF_KEY;
    private const nint LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;

    private const nuint RefreshTimer = 1;
    private const uint RefreshIntervalMs = 3000;
    private const uint RefreshToleranceMs = 500;

    private const int HotkeyId = 1;
    private const HOT_KEY_MODIFIERS HotkeyModifiers = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT;
    private const uint HotkeyKey = 'M';

    private static HWND _hwnd;
    private static uint _taskbarCreated;
    private static bool _sessionNotifications;

    public static bool HotkeyRegistered { get; private set; }

    public static event Action? CleanRequested;
    public static event Action? RefreshRequested;
    public static event Action? CleanFinished;
    public static event Action<int, int>? MenuRequested;

    public static string? Create()
    {
        HINSTANCE instance = PInvoke.GetModuleHandle(default(PCWSTR));
        fixed (char* className = RunningInstance.WindowClass)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                lpszClassName = className
            };
            if (PInvoke.RegisterClassEx(in wc) == 0)
                return $"Could not register the tray window (error {Marshal.GetLastPInvokeError()}).";

            fixed (char* windowName = App.Name)
            {
                _hwnd = PInvoke.CreateWindowEx(0, className, windowName, 0, 0, 0, 0, 0, default, default, instance,
                    null);
            }
        }

        if (_hwnd.IsNull)
            return $"Could not create the tray window (error {Marshal.GetLastPInvokeError()}).";

        TrayIcon.Attach(_hwnd);
        return null;
    }

    public static List<string> Start()
    {
        var warnings = new List<string>();

        _taskbarCreated = PInvoke.RegisterWindowMessage(TaskbarCreatedMessage);
        if ((AllowMessage(_taskbarCreated) ?? AllowMessage(TrayIcon.CallbackMessage) ??
                AllowMessage(RunningInstance.CleanMessage)) is { } filterError)
            warnings.Add(
                $"Windows refused tray messages (error {filterError}); tray clicks and relaunch-to-clean may not work.");

        HotkeyRegistered =
            PInvoke.RegisterHotKey(_hwnd, HotkeyId, HotkeyModifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, HotkeyKey);
        if (!HotkeyRegistered)
            warnings.Add($"{HotkeyName} is used by another app.");

        if (StartRefreshTimer() is { } timerProblem)
            warnings.Add(timerProblem);

        _sessionNotifications = PInvoke.WTSRegisterSessionNotification(_hwnd, PInvoke.NOTIFY_FOR_THIS_SESSION);
        return warnings;
    }

    public static void RunMessageLoop()
    {
        while (PInvoke.GetMessage(out var msg, default, 0, 0) > 0)
        {
            _ = PInvoke.TranslateMessage(in msg);
            PInvoke.DispatchMessage(in msg);
        }
    }

    public static MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows)
    {
        return TrayMenu.Show(_hwnd, x, y, cleaning, startWithWindows);
    }

    public static bool PostCleanDone()
    {
        if (PInvoke.PostMessage(_hwnd, CleanDone, default, default))
            return true;

        var error = Marshal.GetLastPInvokeError();
        if (PInvoke.IsWindow(_hwnd))
            ProblemReporter.ReportWithoutTray("Memory clean finished",
                $"The result could not be shown (error {error}).", false);
        return false;
    }

    public static void Close()
    {
        if (!PInvoke.DestroyWindow(_hwnd))
            ProblemReporter.Report("Could not exit",
                $"Closing the tray window failed (error {Marshal.GetLastPInvokeError()}).", true);
    }

    private static string? StartRefreshTimer()
    {
        if (PInvoke.SetCoalescableTimer(_hwnd, RefreshTimer, RefreshIntervalMs, null, RefreshToleranceMs) != 0)
            return null;

        return $"Could not start the refresh timer (error {Marshal.GetLastPInvokeError()}); " +
               "the tray icon won't update.";
    }

    private static int? AllowMessage(uint message)
    {
        return PInvoke.ChangeWindowMessageFilterEx(_hwnd, message, WINDOW_MESSAGE_FILTER_ACTION.MSGFLT_ALLOW)
            ? null
            : Marshal.GetLastPInvokeError();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (HandleMessage(msg, wParam, lParam))
                return default;
        }
        catch (Exception ex)
        {
            UnexpectedErrors.Report(ex);
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private static bool HandleMessage(uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case TrayIcon.CallbackMessage:
                OnTrayEvent(wParam, lParam);
                return true;

            case PInvoke.WM_DPICHANGED:
            case PInvoke.WM_DISPLAYCHANGE:
            case PInvoke.WM_SETTINGCHANGE:
                TrayIcon.InvalidatePicture();
                RefreshRequested?.Invoke();
                return false;

            case PInvoke.WM_HOTKEY:
            case RunningInstance.CleanMessage:
                CleanRequested?.Invoke();
                return true;

            case PInvoke.WM_TIMER:
                RefreshRequested?.Invoke();
                return true;

            case PInvoke.WM_WTSSESSION_CHANGE:
                OnSessionChange((uint)wParam.Value);
                return true;

            case CleanDone:
                CleanFinished?.Invoke();
                return true;

            case RunningInstance.ExitMessage:
                Close();
                return true;

            case PInvoke.WM_DESTROY:
                OnDestroy();
                return true;
        }

        if (msg != _taskbarCreated || msg == 0)
            return false;

        TrayIcon.ExplorerRestarted();
        RefreshRequested?.Invoke();
        return true;
    }

    private static void OnTrayEvent(WPARAM wParam, LPARAM lParam)
    {
        switch ((uint)(lParam.Value & LowWordMask))
        {
            case PInvoke.NIN_SELECT or KeySelect when TrayIcon.ModernCallbacks:
            case PInvoke.WM_LBUTTONUP when !TrayIcon.ModernCallbacks:
                CleanRequested?.Invoke();
                break;
            case PInvoke.WM_CONTEXTMENU when TrayIcon.ModernCallbacks:
            {
                var anchor = unchecked((uint)wParam.Value);
                MenuRequested?.Invoke(unchecked((short)anchor), unchecked((short)(anchor >> HighWordShift)));
                break;
            }
            case PInvoke.WM_RBUTTONUP when !TrayIcon.ModernCallbacks && PInvoke.GetCursorPos(out var cursor):
                MenuRequested?.Invoke(cursor.X, cursor.Y);
                break;
        }
    }

    private static void OnSessionChange(uint change)
    {
        switch (change)
        {
            case PInvoke.WTS_SESSION_LOCK:
                _ = PInvoke.KillTimer(_hwnd, RefreshTimer);
                break;
            case PInvoke.WTS_SESSION_UNLOCK:
                RefreshRequested?.Invoke();
                if (StartRefreshTimer() is { } timerProblem)
                    ProblemReporter.Report(App.Name, timerProblem, false);
                break;
        }
    }

    private static void OnDestroy()
    {
        if (HotkeyRegistered)
            _ = PInvoke.UnregisterHotKey(_hwnd, HotkeyId);
        if (_sessionNotifications)
            _ = PInvoke.WTSUnRegisterSessionNotification(_hwnd);
        TrayIcon.Remove();
        IconRenderer.Release();
        PInvoke.PostQuitMessage(0);
    }
}
