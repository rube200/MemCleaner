using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using MemCleaner.Platform.Native;
using MemCleaner.Reporting;

namespace MemCleaner.Tray.UI;

internal sealed class TrayWindow(TrayIcon icon, ProblemReporter reporter, UnexpectedErrors unexpectedErrors)
    : ITrayWindow
{
    private const string HotkeyName = "Ctrl+Alt+M";
    private const string TaskbarCreatedMessage = "TaskbarCreated";

    private const uint KeySelect = PInvoke.NIN_SELECT | PInvoke.NINF_KEY;
    private const nint LowWordMask = 0xFFFF;
    private const int HighWordShift = 16;

    private const nuint RefreshTimer = 1;
    private const uint RefreshIntervalMs = 3000;
    private const uint RefreshToleranceMs = 500;

    private const int HotkeyId = 1;
    private const HOT_KEY_MODIFIERS HotkeyModifiers = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT;
    private const uint HotkeyKey = 'M';

    private static TrayWindow? _current;

    private readonly UnexpectedErrors _unexpectedErrors = unexpectedErrors;
    private bool _hotkeyRegistered;

    private HWND _hwnd;
    private ITrayWindowListener? _listener;
    private bool _sessionNotifications;
    private uint _taskbarCreated;

    public string? RegisteredHotkey => _hotkeyRegistered ? HotkeyName : null;

    public unsafe string? Create(ITrayWindowListener listener)
    {
        _current = this;
        _listener = listener;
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

        icon.Attach(_hwnd);
        return null;
    }

    public List<string> Start()
    {
        var warnings = new List<string>();

        _taskbarCreated = PInvoke.RegisterWindowMessage(TaskbarCreatedMessage);
        if ((AllowMessage(_taskbarCreated) ?? AllowMessage(WindowMessages.TrayIconCallback) ??
                AllowMessage(WindowMessages.RemoteClean)) is { } filterError)
            warnings.Add(
                $"Windows refused tray messages (error {filterError}); tray clicks and relaunch-to-clean may not work.");

        _hotkeyRegistered =
            PInvoke.RegisterHotKey(_hwnd, HotkeyId, HotkeyModifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, HotkeyKey);
        if (!_hotkeyRegistered)
            warnings.Add($"{HotkeyName} is used by another app.");

        if (StartRefreshTimer() is { } timerProblem)
            warnings.Add(timerProblem);

        _sessionNotifications = PInvoke.WTSRegisterSessionNotification(_hwnd, PInvoke.NOTIFY_FOR_THIS_SESSION);
        return warnings;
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
        return TrayMenu.Show(_hwnd, x, y, cleaning, startWithWindows);
    }

    public bool PostCleanDone()
    {
        if (PInvoke.PostMessage(_hwnd, WindowMessages.CleanDone, default, default))
            return true;

        var error = Marshal.GetLastPInvokeError();
        if (PInvoke.IsWindow(_hwnd))
            reporter.ReportWithoutTray("Memory clean finished", $"The result could not be shown (error {error}).",
                Severity.Warning);
        return false;
    }

    public void Close()
    {
        if (!PInvoke.DestroyWindow(_hwnd))
            reporter.Report("Could not exit",
                $"Closing the tray window failed (error {Marshal.GetLastPInvokeError()}).", Severity.Error);
    }

    private int? AllowMessage(uint message)
    {
        return PInvoke.ChangeWindowMessageFilterEx(_hwnd, message, WINDOW_MESSAGE_FILTER_ACTION.MSGFLT_ALLOW)
            ? null
            : Marshal.GetLastPInvokeError();
    }

    private unsafe string? StartRefreshTimer()
    {
        if (PInvoke.SetCoalescableTimer(_hwnd, RefreshTimer, RefreshIntervalMs, null, RefreshToleranceMs) != 0)
            return null;

        return $"Could not start the refresh timer (error {Marshal.GetLastPInvokeError()}); " +
               "the tray icon won't update.";
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (_current is not { } window)
            return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);

        try
        {
            if (window.HandleMessage(msg, wParam, lParam))
                return default;
        }
        catch (Exception ex)
        {
            window._unexpectedErrors.Report(ex);
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private bool HandleMessage(uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case WindowMessages.TrayIconCallback:
                OnTrayEvent(wParam, lParam);
                return true;

            case PInvoke.WM_DPICHANGED:
            case PInvoke.WM_DISPLAYCHANGE:
            case PInvoke.WM_SETTINGCHANGE:
                icon.InvalidatePicture();
                _listener?.OnRefreshRequested();
                return false;

            case PInvoke.WM_HOTKEY:
                _listener?.OnCleanRequested();
                return true;

            case WindowMessages.RemoteClean:
                _listener?.OnRemoteCleanRequested();
                return true;

            case PInvoke.WM_TIMER:
                _listener?.OnRefreshRequested();
                return true;

            case PInvoke.WM_WTSSESSION_CHANGE:
                OnSessionChange((uint)wParam.Value);
                return true;

            case WindowMessages.CleanDone:
                _listener?.OnCleanFinished();
                return true;

            case WindowMessages.RemoteExit:
                Close();
                return true;

            case PInvoke.WM_DESTROY:
                OnDestroy();
                return true;
        }

        if (_taskbarCreated == 0 || msg != _taskbarCreated)
            return false;

        icon.ExplorerRestarted();
        _listener?.OnRefreshRequested();
        return true;
    }

    private void OnTrayEvent(WPARAM wParam, LPARAM lParam)
    {
        switch ((uint)(lParam.Value & LowWordMask))
        {
            case PInvoke.NIN_SELECT or KeySelect when icon.ModernCallbacks:
            case PInvoke.WM_LBUTTONUP when !icon.ModernCallbacks:
                _listener?.OnCleanRequested();
                break;
            case PInvoke.WM_CONTEXTMENU when icon.ModernCallbacks:
            {
                var anchor = unchecked((uint)wParam.Value);
                _listener?.OnMenuRequested(unchecked((short)anchor), unchecked((short)(anchor >> HighWordShift)));
                break;
            }
            case PInvoke.WM_RBUTTONUP when !icon.ModernCallbacks && PInvoke.GetCursorPos(out var cursor):
                _listener?.OnMenuRequested(cursor.X, cursor.Y);
                break;
        }
    }

    private void OnSessionChange(uint change)
    {
        switch (change)
        {
            case PInvoke.WTS_SESSION_LOCK:
                _ = PInvoke.KillTimer(_hwnd, RefreshTimer);
                break;
            case PInvoke.WTS_SESSION_UNLOCK:
                _listener?.OnRefreshRequested();
                if (StartRefreshTimer() is { } timerProblem)
                    reporter.Report(App.Name, timerProblem, Severity.Warning);
                break;
        }
    }

    private void OnDestroy()
    {
        if (_hotkeyRegistered)
            _ = PInvoke.UnregisterHotKey(_hwnd, HotkeyId);
        if (_sessionNotifications)
            _ = PInvoke.WTSUnRegisterSessionNotification(_hwnd);
        icon.Remove();
        IconRenderer.Release();
        PInvoke.PostQuitMessage(0);
    }
}
