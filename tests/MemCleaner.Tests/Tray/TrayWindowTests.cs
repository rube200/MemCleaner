using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.Shell;
using MemCleaner.Platform;
using MemCleaner.Tray;
using Microsoft.Extensions.Time.Testing;

namespace MemCleaner.Tests.Tray;

public sealed class TrayWindowTests
{
    private const uint KeySelect = PInvoke.NIN_SELECT | PInvoke.NINF_KEY;
    private const uint MouseMove = 0x0200;
    private const uint LeftDoubleClick = 0x0203;
    private const uint BalloonClick = 0x0405;
    private const uint OtherSessionChange = 1;
    private const int AccessDenied = 5;
    private const int InvalidWindow = 1400;

    private static readonly string[] Refresh = ["OnRefreshRequested"];

    private readonly HostedTrayIconMock _icon = new();
    private readonly TrayWindowListenerMock _listener = new();
    private readonly NativeWindowMock _native = new();
    private readonly ReportingMock _reporting = new();
    private readonly TrayWindow _window;

    public TrayWindowTests()
    {
        _window = new TrayWindow(_native, _icon, _reporting.Reporter,
            new UnexpectedErrors(_reporting.Reporter, new FakeTimeProvider()));
    }


    [Theory]
    [InlineData(PInvoke.NIN_SELECT, true)]
    [InlineData(KeySelect, true)]
    [InlineData(PInvoke.WM_LBUTTONUP, false)]
    public void ClickFor_LeftClickOrEnter_Cleans(uint trayEvent, bool modernCallbacks)
    {
        Assert.Equal(TrayClick.Clean, TrayWindow.ClickFor(trayEvent, modernCallbacks));
    }

    [Theory]
    [InlineData(PInvoke.WM_CONTEXTMENU, true)]
    [InlineData(PInvoke.WM_RBUTTONUP, false)]
    public void ClickFor_RightClick_OpensTheMenu(uint trayEvent, bool modernCallbacks)
    {
        Assert.Equal(TrayClick.Menu, TrayWindow.ClickFor(trayEvent, modernCallbacks));
    }

    [Theory]
    [InlineData(PInvoke.WM_LBUTTONUP)]
    [InlineData(PInvoke.WM_RBUTTONUP)]
    public void ClickFor_RawButtonsWithModernCallbacks_DoNothing(uint trayEvent)
    {
        Assert.Equal(TrayClick.None, TrayWindow.ClickFor(trayEvent, true));
    }

