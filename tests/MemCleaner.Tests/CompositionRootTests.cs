using System.ComponentModel;
using Windows.Win32;
using Windows.Win32.UI.Shell;
using MemCleaner.Platform;
using MemCleaner.Setup;
using MemCleaner.Tray;
using Microsoft.Extensions.Time.Testing;

namespace MemCleaner.Tests;

public sealed class CompositionRootTests
{
    private static readonly MemoryStatus Before = new(16 * Gb, 8 * Gb, 50, 2 * Gb, 0, 1 * Gb);
    private static readonly MemoryStatus After = new(16 * Gb, 12 * Gb, 25, 0, 0, 5 * Gb);

    private static readonly NOTIFY_ICON_MESSAGE[] AddedTwice =
    [
        NOTIFY_ICON_MESSAGE.NIM_ADD, NOTIFY_ICON_MESSAGE.NIM_SETVERSION, NOTIFY_ICON_MESSAGE.NIM_ADD,
        NOTIFY_ICON_MESSAGE.NIM_SETVERSION
    ];

    private readonly EnvironmentMock _environment = new();
    private readonly ExeCopyMock _exeCopy = new();
    private readonly FileDeletionMock _files = new();
    private readonly IconFactoryMock _icons = new();
    private readonly LogFileMock _logFile = new();
    private readonly MemoryMock _memory = new() { Status = Before, StatusAfterClean = After };
    private readonly NotifierMock _notifier = new();
    private readonly CompositionRoot _root;
    private readonly ShellRunAsMock _runAs = new();
    private readonly RunningInstanceMock _runningInstance = new();
    private readonly NotifyIconShellMock _shell = new();
    private readonly SingleInstanceMock _singleInstance = new();
    private readonly ScheduledTasksMock _tasks = new();
    private readonly NativeWindowMock _window = new();

    public CompositionRootTests()
    {
        _root = new CompositionRoot(new SystemServices(new ComMock(), _environment, _singleInstance,
            _runningInstance, _runAs, _logFile, new EventLogMock(), _notifier, _tasks, _files,
            new FileAccessMock(), _exeCopy, _memory, new PrivilegesMock(), new BackgroundModeMock(), _shell,
            _icons, _window, new FakeTimeProvider()));
    }

