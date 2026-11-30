using System.Collections.Generic;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using MemCleaner.Reporting;

namespace MemCleaner.Tray;

internal sealed class TrayWindow(
    INativeWindow window,
    IHostedTrayIcon icon,
    ProblemReporter reporter,
    UnexpectedErrors unexpectedErrors) : ITrayWindow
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

    private bool _hotkeyRegistered;
    private bool _sessionNotifications;
    private uint _taskbarCreated;

    public string? RegisteredHotkey => _hotkeyRegistered ? HotkeyName : null;

    public string? Create(ITrayWindowListener listener)
    {
        if (window.RegisterClass((msg, wParam, lParam) => Dispatch(listener, msg, wParam, lParam)) is { } registerError)
            return $"Could not register the tray window (error {registerError}).";

        if (window.Create() is { } createError)
            return $"Could not create the tray window (error {createError}).";

        icon.Attach(window.Handle);
        return null;
    }

    public List<string> Start()
    {
        var warnings = new List<string>();

        _taskbarCreated = window.RegisterMessage(TaskbarCreatedMessage);
        var taskbarFilterError = window.AllowMessage(_taskbarCreated);
        var trayFilterError = window.AllowMessage(WindowMessages.TrayIconCallback);
        var remoteFilterError = window.AllowMessage(WindowMessages.RemoteClean);
        if ((taskbarFilterError ?? trayFilterError ?? remoteFilterError) is { } filterError)
            warnings.Add(
                $"Windows refused tray messages (error {filterError}); tray clicks and relaunch-to-clean may not work.");

        _hotkeyRegistered =
            window.RegisterHotkey(HotkeyId, HotkeyModifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT, HotkeyKey);
        if (!_hotkeyRegistered)
            warnings.Add($"{HotkeyName} is used by another app.");

        if (StartRefreshTimer() is { } timerProblem)
            warnings.Add(timerProblem);

        _sessionNotifications = window.RegisterSessionNotifications();
        return warnings;
    }

    public void RunMessageLoop()
    {
        window.RunMessageLoop();
    }

    public MenuCommand ShowMenu(int x, int y, bool cleaning, bool startWithWindows)
    {
        return window.ShowMenu(x, y, cleaning, startWithWindows);
    }

    public bool PostCleanDone()
    {
        if (window.Post(WindowMessages.CleanDone) is not { } error)
            return true;

        if (window.Exists)
            reporter.ReportWithoutTray("Memory clean finished", $"The result could not be shown (error {error}).",
                Severity.Warning);
        return false;
    }

    public void Close()
    {
        if (window.Destroy() is { } error)
            reporter.Report("Could not exit", $"Closing the tray window failed (error {error}).", Severity.Error);
    }

    public static TrayClick ClickFor(uint trayEvent, bool modernCallbacks)
    {
        return trayEvent switch
        {
            PInvoke.NIN_SELECT or KeySelect when modernCallbacks => TrayClick.Clean,
            PInvoke.WM_LBUTTONUP when !modernCallbacks => TrayClick.Clean,
            PInvoke.WM_CONTEXTMENU when modernCallbacks => TrayClick.Menu,
            PInvoke.WM_RBUTTONUP when !modernCallbacks => TrayClick.Menu,
            _ => TrayClick.None
        };
    }

    public static (int X, int Y) MenuAnchor(nuint wParam)
    {
        var anchor = unchecked((uint)wParam);
        return (unchecked((short)anchor), unchecked((short)(anchor >> HighWordShift)));
    }

    private string? StartRefreshTimer()
    {
        return window.StartTimer(RefreshTimer, RefreshIntervalMs, RefreshToleranceMs) is { } error
            ? $"Could not start the refresh timer (error {error}); the tray icon won't update."
            : null;
    }

    private bool Dispatch(ITrayWindowListener listener, uint msg, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            return HandleMessage(listener, msg, wParam, lParam);
        }
        catch (Exception ex)
        {
            unexpectedErrors.Report(ex);
            return false;
        }
    }

    private bool HandleMessage(ITrayWindowListener listener, uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case WindowMessages.TrayIconCallback:
                OnTrayEvent(listener, wParam, lParam);
                return true;

            case PInvoke.WM_DPICHANGED:
            case PInvoke.WM_DISPLAYCHANGE:
            case PInvoke.WM_SETTINGCHANGE:
                icon.InvalidatePicture();
                listener.OnRefreshRequested();
                return false;

            case PInvoke.WM_HOTKEY:
                listener.OnCleanRequested();
                return true;

            case WindowMessages.RemoteClean:
                listener.OnRemoteCleanRequested();
                return true;

            case PInvoke.WM_TIMER:
                listener.OnRefreshRequested();
                return true;

            case PInvoke.WM_WTSSESSION_CHANGE:
                OnSessionChange(listener, (uint)wParam.Value);
                return true;

            case WindowMessages.CleanDone:
                listener.OnCleanFinished();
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
        listener.OnRefreshRequested();
        return true;
    }

    private void OnTrayEvent(ITrayWindowListener listener, WPARAM wParam, LPARAM lParam)
    {
        var click = ClickFor((uint)(lParam.Value & LowWordMask), icon.ModernCallbacks);
        switch (click)
        {
            case TrayClick.None:
                break;
            case TrayClick.Clean:
                listener.OnCleanRequested();
                break;
            case TrayClick.Menu:
                OpenMenu(listener, wParam);
                break;
            default:
                throw new InvalidOperationException($"Unknown tray click {(int)click}.");
        }
    }

    private void OpenMenu(ITrayWindowListener listener, WPARAM wParam)
    {
        if (icon.ModernCallbacks)
        {
            var (x, y) = MenuAnchor(wParam.Value);
            listener.OnMenuRequested(x, y);
        }
        else if (window.CursorPosition() is var (x, y))
        {
            listener.OnMenuRequested(x, y);
        }
    }

    private void OnSessionChange(ITrayWindowListener listener, uint change)
    {
        switch (change)
        {
            case PInvoke.WTS_SESSION_LOCK:
                window.StopTimer(RefreshTimer);
                break;
            case PInvoke.WTS_SESSION_UNLOCK:
                listener.OnRefreshRequested();
                if (StartRefreshTimer() is { } timerProblem)
                    reporter.Report(App.Name, timerProblem, Severity.Warning);
                break;
        }
    }

    private void OnDestroy()
    {
        if (_hotkeyRegistered)
            window.UnregisterHotkey(HotkeyId);
        if (_sessionNotifications)
            window.UnregisterSessionNotifications();
        icon.Close();
        window.Quit();
    }
}
