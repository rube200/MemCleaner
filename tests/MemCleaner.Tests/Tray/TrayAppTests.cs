using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using MemCleaner.Setup;
using MemCleaner.Tray;
using Microsoft.Extensions.Time.Testing;

namespace MemCleaner.Tests.Tray;

public sealed class TrayAppTests
{
    private const string DownloadedExe = @"C:\Users\alex\Downloads\MemCleaner.exe";
    private static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan RemoteCleanCooldown = TimeSpan.FromSeconds(10);

    private static readonly MemoryStatus Before = new(16 * Gb, 8 * Gb, 50, 2 * Gb, 0, 1 * Gb);
    private static readonly MemoryStatus After = new(16 * Gb, 12 * Gb, 25, 0, 0, 5 * Gb);

    private readonly TrayApp _app;
    private readonly BackgroundModeMock _backgroundMode = new();
    private readonly ComMock _com = new();
    private readonly EnvironmentMock _environment = new();
    private readonly ExeCopyMock _exeCopy = new();
    private readonly FileAccessMock _fileAccess = new();
    private readonly TrayIconMock _icon = new();
    private readonly MemoryMock _memory = new() { Status = Before, StatusAfterClean = After };
    private readonly PrivilegesMock _privileges = new();
    private readonly ReportingMock _reporting = new();
    private readonly ScheduledTasksMock _tasks = new();
    private readonly FakeTimeProvider _time = new();
    private readonly TrayWindowMock _window = new();

    public TrayAppTests()
    {
        var cleaner = new Cleaner(_memory, _privileges);
        _app = new TrayApp(_window, _icon, cleaner, new CleanJob(cleaner, _backgroundMode),
            new StartupTask(_tasks, _fileAccess, _exeCopy, _environment), _reporting.Reporter,
            _reporting.EventLog, _backgroundMode, _com, _time);
    }

    private string LastTooltip => _icon.Updates[^1].Tooltip;

    private void RunFromDownloads()
    {
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Alone = true;
        _window.MenuChoice = MenuCommand.StartWithWindows;
        Assert.Equal(0, _app.Run());
    }