    [Fact]
    public void Run_StartsTheTrayWithMemoryUseInTheIcon()
    {
        Assert.Equal(0, _root.Run([]));

        Assert.True(_window.LoopRan);
        var add = _shell.Calls[0];
        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_ADD, add.Message);
        Assert.Equal("RAM 50% — 8.0 GB / 16.0 GB\nCache 2.0 GB\nClick or Ctrl+Alt+M to clean", add.Tip);
        Assert.Equal(50, Assert.Single(_icons.Created).Percent);
        Assert.Empty(_notifier.Shown);
        Assert.True(_singleInstance.Released);
    }

    [Fact]
    public void Run_ClickingTheIcon_CleansAndShowsWhatWasFreed()
    {
        _window.WhileRunning = () =>
        {
            Assert.True(_window.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.NIN_SELECT));
            _window.WaitForPost();
            Assert.True(_window.Send(Assert.Single(_window.Posted)));
        };

        Assert.Equal(0, _root.Run([]));

        Assert.Equal(WindowMessages.CleanDone, Assert.Single(_window.Posted));
        Assert.Equal(6, _memory.Ran.Count);
        var balloon = _shell.Calls[^1];
        Assert.StartsWith("Freed 4.0 GB in ", balloon.InfoTitle);
        Assert.Equal("RAM 50% → 25%\nFrom apps 4.0 GB · From file cache 0 MB", balloon.Info);
        Assert.Contains("\nLast cleaned just now (−4.0 GB)\n", _shell.Calls[^2].Tip);
    }

    [Fact]
    public void Run_WhenTheHotkeyIsTaken_ShowsTheWarningInTheTray()
    {
        _window.HotkeyTaken = true;

        Assert.Equal(0, _root.Run([]));

        var warning = _shell.Calls[^1];
        Assert.Equal(("MemCleaner", "Ctrl+Alt+M is used by another app."), (warning.InfoTitle, warning.Info));
        Assert.EndsWith("\nClick to clean", _shell.Calls[0].Tip);
        Assert.Equal(("MemCleaner: Ctrl+Alt+M is used by another app.", Severity.Warning),
            Assert.Single(_logFile.Lines));
        Assert.Empty(_notifier.Shown);
    }

    [Fact]
    public void Run_WhenExplorerRestarts_AddsTheIconAgain()
    {
        _window.WhileRunning = () => Assert.True(_window.Send(NativeWindowMock.TaskbarCreated));

        Assert.Equal(0, _root.Run([]));

        Assert.Equal(AddedTwice, _shell.Messages);
        Assert.Equal(2, _icons.Created.Count);
    }

    [Fact]
    public void Run_StartWithWindowsFromTheMenu_RegistersTheTask()
    {
        _window.MenuChoice = MenuCommand.StartWithWindows;
        _window.WhileRunning = () =>
            Assert.True(_window.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.WM_CONTEXTMENU));

        Assert.Equal(0, _root.Run([]));

        Assert.Equal((0, 0, false, false), _window.MenuShown);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void Run_StartWithWindowsWhenAnotherUserIsLoggedIn_ShowsWhyInTheTray()
    {
        _environment.LoggedInUser = @"OFFICE\sam";
        _window.MenuChoice = MenuCommand.StartWithWindows;
        _window.WhileRunning = () =>
            Assert.True(_window.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.WM_CONTEXTMENU));

        Assert.Equal(0, _root.Run([]));

        var warning = _shell.Calls[^1];
        Assert.Equal(("Can't start with Windows from here",
            @"MemCleaner runs as OFFICE\alex, but OFFICE\sam is logged in."), (warning.InfoTitle, warning.Info));
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Run_StartWithWindowsFromDownloads_InstallsTheLockedExe()
    {
        const string exe = @"C:\Users\alex\Downloads\MemCleaner.exe";
        _environment.ProcessPath = exe;
        _exeCopy.Alone = true;
        _window.MenuChoice = MenuCommand.StartWithWindows;
        _window.WhileRunning = () =>
            Assert.True(_window.Send(WindowMessages.TrayIconCallback, lParam: PInvoke.WM_CONTEXTMENU));

        Assert.Equal(0, _root.Run([]));

        Assert.Equal((exe, EnvironmentMock.InstalledExe), (_exeCopy.Locked, _exeCopy.Copied));
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
        Assert.Equal("Start with Windows is on", _shell.Calls[^1].InfoTitle);
    }

    [Fact]
    public void Run_NewerVersionFromDownloads_UpdatesTheInstalledCopy()
    {
        const string exe = @"C:\Users\alex\Downloads\MemCleaner.exe";
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = exe;
        _exeCopy.Installed = true;
        _exeCopy.Alone = true;
        _exeCopy.Versions[exe] = new Version(1, 2);

        Assert.Equal(0, _root.Run([]));

        Assert.Equal("MemCleaner is updated", _shell.Calls[^1].InfoTitle);
        Assert.Equal((exe, EnvironmentMock.InstalledExe), (_exeCopy.Locked, _exeCopy.Copied));
    }

    [Fact]
    public void Run_RemoteExit_RemovesTheIconAndQuits()
    {
        _window.WhileRunning = () => Assert.True(_window.Send(WindowMessages.RemoteExit));

        Assert.Equal(0, _root.Run([]));

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_DELETE, _shell.Calls[^1].Message);
        Assert.Equal(1, Assert.Single(_window.UnregisteredHotkeys));
        Assert.Equal(1, _icons.Releases);
        Assert.Equal(1, _window.Quits);
    }

    [Fact]
    public void Run_WhenTheWindowCannotBeCreated_ReportsAndStops()
    {
        _window.CreateError = 5;

        Assert.Equal(1, _root.Run([]));

        Assert.Equal(new Notification("Could not start", "Could not create the tray window (error 5).",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR), Assert.Single(_notifier.Shown));
        Assert.Empty(_shell.Calls);
        Assert.False(_window.LoopRan);
    }

    [Fact]
    public void Run_Uninstall_RemovesTheTaskAndTheExe()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;

        Assert.Equal(0, _root.Run([Uninstaller.Switch]));

        Assert.Empty(_tasks.Commands);
        Assert.Equal(EnvironmentMock.InstalledExe, Assert.Single(_files.Moved).From);
        Assert.Equal(new Notification("Uninstalled", "Removed the startup task. Deleted MemCleaner.exe.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO), Assert.Single(_notifier.Shown));
        Assert.False(_window.LoopRan);
    }

    [Fact]
    public void Run_UninstallFromDownloads_PointsToTheInstalledCopy()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";
        _exeCopy.Installed = true;

        Assert.Equal(0, _root.Run([Uninstaller.Switch]));

        var shown = Assert.Single(_notifier.Shown);
        Assert.Equal("Not fully uninstalled", shown.Title);
        Assert.Contains(EnvironmentMock.InstalledExe, shown.Text);
    }

    [Fact]
    public void Run_WithoutAdministrator_RestartsAsAdministrator()
    {
        _environment.IsAdministrator = false;

        Assert.Equal(0, _root.Run([]));

        Assert.Equal((EnvironmentMock.InstalledExe, ""), _runAs.Started);
        Assert.False(_window.LoopRan);
    }

    [Fact]
    public void Run_WhenTheTrayIsAlreadyRunning_OnlyAsksItToClean()
    {
        _runningInstance.AnswersAfter = 1;

        Assert.Equal(0, _root.Run([]));

        Assert.False(_window.LoopRan);
        Assert.Null(_runAs.Started);
        Assert.Empty(_notifier.Shown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_NewerThanTheRunningOne_ClosesItAndStartsTheTray(bool closes)
    {
        const string running = @"C:\Old\MemCleaner.exe";
        _runningInstance.Exe = running;
        _runningInstance.Stopped = closes;
        _exeCopy.Installed = true;
        _exeCopy.Versions[running] = new Version(0, 9);

        Assert.Equal(closes ? 0 : 1, _root.Run([]));

        Assert.NotNull(_runningInstance.StopTimeoutMs);
        Assert.Equal(closes, _window.LoopRan);
        Notification[] expected = closes
            ? []
            :
            [
                new Notification("Could not start the newer version",
                    "MemCleaner is still running. Exit it and try again.", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR)
            ];
        Assert.Equal(expected, _notifier.Shown);
    }

    [Fact]
    public void Run_WhenTheRunningVersionCannotBeRead_WarnsAndAsksItToClean()
    {
        _runningInstance.ExePathFails = new Win32Exception(5, "Access is denied.");
        _runningInstance.AnswersAfter = 1;

        Assert.Equal(0, _root.Run([]));

        Assert.Equal(new Notification("Could not check the version of the running MemCleaner", "Access is denied.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_notifier.Shown));
        Assert.False(_window.LoopRan);
    }

    [Fact]
    public void Run_WhileAnotherCopyIsStarting_SignalsIt()
    {
        _singleInstance.AlreadyClaimed = true;
        _runningInstance.AnswersAfter = 2;

        Assert.Equal(0, _root.Run([]));

        Assert.False(_window.LoopRan);
        Assert.Empty(_notifier.Shown);
    }

    [Fact]
    public void ReportCrash_RemovesTheIconAndShowsTheError()
    {
        Assert.Equal(0, _root.Run([]));

        _root.ReportCrash(new InvalidOperationException("broken"));

        Assert.Equal(NOTIFY_ICON_MESSAGE.NIM_DELETE, _shell.Calls[^1].Message);
        Assert.Equal(0, _icons.Releases);
        Assert.Equal(new Notification("Unexpected error, closing", "broken", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_notifier.Shown));
        Assert.StartsWith("Unexpected error, closing: System.InvalidOperationException: broken",
            Assert.Single(_logFile.Lines).Text);
    }

    [Fact]
    public void ReportCrash_WithoutAnException_SaysTheErrorIsUnknown()
    {
        _root.ReportCrash("not an exception");

        Assert.Equal(
            new Notification("Unexpected error, closing", "Unknown error", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_notifier.Shown));
    }
}
