using System.Linq;
using System.Xml.Linq;
using MemCleaner.Setup;

namespace MemCleaner.Tests.Setup;

public sealed class StartupTaskTests
{
    private const string ProgramFiles = @"C:\Program Files";

    private static readonly XNamespace Task = "http://schemas.microsoft.com/windows/2004/02/mit/task";
    private readonly EnvironmentMock _environment = new();

    private readonly ScheduledTasksMock _tasks = new();

    private StartupTask StartupTask => new(_tasks, _environment);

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
                            "It runs as administrator at logon, so move MemCleaner to Program Files first."),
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
                "It runs as administrator at logon, so move MemCleaner to Program Files first."),
            StartupTask.SyncAtStartup());
        Assert.Equal(EnvironmentMock.InstalledExe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Theory]
    [InlineData(EnvironmentMock.InstalledExe)]
    [InlineData(@"C:\Program Files (x86)\MemCleaner\MemCleaner.exe")]
    public void Enable_FromProgramFiles_RegistersTheTask(string exe)
    {
        _environment.ProcessPath = exe;

        Assert.Null(StartupTask.Enable());
        Assert.Equal(exe, _tasks.Commands[EnvironmentMock.StartupTaskName]);
    }

    [Fact]
    public void Enable_FromElsewhere_RefusesAndSaysWhy()
    {
        _environment.ProcessPath = @"C:\Users\alex\Downloads\MemCleaner.exe";

        Assert.Equal("It runs as administrator at logon, so move MemCleaner to Program Files first.",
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
    public void Disable_RemovesTheTask()
    {
        _tasks.Commands[EnvironmentMock.StartupTaskName] = EnvironmentMock.InstalledExe;

        Assert.True(StartupTask.Disable());
        Assert.False(StartupTask.Disable());
    }
}
