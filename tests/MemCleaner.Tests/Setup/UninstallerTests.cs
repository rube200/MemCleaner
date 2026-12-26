using System.ComponentModel;
using System.IO;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using MemCleaner.Setup;

namespace MemCleaner.Tests.Setup;

public sealed class UninstallerTests : IDisposable
{
    private const string Exe = EnvironmentMock.InstalledExe;
    private const string Folder = @"C:\Program Files\MemCleaner";
    private const string RenamedExe = Exe + ".deleted";
    private const string FolderKept = " Its folder was kept because it still has other files in it.";

    private static readonly string[] ExeAndFolder = [RenamedExe, Folder];

    private readonly ComMock _com = new();
    private readonly EnvironmentMock _environment = new();
    private readonly ExeCopyMock _exeCopy = new();
    private readonly FileDeletionMock _files = new();
    private readonly ReportingMock _reporting = new();
    private readonly RunningInstanceMock _runningInstance = new();
    private readonly ScheduledTasksMock _tasks = new();
    private string? _root;

    private Uninstaller Uninstaller => new(_com, _runningInstance,
        new StartupTask(_tasks, new FileAccessMock(), _exeCopy, _environment), _files, _environment,
        _reporting.Reporter);

    private string Root => _root ??= Directory.CreateTempSubdirectory("MemCleaner test ").FullName;

    public void Dispose()
    {
        if (_root is not null)
            Directory.Delete(_root, true);
    }

    [Fact]
    public void Run_StopsTheTrayRemovesTheTaskAndDeletesTheExe()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = Exe;

        Assert.Equal(0, Uninstaller.Run());

