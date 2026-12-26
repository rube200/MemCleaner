using System.Linq;
using System.Xml.Linq;
using MemCleaner.Setup;

namespace MemCleaner.Tests.Setup;

public sealed class StartupTaskTests
{
    private const string ProgramFiles = @"C:\Program Files";

    private const string DownloadedExe = @"C:\Users\alex\Downloads\MemCleaner.exe";

    private const string ChangeableExe =
        $"{EnvironmentMock.InstalledExe} can be changed without administrator rights. " +
        "Exit MemCleaner, delete that and copy it there again.";

    private static readonly XNamespace Task = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private readonly EnvironmentMock _environment = new();
    private readonly ExeCopyMock _exeCopy = new();
    private readonly FileAccessMock _fileAccess = new();

    private readonly ScheduledTasksMock _tasks = new();

    private StartupTask StartupTask => new(_tasks, _fileAccess, _exeCopy, _environment);

    [Theory]
    [InlineData(@"C:\Program Files\MemCleaner\MemCleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Program Files\MemCleaner.exe", ProgramFiles + @"\")]
    [InlineData(@"c:\program files\memcleaner\memcleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Program Files\MemCleaner\..\Tools\MemCleaner.exe", ProgramFiles)]
    [InlineData("C:/Program Files/MemCleaner/MemCleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Program Files\MemCleaner\MemCleaner.exe", "C:/Program Files")]
    [InlineData(@"C:\MemCleaner.exe", @"C:\")]
    [InlineData(@"\\server\share\Program Files\MemCleaner.exe", @"\\server\share\Program Files")]
    public void IsInside_AcceptsPathsUnderTheFolder(string path, string folder)
    {
        Assert.True(StartupTask.IsInside(path, folder));
    }

    [Theory]
    [InlineData(@"C:\Program Files Evil\MemCleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Program Files\..\Temp\MemCleaner.exe", ProgramFiles)]
    [InlineData(@"D:\Program Files\MemCleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Users\me\Downloads\MemCleaner.exe", ProgramFiles)]
    [InlineData(@"C:\Program Files", ProgramFiles)]
    [InlineData(@"C:\Program Files\MemCleaner.exe", "")]
    [InlineData(@"\\server\share\MemCleaner.exe", ProgramFiles)]
    public void IsInside_RejectsPathsOutsideTheFolder(string path, string folder)
    {
        Assert.False(StartupTask.IsInside(path, folder));
    }

    [Fact]
    public void Definition_StartsTheCommandForThisUser()
    {
        var task = XDocument.Parse(StartupTask.Definition(EnvironmentMock.InstalledExe));

        Assert.Equal(EnvironmentMock.InstalledExe, task.Descendants(Task + "Command").Single().Value);
        Assert.Equal(2, task.Descendants(Task + "UserId").Count());
        Assert.All(task.Descendants(Task + "UserId"), id => Assert.Equal(EnvironmentMock.UserId, id.Value));
    }

    [Fact]
    public void Definition_RunsElevatedAtLogon()
    {
        var task = XDocument.Parse(StartupTask.Definition(EnvironmentMock.InstalledExe));

        var trigger = Assert.Single(task.Descendants(Task + "LogonTrigger"));
        Assert.Equal(EnvironmentMock.UserId, trigger.Element(Task + "UserId")?.Value);
        Assert.Equal("HighestAvailable", task.Descendants(Task + "RunLevel").Single().Value);
    }

    [Theory]
    [InlineData(@"C:\Program Files\R&D\MemCleaner.exe")]
    [InlineData(@"C:\Program Files\<Tools>\MemCleaner.exe")]
    [InlineData("""C:\Program Files\O'Neil "tools"\MemCleaner.exe""")]
    public void Definition_EscapesTheCommand(string command)
    {
        var task = XDocument.Parse(StartupTask.Definition(command));

        Assert.Equal(command, task.Descendants(Task + "Command").Single().Value);
    }

    [Fact]
    public void Definition_EscapesTheUser()
    {
        _environment.UserName = "a&b<c>";

        var task = XDocument.Parse(StartupTask.Definition(EnvironmentMock.InstalledExe));

        Assert.All(task.Descendants(Task + "UserId"),
            id => Assert.Equal($@"{EnvironmentMock.Domain}\a&b<c>", id.Value));
    }

    [Fact]
    public void SyncAtStartup_WithoutATask_IsOff()
    {
        Assert.Equal((false, null), StartupTask.SyncAtStartup());
    }

    [Theory]
    [InlineData(EnvironmentMock.InstalledExe)]
    [InlineData(@"c:\program files\memcleaner\MEMCLEANER.EXE")]
    public void SyncAtStartup_WhenTheTaskStartsThisExe_IsOnAndLeavesIt(string registered)
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = registered;

        Assert.Equal((true, null), StartupTask.SyncAtStartup());
        Assert.Equal(0, _tasks.Registrations);
    }

    [Fact]
    public void SyncAtStartup_WhenTheTaskStartsNoProgram_PointsItAtThisExe()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = null;

        Assert.Equal((true, null), StartupTask.SyncAtStartup());
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void SyncAtStartup_WhenTheTaskStartsNoProgramAndThisExeIsOutsideProgramFiles_Warns()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = null;
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal((true, "Start with Windows doesn't start MemCleaner. " +
                            "MemCleaner runs as administrator at logon, so copy it to Program Files first."),
            StartupTask.SyncAtStartup());
        Assert.Null(_tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void SyncAtStartup_WhenTheExeMovedInsideProgramFiles_PointsTheTaskAtIt()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = @"C:\Program Files\Old\MemCleaner.exe";

        Assert.Equal((true, null), StartupTask.SyncAtStartup());
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void SyncAtStartup_WhenTheExeMovedOutsideProgramFiles_KeepsTheTaskAndWarns()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal((true,
                @"Start with Windows still starts MemCleaner from C:\Program Files\MemCleaner\MemCleaner.exe. " +
                "MemCleaner runs as administrator at logon, so copy it to Program Files first."),
            StartupTask.SyncAtStartup());
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Theory]
    [InlineData(EnvironmentMock.InstalledExe, ProgramFiles)]
    [InlineData(@"C:\Program Files (x86)\MemCleaner\MemCleaner.exe", @"C:\Program Files (x86)")]
    public void Enable_FromProgramFiles_ChecksTheExeAndRegistersTheTask(string exe, string programFiles)
    {
        _environment.ProcessPath = exe;

        Assert.Null(StartupTask.Enable());
        Assert.Equal((exe, programFiles), _fileAccess.Checked);
        Assert.Equal(exe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void Enable_WhenTheExeCanBeChanged_RefusesAndSaysWhatToDo()
    {
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        Assert.Equal(ChangeableExe, StartupTask.Enable());
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Enable_WhenAnotherUserIsLoggedIn_RefusesAndNamesBoth()
    {
        _environment.LoggedInUser = @"OFFICE\sam";

        Assert.Equal(@"MemCleaner runs as OFFICE\alex, but OFFICE\sam is logged in.", StartupTask.Enable());
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Enable_WhenTheLoggedInUserDiffersOnlyInCase_RegistersTheTask()
    {
        _environment.LoggedInUser = @"office\ALEX";

        Assert.Null(StartupTask.Enable());
        Assert.Equal(1, _tasks.Registrations);
    }

    [Fact]
    public void SyncAtStartup_WhenTheExeCanBeChanged_StaysOnAndWarns()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        Assert.Equal((true, ChangeableExe), StartupTask.SyncAtStartup());
        Assert.Equal(0, _tasks.Registrations);
    }

    [Fact]
    public void SyncAtStartup_WhenTheExeMovedAndCanBeChanged_KeepsTheTaskAndWarns()
    {
        const string oldExe = @"C:\Program Files\Old\MemCleaner.exe";
        _tasks.Commands[EnvironmentMock.StartupTaskName] = oldExe;
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        Assert.Equal((true, $"Start with Windows still starts MemCleaner from {oldExe}. {ChangeableExe}"),
            StartupTask.SyncAtStartup());
        Assert.Equal(oldExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void SyncAtStartup_WhenAnotherUserIsLoggedIn_IsOffAndLeavesTheTask()
    {
        const string oldExe = @"C:\Program Files\Old\MemCleaner.exe";
        _tasks.Commands[EnvironmentMock.StartupTaskName] = oldExe;
        _environment.LoggedInUser = @"OFFICE\sam";

        Assert.Equal((false, null), StartupTask.SyncAtStartup());
        Assert.Equal(oldExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void Enable_FromElsewhere_RefusesAndSaysWhy()
    {
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal("MemCleaner runs as administrator at logon, so copy it to Program Files first.",
            StartupTask.Enable());
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void Enable_WhenProgramFilesIsUnknown_Refuses()
    {
        _environment.Folders.Clear();

        Assert.NotNull(StartupTask.Enable());
    }

    [Fact]
    public void Enable_WithoutAnExePath_Throws()
    {
        _environment.ProcessPath = null;

        Assert.Equal("Could not find the path of this executable.",
            Assert.Throws<InvalidOperationException>(StartupTask.Enable).Message);
    }

    [Fact]
    public void SyncAtStartup_WhenAnInstalledCopyStartsInstead_SaysToOpenThatOne()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;

        Assert.Equal((true, $"Start with Windows starts MemCleaner from {EnvironmentMock.InstalledExe}. " +
                            "Open that copy instead of this one."), StartupTask.SyncAtStartup());
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void OutdatedCopy_IsTheOlderInstalledOne()
    {
        InstallOlderCopy();

        Assert.Equal(EnvironmentMock.InstalledExe, StartupTask.OutdatedCopy());
    }

    [Theory]
    [InlineData("1.2")]
    [InlineData("1.3")]
    public void OutdatedCopy_WhenTheInstalledOneIsNotOlder_IsNull(string installed)
    {
        InstallOlderCopy();
        _exeCopy.Versions[EnvironmentMock.InstalledExe] = Version.Parse(installed);

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WhenTheExeNeedsOtherFiles_IsNull()
    {
        InstallOlderCopy();
        _exeCopy.Alone = false;

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WhenThisOneIsInProgramFiles_IsNull()
    {
        const string exe = @"C:\Program Files\New\MemCleaner.exe";
        InstallOlderCopy();
        _environment.ProcessPath = exe;
        _exeCopy.Versions[exe] = new Version(1, 2);

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WhenAnotherUserIsLoggedIn_IsNull()
    {
        InstallOlderCopy();
        _environment.LoggedInUser = @"OFFICE\sam";

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WhenTheRegisteredOneIsGone_IsNull()
    {
        InstallOlderCopy();
        _exeCopy.Installed = false;

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WhenTheTaskHasNoCommand_IsNull()
    {
        InstallOlderCopy();
        _tasks.Commands[EnvironmentMock.StartupTaskName] = null;

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void OutdatedCopy_WithoutATask_IsNull()
    {
        InstallOlderCopy();
        _tasks.Commands.Clear();

        Assert.Null(StartupTask.OutdatedCopy());
    }

    [Fact]
    public void SyncAtStartup_WhenTheOtherCopyIsNotInProgramFiles_SaysToCopyIt()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = @"D:\Tools\MemCleaner.exe";
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;

        var (enabled, warning) = StartupTask.SyncAtStartup();

        Assert.True(enabled);
        Assert.EndsWith("so copy it to Program Files first.", warning);
    }

    [Fact]
    public void SyncAtStartup_FromAnotherFolderInProgramFiles_PointsTheTaskAtIt()
    {
        const string newExe = @"C:\Program Files\New\MemCleaner.exe";
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = newExe;
        _exeCopy.Installed = true;

        Assert.Equal((true, null), StartupTask.SyncAtStartup());
        Assert.Equal(newExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void InstallPath_OutsideProgramFiles_IsInProgramFiles()
    {
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Alone = true;

        Assert.Equal(EnvironmentMock.InstalledExe, StartupTask.InstallPath());
    }

    [Theory]
    [InlineData(EnvironmentMock.InstalledExe)]
    [InlineData(@"C:\Program Files (x86)\MemCleaner\MemCleaner.exe")]
    public void InstallPath_InsideProgramFiles_IsNull(string exe)
    {
        _environment.ProcessPath = exe;
        _exeCopy.Alone = true;

        Assert.Null(StartupTask.InstallPath());
    }

    [Fact]
    public void InstallPath_WhenTheExeNeedsOtherFiles_IsNull()
    {
        _environment.ProcessPath = DownloadedExe;

        Assert.Null(StartupTask.InstallPath());
    }

    [Fact]
    public void InstallPath_WhenAnotherUserIsLoggedIn_IsNull()
    {
        _environment.ProcessPath = DownloadedExe;
        _environment.LoggedInUser = @"OFFICE\sam";
        _exeCopy.Alone = true;

        Assert.Null(StartupTask.InstallPath());
    }

    [Fact]
    public void InstallPath_WhenProgramFilesIsUnknown_IsNull()
    {
        _environment.ProcessPath = DownloadedExe;
        _environment.Folders.Clear();
        _exeCopy.Alone = true;

        Assert.Null(StartupTask.InstallPath());
    }

    [Theory]
    [InlineData(null, EnvironmentMock.InstalledExe)]
    [InlineData(@"C:\Program Files\Tools\MemCleaner.exe", @"C:\Program Files\Tools\MemCleaner.exe")]
    [InlineData(DownloadedExe, EnvironmentMock.InstalledExe)]
    public void OtherCopy_IsTheRegisteredOrInstalledOne(string? registered, string expected)
    {
        if (registered is not null)
            _tasks.Commands[EnvironmentMock.StartupTaskName] = registered;
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;

        Assert.Equal(expected, StartupTask.OtherCopy());
    }

    [Fact]
    public void OtherCopy_WhenTheRegisteredOneIsGone_IsTheInstalledOne()
    {
        const string gone = @"C:\Program Files\Tools\MemCleaner.exe";
        _tasks.Commands[EnvironmentMock.StartupTaskName] = gone;
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;
        _exeCopy.Missing.Add(gone);

        Assert.Equal(EnvironmentMock.InstalledExe, StartupTask.OtherCopy());
    }

    [Fact]
    public void OtherCopy_WhenThisIsTheInstalledOne_IsNull()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe.ToUpperInvariant();
        _exeCopy.Installed = true;

        Assert.Null(StartupTask.OtherCopy());
    }

    [Fact]
    public void OtherCopy_WhenNoneExists_IsNull()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = DownloadedExe;

        Assert.Null(StartupTask.OtherCopy());
    }

    [Fact]
    public void OtherCopy_WhenProgramFilesIsUnknown_IsNull()
    {
        _environment.ProcessPath = DownloadedExe;
        _environment.Folders.Clear();
        _exeCopy.Installed = true;

        Assert.Null(StartupTask.OtherCopy());
    }

    [Fact]
    public void InstallAndEnable_CopiesTheExeAndRegistersTheCopy()
    {
        _environment.ProcessPath = DownloadedExe;

        Assert.Null(StartupTask.InstallAndEnable(EnvironmentMock.InstalledExe));
        Assert.Equal(EnvironmentMock.InstalledExe, _exeCopy.Copied);
        Assert.Equal((EnvironmentMock.InstalledExe, ProgramFiles), _fileAccess.Checked);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Theory]
    [InlineData("1.0", EnvironmentMock.InstalledExe)]
    [InlineData("1.1", EnvironmentMock.InstalledExe)]
    [InlineData("1.2", null)]
    public void InstallAndEnable_KeepsOnlyANewerCopy(string installed, string? copied)
    {
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;
        _exeCopy.Versions[DownloadedExe] = new Version(1, 1);
        _exeCopy.Versions[EnvironmentMock.InstalledExe] = Version.Parse(installed);

        Assert.Null(StartupTask.InstallAndEnable(EnvironmentMock.InstalledExe));
        Assert.Equal(copied, _exeCopy.Copied);
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void InstallAndEnable_WhenTheCopyCanBeChanged_Refuses()
    {
        _environment.ProcessPath = DownloadedExe;
        _fileAccess.Changeable = EnvironmentMock.InstalledExe;

        Assert.Equal(ChangeableExe, StartupTask.InstallAndEnable(EnvironmentMock.InstalledExe));
        Assert.Empty(_tasks.Commands);
    }

    [Fact]
    public void LockExe_LocksThisExe()
    {
        _environment.ProcessPath = DownloadedExe;

        StartupTask.LockExe();

        Assert.Equal(DownloadedExe, _exeCopy.Locked);
    }

    private void InstallOlderCopy()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;
        _environment.ProcessPath = DownloadedExe;
        _exeCopy.Installed = true;
        _exeCopy.Alone = true;
        _exeCopy.Versions[DownloadedExe] = new Version(1, 2);
        _exeCopy.Versions[EnvironmentMock.InstalledExe] = new Version(1, 1);
    }

    [Fact]
    public void Disable_RemovesTheTask()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;

        Assert.True(StartupTask.Disable());
        Assert.False(StartupTask.Disable());
    }
}