    [Theory]
    [InlineData(MouseMove, true)]
    [InlineData(MouseMove, false)]
    [InlineData(LeftDoubleClick, false)]
    [InlineData(BalloonClick, true)]
    [InlineData(PInvoke.NIN_SELECT, false)]
    [InlineData(PInvoke.WM_CONTEXTMENU, false)]
    public void ClickFor_AnythingElse_DoesNothing(uint trayEvent, bool modernCallbacks)
    {
        Assert.Equal(TrayClick.None, TrayWindow.ClickFor(trayEvent, modernCallbacks));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 200)]
    [InlineData(-50, 10)]
    [InlineData(1920, -1080)]
    [InlineData(short.MinValue, short.MaxValue)]
    public void MenuAnchor_ReadsSignedScreenCoordinates(int x, int y)
    {
        var wParam = unchecked((nuint)(((uint)(ushort)y << 16) | (ushort)x));

        Assert.Equal((x, y), TrayWindow.MenuAnchor(wParam));
    }

    [Fact]
    public void Create_RegistersCreatesAndAttachesTheIcon()
    {
        Assert.Null(_window.Create(_listener));

        Assert.Equal(_native.Handle, _icon.AttachedTo);
        Assert.False(_native.Handle.IsNull);
    }

    [Fact]
    public void Create_WhenTheClassCannotBeRegistered_SaysSoAndStops()
    {
        _native.RegisterError = AccessDenied;

        Assert.Equal("Could not register the tray window (error 5).", _window.Create(_listener));
        Assert.True(_native.Handle.IsNull);
        Assert.Null(_icon.AttachedTo);
    }

    [Fact]
    public void Create_WhenTheWindowCannotBeCreated_SaysSoAndStops()
    {
        _native.CreateError = AccessDenied;

        Assert.Equal("Could not create the tray window (error 5).", _window.Create(_listener));
        Assert.Null(_icon.AttachedTo);
    }

    [Fact]
    public void Start_WhenEverythingWorks_RegistersTheHotkeyTimerAndMessages()
    {
        CreateWindow();

        Assert.Empty(_window.Start());

        Assert.Equal("Ctrl+Alt+M", _window.RegisteredHotkey);
        Assert.Equal((1, HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT | HOT_KEY_MODIFIERS.MOD_NOREPEAT,
            'M'), _native.Hotkey);
        Assert.Equal(((nuint)1, 3000u, 500u), Assert.Single(_native.StartedTimers));
        Assert.Equal("TaskbarCreated", Assert.Single(_native.RegisteredMessages));
        uint[] allowed = [NativeWindowMock.TaskbarCreated, WindowMessages.TrayIconCallback, WindowMessages.RemoteClean];
        Assert.Equal(allowed, _native.AllowedMessages);
    }

    [Fact]
    public void Start_WhenTheFirstMessageIsRefused_StillAllowsTheOthers()
    {
        CreateWindow();
        _native.AllowErrors[NativeWindowMock.TaskbarCreated] = AccessDenied;

        var warning = Assert.Single(_window.Start());

        Assert.Equal("Windows refused tray messages (error 5); tray clicks and relaunch-to-clean may not work.",
            warning);
        Assert.Equal(3, _native.AllowedMessages.Count);
    }

    [Theory]
    [InlineData(NativeWindowMock.TaskbarCreated)]
    [InlineData(WindowMessages.TrayIconCallback)]
    [InlineData(WindowMessages.RemoteClean)]
    public void Start_WhenAnyMessageIsRefused_Warns(uint refused)
    {
        CreateWindow();
        _native.AllowErrors[refused] = AccessDenied;

        Assert.StartsWith("Windows refused tray messages (error 5)", Assert.Single(_window.Start()));
    }

    [Fact]
    public void Start_WhenTheHotkeyIsTaken_WarnsAndHasNoHotkey()
    {
        CreateWindow();
        _native.HotkeyTaken = true;

        Assert.Equal("Ctrl+Alt+M is used by another app.", Assert.Single(_window.Start()));
        Assert.Null(_window.RegisteredHotkey);
    }

    [Fact]
    public void Start_WhenTheTimerFails_Warns()
    {
        CreateWindow();
        _native.TimerError = AccessDenied;

        Assert.Equal("Could not start the refresh timer (error 5); the tray icon won't update.",
            Assert.Single(_window.Start()));
    }

    [Fact]
    public void RunMessageLoop_RunsTheNativeLoop()
    {
        _window.RunMessageLoop();

        Assert.True(_native.LoopRan);
    }

    [Fact]
    public void ShowMenu_ShowsTheNativeMenuAndReturnsTheChoice()
    {
        _native.MenuChoice = MenuCommand.Exit;

        Assert.Equal(MenuCommand.Exit, _window.ShowMenu(10, 20, true, false));
        Assert.Equal((10, 20, true, false), _native.MenuShown);
    }

    [Fact]
    public void PostCleanDone_PostsTheMessage()
    {
        Assert.True(_window.PostCleanDone());

        Assert.Equal(WindowMessages.CleanDone, Assert.Single(_native.Posted));
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void PostCleanDone_WhenPostingFails_SaysTheResultCannotBeShown()
    {
        _native.PostError = AccessDenied;

        Assert.False(_window.PostCleanDone());

        Assert.Equal(new Notification("Memory clean finished", "The result could not be shown (error 5).",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
    }

    [Fact]
    public void PostCleanDone_AfterTheWindowIsGone_StaysQuiet()
    {
        _native.PostError = InvalidWindow;
        _native.Exists = false;

        Assert.False(_window.PostCleanDone());

        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Close_DestroysTheWindow()
    {
        _window.Close();

        Assert.Equal(1, _native.Destroys);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Close_WhenItFails_ReportsTheError()
    {
        _native.DestroyError = AccessDenied;

        _window.Close();

        Assert.Equal(new Notification("Could not exit", "Closing the tray window failed (error 5).",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR), Assert.Single(_reporting.Notifier.Shown));
    }

    [Theory]
    [InlineData(PInvoke.WM_HOTKEY, "OnCleanRequested")]
    [InlineData(WindowMessages.RemoteClean, "OnRemoteCleanRequested")]
    [InlineData(PInvoke.WM_TIMER, "OnRefreshRequested")]
    [InlineData(WindowMessages.CleanDone, "OnCleanFinished")]
    public void Message_IsPassedToTheListener(uint message, string call)
    {
        CreateWindow();

        Assert.True(_native.Send(message));

        Assert.Equal(call, Assert.Single(_listener.Calls));
    }

    [Theory]
    [InlineData(PInvoke.WM_DPICHANGED)]
    [InlineData(PInvoke.WM_DISPLAYCHANGE)]
    [InlineData(PInvoke.WM_SETTINGCHANGE)]
    public void DisplayChange_RedrawsTheIconAndLetsWindowsHandleItToo(uint message)
    {
        CreateWindow();

        Assert.False(_native.Send(message));

        Assert.Equal(1, _icon.PictureInvalidations);
        Assert.Equal(Refresh, _listener.Calls);
    }

    [Fact]
    public void TaskbarCreated_AddsTheIconAgain()
    {
        CreateWindow();
        Assert.Empty(_window.Start());

        Assert.True(_native.Send(NativeWindowMock.TaskbarCreated));

        Assert.Equal(1, _icon.ExplorerRestarts);
        Assert.Equal(Refresh, _listener.Calls);
    }

    [Fact]
    public void TaskbarCreated_BeforeStart_IsLeftToWindows()
    {
        CreateWindow();

        Assert.False(_native.Send(NativeWindowMock.TaskbarCreated));
        Assert.False(_native.Send(0));

        Assert.Equal(0, _icon.ExplorerRestarts);
    }

    [Fact]
    public void UnknownMessage_IsLeftToWindows()
    {
        CreateWindow();
        Assert.Empty(_window.Start());

        Assert.False(_native.Send(MouseMove));

        Assert.Empty(_listener.Calls);
    }

    [Theory]
    [InlineData(PInvoke.NIN_SELECT)]
    [InlineData(KeySelect)]
    public void TrayClick_Cleans(uint trayEvent)
    {
        CreateWindow();

        Assert.True(_native.Send(WindowMessages.TrayIconCallback, lParam: trayEvent));

        Assert.Equal("OnCleanRequested", Assert.Single(_listener.Calls));
    }

    [Fact]
    public void TrayRightClick_OpensTheMenuWhereWindowsSays()
    {
        CreateWindow();
        const UIntPtr anchor = unchecked(((uint)(ushort)-40 << 16) | 300u);

        Assert.True(_native.Send(WindowMessages.TrayIconCallback, anchor, PInvoke.WM_CONTEXTMENU));

        Assert.Equal((300, -40), _listener.MenuAt);
    }

    [Fact]
    public void TrayRightClick_WithClassicCallbacks_OpensTheMenuAtTheCursor()
    {
        _icon.ModernCallbacks = false;
        _native.Cursor = (15, 25);
        CreateWindow();

        Assert.True(_native.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.WM_RBUTTONUP));

        Assert.Equal((15, 25), _listener.MenuAt);
    }

    [Fact]
    public void TrayRightClick_WithoutACursorPosition_OpensNoMenu()
    {
        _icon.ModernCallbacks = false;
        CreateWindow();

        Assert.True(_native.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.WM_RBUTTONUP));

        Assert.Empty(_listener.Calls);
    }

    [Fact]
    public void TrayMouseMove_DoesNothing()
    {
        CreateWindow();

        Assert.True(_native.Send(WindowMessages.TrayIconCallback, lParam: MouseMove));

        Assert.Empty(_listener.Calls);
    }

    [Fact]
    public void SessionLock_StopsRefreshing()
    {
        CreateWindow();

        Assert.True(_native.Send(PInvoke.WM_WTSSESSION_CHANGE, PInvoke.WTS_SESSION_LOCK));

        Assert.Equal((nuint)1, Assert.Single(_native.StoppedTimers));
        Assert.Empty(_listener.Calls);
    }

    [Fact]
    public void SessionUnlock_RefreshesAndRestartsTheTimer()
    {
        CreateWindow();

        Assert.True(_native.Send(PInvoke.WM_WTSSESSION_CHANGE, PInvoke.WTS_SESSION_UNLOCK));

        Assert.Equal(Refresh, _listener.Calls);
        _ = Assert.Single(_native.StartedTimers);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void SessionUnlock_WhenTheTimerFails_Warns()
    {
        CreateWindow();
        _native.TimerError = AccessDenied;

        Assert.True(_native.Send(PInvoke.WM_WTSSESSION_CHANGE, PInvoke.WTS_SESSION_UNLOCK));

        Assert.Equal(new Notification("MemCleaner",
            "Could not start the refresh timer (error 5); the tray icon won't update.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
    }

    [Fact]
    public void OtherSessionChange_DoesNothing()
    {
        CreateWindow();

        Assert.True(_native.Send(PInvoke.WM_WTSSESSION_CHANGE, OtherSessionChange));

        Assert.Empty(_listener.Calls);
        Assert.Empty(_native.StoppedTimers);
        Assert.Empty(_native.StartedTimers);
    }

    [Fact]
    public void RemoteExit_ClosesTheWindow()
    {
        CreateWindow();

        Assert.True(_native.Send(WindowMessages.RemoteExit));

        Assert.Equal(1, _native.Destroys);
    }

    [Fact]
    public void Destroy_AfterStart_UndoesEverythingAndQuits()
    {
        CreateWindow();
        Assert.Empty(_window.Start());

        Assert.True(_native.Send(PInvoke.WM_DESTROY));

        Assert.Equal(1, Assert.Single(_native.UnregisteredHotkeys));
        Assert.Equal(1, _native.SessionUnregistrations);
        Assert.Equal(1, _icon.Closes);
        Assert.Equal(1, _native.Quits);
    }

    [Fact]
    public void Destroy_WithoutHotkeyOrSessionNotifications_OnlyRemovesTheIconAndQuits()
    {
        CreateWindow();
        _native.HotkeyTaken = true;
        _native.SessionNotificationsRefused = true;
        _ = Assert.Single(_window.Start());

        Assert.True(_native.Send(PInvoke.WM_DESTROY));

        Assert.Empty(_native.UnregisteredHotkeys);
        Assert.Equal(0, _native.SessionUnregistrations);
        Assert.Equal(1, _icon.Closes);
        Assert.Equal(1, _native.Quits);
    }

    [Fact]
    public void Message_WhenHandlingItThrows_ReportsTheErrorAndLetsWindowsHandleIt()
    {
        CreateWindow();
        _listener.Throws = new InvalidOperationException("broken");

        Assert.False(_native.Send(PInvoke.WM_HOTKEY));

        Assert.Equal(new Notification("Unexpected error", "broken", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_reporting.Notifier.Shown));
    }

    private void CreateWindow()
    {
        Assert.Null(_window.Create(_listener));
    }
}