        Assert.Equal(5000u, _runningInstance.StopTimeoutMs);
        Assert.Empty(_tasks.Commands);
        Assert.Equal(new Notification("Uninstalled", "Removed the startup task. Deleted MemCleaner.exe.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO), Assert.Single(_reporting.Notifier.Shown));
    }

    [Fact]
    public void Run_WithoutATask_OnlyMentionsTheExe()
    {
        Assert.Equal(0, Uninstaller.Run());

        Assert.Equal("Deleted MemCleaner.exe.", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Theory]
    [InlineData(true, "Removed the startup task. Deleted MemCleaner.exe.")]
    [InlineData(false, "Deleted MemCleaner.exe.")]
    public void Run_WhenAnotherCopyRemains_SaysWhereItIs(bool hasTask, string done)
    {
        const string exe = @"C:\Users\alex\Downloads\MemCleaner.exe";
        if (hasTask)
            _tasks.Commands[EnvironmentMock.StartupTaskName] = Exe;
        _environment.ProcessPath = exe;
        _exeCopy.Installed = true;

        Assert.Equal(0, Uninstaller.Run());

        Assert.Equal(new Notification("Not fully uninstalled",
            $"Another copy is still at {Exe}. Run that one with --uninstall too. {done}",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO), Assert.Single(_reporting.Notifier.Shown));
        Assert.Equal(exe, Assert.Single(_files.Moved).From);
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Run_WithoutAnExePath_AsksTheUserToDeleteIt()
    {
        _environment.ProcessPath = null;

        Assert.Equal(0, Uninstaller.Run());

        Assert.Equal("You can delete MemCleaner.exe now.", Assert.Single(_reporting.Notifier.Shown).Text);
        Assert.Empty(_files.Moved);
    }

    [Fact]
    public void Run_WhenComFails_StopsBeforeTouchingAnything()
    {
        _com.Result = new HRESULT(unchecked((int)0x80004005));

        Assert.Equal(1, Uninstaller.Run());

        AssertFailed("Could not start COM (error 0x80004005).");
        Assert.Null(_runningInstance.StopTimeoutMs);
    }

    [Fact]
    public void Run_WhenTheTrayCannotBeReached_Fails()
    {
        _runningInstance.StopFails = new Win32Exception(5, "Access is denied.");

        Assert.Equal(1, Uninstaller.Run());

        AssertFailed("Could not close the running MemCleaner: Access is denied.");
    }

    [Fact]
    public void Run_WhenTheTrayDoesNotExit_Fails()
    {
        _runningInstance.Stopped = false;

        Assert.Equal(1, Uninstaller.Run());

        AssertFailed("MemCleaner is still running. Exit it and try again.");
        Assert.Empty(_files.Moved);
    }

    [Fact]
    public void Run_WhenTheTaskCannotBeRemoved_Fails()
    {
        _tasks.Fails = new InvalidOperationException("Task Scheduler is off.");

        Assert.Equal(1, Uninstaller.Run());

        AssertFailed("Could not remove the Start with Windows task: Task Scheduler is off.");
        Assert.Empty(_files.Moved);
    }

    [Fact]
    public void RemoveExe_MovesTheExeToTemp_AndRemovesItsFolder()
    {
        Assert.Equal("Deleted MemCleaner.exe.", Uninstaller.RemoveExe(Exe));

        var (from, to) = Assert.Single(_files.Moved);
        Assert.Equal(Exe, from);
        Assert.Matches(@"^C:\\Temp\\MemCleaner-[0-9a-f]{32}\.deleted$", to);
        Assert.Equal(to, Assert.Single(_files.ScheduledAtRestart));
        Assert.Equal(Folder, Assert.Single(_files.RemovedFolders));
    }

    [Fact]
    public void RemoveExe_WhenTheFolderHasOtherFiles_KeepsIt()
    {
        _files.FolderHasFiles = true;

        Assert.Equal("Deleted MemCleaner.exe." + FolderKept, Uninstaller.RemoveExe(Exe));
    }

    [Theory]
    [InlineData(@"C:\Users\alex\Downloads\MemCleaner.exe")]
    [InlineData(@"C:\MemCleaner.exe")]
    public void RemoveExe_LeavesFoldersThatAreNotItsOwn(string exe)
    {
        Assert.Equal("Deleted MemCleaner.exe.", Uninstaller.RemoveExe(exe));
        Assert.Empty(_files.RemovedFolders);
    }

    [Fact]
    public void RemoveExe_WhenTheParkedCopyCannotBeScheduled_SaysWhereItIs()
    {
        _files.AtRestartFailsInTemp = true;

        var message = Uninstaller.RemoveExe(Exe);

        var parked = Assert.Single(_files.Moved).To;
        Assert.Equal($"Deleted MemCleaner.exe. A copy was left at {parked}; you can delete it.", message);
    }

    [Fact]
    public void RemoveExe_WhenTempIsUnavailable_DeletesAtRestart()
    {
        _files.MoveFailsToTemp = true;

        Assert.Equal("MemCleaner.exe will be deleted when you restart Windows.", Uninstaller.RemoveExe(Exe));

        Assert.Equal((Exe, RenamedExe), Assert.Single(_files.Moved));
        Assert.Equal(ExeAndFolder, _files.ScheduledAtRestart);
    }

    [Fact]
    public void RemoveExe_AtRestart_WhenTheFolderCannotBeScheduled_SaysToDeleteItLater()
    {
        _files.MoveFailsToTemp = true;
        _files.AtRestartFails.Add(Folder);

        Assert.Equal("MemCleaner.exe will be deleted when you restart Windows; delete its folder afterwards.",
            Uninstaller.RemoveExe(Exe));
    }

    [Fact]
    public void RemoveExe_AtRestart_OutsideItsFolder_OnlySchedulesTheExe()
    {
        _files.MoveFailsToTemp = true;
        const string exe = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal("MemCleaner.exe will be deleted when you restart Windows.", Uninstaller.RemoveExe(exe));
        Assert.Equal(exe + ".deleted", Assert.Single(_files.ScheduledAtRestart));
    }

    [Fact]
    public void RemoveExe_WhenRestartDeleteFails_AsksTheUserToDeleteTheRenamedExe()
    {
        _files.MoveFailsToTemp = true;
        _files.AtRestartFails.Add(RenamedExe);

        Assert.Equal("You can delete MemCleaner.exe.deleted now.", Uninstaller.RemoveExe(Exe));
    }

    [Fact]
    public void RemoveExe_WhenTheExeCannotBeMovedAtAll_AsksTheUserToDeleteIt()
    {
        _files.MoveFailsToTemp = true;
        _files.MoveFailsTo.Add(RenamedExe);

        Assert.Equal("You can delete MemCleaner.exe now.", Uninstaller.RemoveExe(Exe));
        Assert.Empty(_files.ScheduledAtRestart);
    }

    [Fact]
    public void RemoveExe_OnRealFiles_MovesTheRunningExeOutAndRemovesTheEmptyFolder()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Root, "MemCleaner")).FullName;
        var exe = Path.Combine(folder, "MemCleaner.exe");
        File.WriteAllText(exe, "fake exe");
        var temp = Directory.CreateDirectory(Path.Combine(Root, "temp")).FullName;
        var environment = new EnvironmentMock { TempFolder = temp };
        var files = new RealFileDeletionMock();
        var uninstaller = new Uninstaller(_com, _runningInstance,
            new StartupTask(_tasks, new FileAccessMock(), new ExeCopyMock(), environment), files,
            environment, _reporting.Reporter);

        string message;
        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            message = uninstaller.RemoveExe(exe);
        }

        Assert.Equal("Deleted MemCleaner.exe.", message);
        Assert.False(Directory.Exists(folder));
        var parked = Assert.Single(Directory.GetFiles(environment.TempFolder));
        Assert.EndsWith(".deleted", parked);
        Assert.Equal(parked, Assert.Single(files.ScheduledAtRestart));
    }

    [Fact]
    public void RemoveExe_OnRealFiles_WhenTheExeIsLocked_AsksTheUserToDeleteIt()
    {
        var exe = Path.Combine(Root, "MemCleaner.exe");
        File.WriteAllText(exe, "fake exe");
        var environment = new EnvironmentMock { TempFolder = Root };
        var files = new RealFileDeletionMock();
        var uninstaller = new Uninstaller(_com, _runningInstance,
            new StartupTask(_tasks, new FileAccessMock(), new ExeCopyMock(), environment), files,
            environment, _reporting.Reporter);

        string message;
        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            message = uninstaller.RemoveExe(exe);
        }

        Assert.Equal("You can delete MemCleaner.exe now.", message);
        Assert.True(File.Exists(exe));
        Assert.Empty(files.ScheduledAtRestart);
    }

    private void AssertFailed(string text)
    {
        Assert.Equal(new Notification("Not uninstalled", text, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_reporting.Notifier.Shown));
    }
}