    private void RunWithOlderCopyInstalled()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;
        _exeCopy.Alone = true;
        _exeCopy.Versions[DownloadedExe] = new Version(1, 2);
        Assert.Equal(0, _app.Run());
    }

    [Fact]
    public void Run_StartsQuietlyAndRunsTheMessageLoop()
    {
        Assert.Equal(0, _app.Run());

        Assert.True(_window.LoopRan);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Run_ShowsMemoryUseRightAway()
    {
        Assert.Equal(0, _app.Run());

        var (percent, tooltip) = Assert.Single(_icon.Updates);
        Assert.Equal(50, percent);
        Assert.Equal("RAM 50% — 8.0 GB / 16.0 GB\nCache 2.0 GB\nClick or Ctrl+Alt+M to clean", tooltip);
    }

    [Fact]
    public void Run_WhenTheWindowCannotBeCreated_ReportsAndStops()
    {
        _window.CreateProblem = "Could not create the tray window (error 5).";

        Assert.Equal(1, _app.Run());

        Assert.Equal(new Notification("Could not start", "Could not create the tray window (error 5).",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR), Assert.Single(_reporting.Notifier.Shown));
        Assert.False(_window.LoopRan);
        Assert.Empty(_icon.Updates);
    }

    [Fact]
    public void Run_CollectsEveryStartupProblemInOneWarning()
    {
        _window.StartWarnings.Add("Ctrl+Alt+M is used by another app.");
        _privileges.Result = false;
        _reporting.EventLog.RegisterError = "Access is denied.";
        _tasks.Fails = new InvalidOperationException("Task Scheduler is off.");

        Assert.Equal(0, _app.Run());

        Assert.Equal(new Notification("MemCleaner",
            "Ctrl+Alt+M is used by another app.\n" +
            "Could not enable the privileges needed to clean memory; cleaning may fail.\n" +
            "Could not register the Event Log source: Access is denied.\n" +
            "Could not check Start with Windows: Task Scheduler is off.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
    }

    [Fact]
    public void Run_WhenEfficiencyModeCannotBeTurnedOn_Warns()
    {
        _backgroundMode.EnterSucceeds = false;

        Assert.Equal(0, _app.Run());

        Assert.Equal("Could not turn on efficiency mode.", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Run_WhenComFails_SkipsStartWithWindows()
    {
        _com.Result = new HRESULT(unchecked((int)0x80004005));
        _tasks.Fails = new InvalidOperationException("Should not be asked.");

        Assert.Equal(0, _app.Run());

        Assert.Equal("Could not start COM (error 0x80004005); Start with Windows won't work.",
            Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Run_WhenStartWithWindowsPointsElsewhere_Warns()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal(0, _app.Run());

        Assert.StartsWith("Start with Windows still starts MemCleaner from",
            Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Run_WhenTheStartupExeCanBeChanged_WarnsAndKeepsStartWithWindowsOn()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        Assert.Equal(0, _app.Run());
        _window.OpenMenu();

        Assert.StartsWith($"{EnvironmentMock.InstalledExe} can be changed without administrator rights.",
            Assert.Single(_reporting.Notifier.Shown).Text);
        Assert.True(_window.MenuShown!.Value.StartWithWindows);
    }

    [Fact]
    public void Run_WhenStartWithWindowsUsesAnOlderCopy_ReplacesIt()
    {
        RunWithOlderCopyInstalled();

        Assert.Equal(EnvironmentMock.InstalledExe, _exeCopy.Copied);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
        Assert.Equal("MemCleaner is updated", Assert.Single(_icon.Balloons).Title);
        Assert.Empty(_reporting.Notifier.Shown);
        Assert.True(_window.LoopRan);
        _window.OpenMenu();
        Assert.True(_window.MenuShown!.Value.StartWithWindows);
    }

    [Fact]
    public void Run_WhenTheUpdateFails_WarnsAndKeepsRunning()
    {
        _exeCopy.CopyError = new InvalidOperationException("In use.");

        RunWithOlderCopyInstalled();

        Assert.Equal($"Could not update {EnvironmentMock.InstalledExe}: In use.",
            Assert.Single(_reporting.Notifier.Shown).Text);
        Assert.True(_window.LoopRan);
    }

    [Fact]
    public void Run_WhenTheUpdatedCopyCanBeChanged_Warns()
    {
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        RunWithOlderCopyInstalled();

        Assert.Equal($"{EnvironmentMock.InstalledExe} can be changed without administrator rights. " +
                     "Exit MemCleaner, delete that and copy it there again.",
            Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Run_LocksTheExe()
    {
        Assert.Equal(0, _app.Run());

        Assert.Equal(EnvironmentMock.InstalledExe, _exeCopy.Locked);
    }

    [Fact]
    public void Run_WhenTheExeCannotBeLocked_WarnsAndKeepsRunning()
    {
        _exeCopy.LockError = new InvalidOperationException("In use.");

        Assert.Equal(0, _app.Run());

        Assert.True(_window.LoopRan);
        Assert.Equal("Could not lock MemCleaner.exe, so it can't copy itself to Program Files: In use.",
            Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Refresh_KeepsTheLastReadingWhenMemoryCannotBeRead()
    {
        Assert.Equal(0, _app.Run());
        _memory.Status = null;

        _window.Refresh();

        Assert.Equal(50, _icon.Updates[^1].Percent);
    }

    [Fact]
    public void Refresh_WithoutAnyReading_ShowsUnknown()
    {
        _memory.Status = null;

        Assert.Equal(0, _app.Run());

        var (percent, tooltip) = Assert.Single(_icon.Updates);
        Assert.Null(percent);
        Assert.Equal("MemCleaner — memory use unavailable\nClick or Ctrl+Alt+M to clean", tooltip);
    }

    [Fact]
    public void Refresh_WithoutTheHotkey_OnlyMentionsClicking()
    {
        _window.RegisteredHotkey = null;

        Assert.Equal(0, _app.Run());

        Assert.EndsWith("\nClick to clean", LastTooltip);
    }

    [Fact]
    public void Clean_ShowsCleaningThenWhatWasFreed()
    {
        Assert.Equal(0, _app.Run());

        _window.Clean();
        Assert.Equal("MemCleaner — cleaning…", LastTooltip);
        _window.FinishClean();

        var balloon = Assert.Single(_icon.Balloons);
        Assert.StartsWith("Freed 4.0 GB in ", balloon.Title);
        Assert.Equal("RAM 50% → 25%\nFrom apps 4.0 GB · From file cache 0 MB", balloon.Text);
        Assert.Equal(NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO, balloon.Flags);
        Assert.Contains("\nLast cleaned just now (−4.0 GB)\n", LastTooltip);
    }

    [Fact]
    public void Clean_LaterTooltip_SaysHowLongAgo()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.FinishClean();
        _time.Advance(FiveMinutes);

        _window.Refresh();

        Assert.Contains("\nLast cleaned 5 min ago (−4.0 GB)\n", LastTooltip);
    }

    [Fact]
    public void Clean_WithFailedSteps_WarnsWithTheFailures()
    {
        _memory.Problems["PurgeStandbyList"] = "Access is denied";
        Assert.Equal(0, _app.Run());

        _window.Clean();
        _window.FinishClean();

        Assert.Empty(_icon.Balloons);
        var warning = Assert.Single(_reporting.Notifier.Shown);
        Assert.StartsWith("Partly cleaned: freed 4.0 GB in ", warning.Title);
        Assert.EndsWith("\nFailed: standby list (Access is denied)", warning.Text);
        Assert.Equal(NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING, warning.Flags);
    }

    [Fact]
    public void Clean_WhenItCrashes_ReportsTheError()
    {
        _memory.Throws = new InvalidOperationException("broken");
        Assert.Equal(0, _app.Run());

        _window.Clean();
        _window.FinishClean();

        Assert.Equal(new Notification("Memory clean failed", "broken", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_reporting.Notifier.Shown));
        Assert.DoesNotContain("Last cleaned", LastTooltip);
    }

    [Fact]
    public void CleanDone_WithoutAFinishedClean_IsIgnored()
    {
        Assert.Equal(0, _app.Run());
        var updates = _icon.Updates.Count;

        _window.SendCleanDone();

        Assert.Empty(_reporting.Notifier.Shown);
        Assert.Empty(_icon.Balloons);
        Assert.Equal(updates, _icon.Updates.Count);
    }

    [Fact]
    public void Clean_WhileCleaning_DoesNotStartAnother()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.WaitForCleanDone();
        var updates = _icon.Updates.Count;

        _window.Clean();

        Assert.Equal(updates, _icon.Updates.Count);
        Assert.Equal(6, _memory.Ran.Count);
    }

    [Fact]
    public void RemoteClean_FirstRequest_Cleans()
    {
        Assert.Equal(0, _app.Run());

        _window.RemoteClean();
        _window.FinishClean();

        Assert.StartsWith("Freed 4.0 GB in ", Assert.Single(_icon.Balloons).Title);
    }

    [Fact]
    public void RemoteClean_RightAfterAClean_IsIgnored()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.FinishClean();
        _time.Advance(RemoteCleanCooldown - TimeSpan.FromMilliseconds(1));

        _window.RemoteClean();

        Assert.Equal(6, _memory.Ran.Count);
        Assert.DoesNotContain("cleaning…", LastTooltip);
    }

    [Fact]
    public void RemoteClean_AfterTheCooldown_Cleans()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.FinishClean();
        _time.Advance(RemoteCleanCooldown);

        _window.RemoteClean();
        _window.FinishClean();

        Assert.Equal(2, _icon.Balloons.Count);
    }

    [Fact]
    public void Clean_FromTheUser_IgnoresTheCooldown()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.FinishClean();

        _window.Clean();
        _window.FinishClean();

        Assert.Equal(2, _icon.Balloons.Count);
    }

    [Fact]
    public void Menu_ShowsWhereClickedAndTheCurrentState()
    {
        Assert.Equal(0, _app.Run());

        _window.OpenMenu(30, 40);

        Assert.Equal((30, 40, false, false), _window.MenuShown);
    }

    [Fact]
    public void Menu_WhileCleaning_ShowsCleaning()
    {
        Assert.Equal(0, _app.Run());
        _window.Clean();
        _window.WaitForCleanDone();

        _window.OpenMenu();

        Assert.True(_window.MenuShown!.Value.Cleaning);
    }

    [Fact]
    public void Menu_WhenStartWithWindowsIsOn_ShowsItChecked()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();

        Assert.True(_window.MenuShown!.Value.StartWithWindows);
    }

    [Fact]
    public void Menu_Dismissed_DoesNothing()
    {
        _window.MenuChoice = MenuCommand.None;
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();

        Assert.Equal(50, Assert.Single(_icon.Updates).Percent);
        Assert.Equal(0, _window.Closes);
    }

    [Fact]
    public void Menu_CleanMemory_Cleans()
    {
        _window.MenuChoice = MenuCommand.Clean;
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();
        _window.FinishClean();

        Assert.Single(_icon.Balloons);
    }

    [Fact]
    public void Menu_Exit_ClosesTheWindow()
    {
        _window.MenuChoice = MenuCommand.Exit;
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();

        Assert.Equal(1, _window.Closes);
    }

    [Fact]
    public void Menu_UnknownCommand_Throws()
    {
        _window.MenuChoice = (MenuCommand)99;
        Assert.Equal(0, _app.Run());

        Assert.Equal("Unknown menu command 99.",
            Assert.Throws<InvalidOperationException>(() => _window.OpenMenu()).Message);
    }

    [Fact]
    public void Menu_StartWithWindows_WhenTheTaskIsAlreadyGone_SaysSoAndTurnsOff()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _window.MenuChoice = MenuCommand.StartWithWindows;
        Assert.Equal(0, _app.Run());
        _tasks.Commands.Clear();

        _window.OpenMenu();
        _window.OpenMenu();

        Assert.Equal(new Notification("Start with Windows", "It was already turned off outside MemCleaner.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
        Assert.False(_window.MenuShown!.Value.StartWithWindows);
    }

    [Fact]
    public void Menu_StartWithWindows_TurnsItOnAndOff()
    {
        _window.MenuChoice = MenuCommand.StartWithWindows;
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);

        _window.OpenMenu();
        Assert.Empty(_tasks.Commands);
        Assert.True(_window.MenuShown!.Value.StartWithWindows);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Menu_StartWithWindows_OutsideProgramFiles_ExplainsAndStaysOff()
    {
        _window.MenuChoice = MenuCommand.StartWithWindows;
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";
        Assert.Equal(0, _app.Run());

        _window.OpenMenu();
        _window.OpenMenu();

        Assert.False(_window.MenuShown!.Value.StartWithWindows);
        Assert.Equal(2, _reporting.Notifier.Shown.Count);
        Assert.Equal("Can't start with Windows from here", _reporting.Notifier.Shown[0].Title);
    }

    [Fact]
    public void Menu_StartWithWindows_WhenTheCopyThereIsNewer_UsesItAsItIs()
    {
        _exeCopy.Installed = true;
        _exeCopy.Versions[EnvironmentMock.InstalledExe] = new Version(1, 1);
        RunFromDownloads();

        _window.OpenMenu();

        Assert.Null(_exeCopy.Copied);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
        Assert.Equal("Start with Windows is on", Assert.Single(_icon.Balloons).Title);
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Menu_StartWithWindows_FromDownloads_InstallsAndTurnsItOn(bool installed)
    {
        _exeCopy.Installed = installed;
        RunFromDownloads();

        _window.OpenMenu();

        Assert.Equal(EnvironmentMock.InstalledExe, _exeCopy.Copied);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
        Assert.Equal("Start with Windows is on", Assert.Single(_icon.Balloons).Title);
        Assert.Empty(_reporting.Notifier.Shown);

        _window.MenuChoice = MenuCommand.None;
        _window.OpenMenu();
        Assert.True(_window.MenuShown!.Value.StartWithWindows);
    }

    [Fact]
    public void Menu_StartWithWindows_WhenTheCopyCanBeChanged_WarnsAndStaysOff()
    {
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;
        RunFromDownloads();

        _window.OpenMenu();
        _window.OpenMenu();

        Assert.False(_window.MenuShown!.Value.StartWithWindows);
        Assert.Equal("Can't start with Windows", _reporting.Notifier.Shown[0].Title);
        Assert.Empty(_tasks.Commands);
        Assert.Empty(_icon.Balloons);
    }

    [Fact]
    public void Menu_StartWithWindows_WhenTheCopyFails_ReportsTheErrorAndStaysOff()
    {
        _exeCopy.CopyError = new InvalidOperationException("Disk full.");
        RunFromDownloads();

        _window.OpenMenu();
        _window.OpenMenu();

        Assert.False(_window.MenuShown!.Value.StartWithWindows);
        Assert.Equal(new Notification("Could not change Start with Windows", "Disk full.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR), _reporting.Notifier.Shown[0]);
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Menu_StartWithWindows_WhenTaskSchedulerFails_ReportsTheError()
    {
        _window.MenuChoice = MenuCommand.StartWithWindows;
        Assert.Equal(0, _app.Run());
        _tasks.Fails = new InvalidOperationException("Task Scheduler is off.");

        _window.OpenMenu();

        Assert.Equal(new Notification("Could not change Start with Windows", "Task Scheduler is off.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR), Assert.Single(_reporting.Notifier.Shown));
    }
}
