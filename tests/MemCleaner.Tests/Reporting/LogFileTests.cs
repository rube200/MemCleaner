using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Reporting;

public sealed partial class LogFileTests : IDisposable
{
    private const int MaxBytes = 1 << 20;

    private readonly string _root = Directory.CreateTempSubdirectory("MemCleaner test ").FullName;

    private string Folder => Path.Combine(_root, "logs");

    private string LogPath => Path.Combine(Folder, "error.log");

    private string OldLogPath => Path.Combine(Folder, "error.old.log");

    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void Name_IsTheLogFileName()
    {
        Assert.Equal("error.log", new LogFile(Folder, false).Name);
    }

    [Fact]
    public void Append_CreatesTheFolderAndWritesOneTimestampedLine()
    {
        Assert.Null(new LogFile(Folder, false).Append("Could not start: broken", Severity.Error));

        Assert.Matches(ErrorLine(), Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_MarksWarningsAsWarn()
    {
        Assert.Null(new LogFile(Folder, false).Append("Heads up", Severity.Warning));

        Assert.Contains(" WARN  Heads up", File.ReadAllText(LogPath));
    }

    [Fact]
    public void Append_KeepsMultiLineTextOnOneLine()
    {
        Assert.Null(new LogFile(Folder, false).Append("first\nsecond\r\nthird", Severity.Error));

        Assert.EndsWith("first | second | third", Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_AddsToTheEnd()
    {
        var log = new LogFile(Folder, false);
        Assert.Null(log.Append("one", Severity.Error));
        Assert.Null(log.Append("two", Severity.Error));

        Assert.Equal(2, File.ReadAllLines(LogPath).Length);
    }

    [Fact]
    public void Append_WhenTheLogIsFull_StartsANewOneAndReplacesTheOld()
    {
        Assert.True(Directory.CreateDirectory(Folder).Exists);
        File.WriteAllText(OldLogPath, "older");
        File.WriteAllText(LogPath, new string('x', MaxBytes + 1));

        Assert.Null(new LogFile(Folder, false).Append("fresh", Severity.Error));

        Assert.Equal(MaxBytes + 1, new FileInfo(OldLogPath).Length);
        Assert.EndsWith("fresh", Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_AtExactlyTheLimit_KeepsWriting()
    {
        Assert.True(Directory.CreateDirectory(Folder).Exists);
        File.WriteAllText(LogPath, new string('x', MaxBytes));

        Assert.Null(new LogFile(Folder, false).Append("more", Severity.Error));

        Assert.False(File.Exists(OldLogPath));
    }

    [Fact]
    public void Append_WhenTheFolderCannotBeCreated_ReturnsTheReason()
    {
        File.WriteAllText(Folder, "a file where the folder should be");

        Assert.False(string.IsNullOrEmpty(new LogFile(Folder, false).Append("lost", Severity.Error)));
    }

    [Fact]
    public void Append_WhenTheLogIsAFolder_ReturnsTheReason()
    {
        Assert.True(Directory.CreateDirectory(LogPath).Exists);

        Assert.False(string.IsNullOrEmpty(new LogFile(Folder, false).Append("lost", Severity.Error)));
    }

    [Fact]
    public void Append_WhenOthersCanChangeTheAdminFolder_WritesNothing()
    {
        Assert.True(Directory.CreateDirectory(Folder).Exists);

        Assert.Equal($"{Folder} can be changed without administrator rights.",
            new LogFile(Folder, true).Append("lost", Severity.Error));

        Assert.Empty(Directory.GetFileSystemEntries(Folder));
    }

    [Fact]
    public void Append_AsAdministrator_CreatesAFolderOnlyAdministratorsCanChange()
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, "Creating this folder needs administrator rights.");
        var log = new LogFile(Folder, true);

        Assert.Null(log.Append("one", Severity.Error));
        Assert.Null(log.Append("two", Severity.Error));

        Assert.Equal(2, File.ReadAllLines(LogPath).Length);
        Assert.True(AdminFileAccess.OnlyAdminsCanChange(new DirectoryInfo(Folder).GetAccessControl()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Append_WhenTheFolderIsALink_WritesNothing(bool adminOnly)
    {
        var target = Directory.CreateDirectory(Path.Combine(_root, "target")).FullName;
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", Folder, target])
        {
            RedirectStandardOutput = true
        });
        Assert.NotNull(process);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);

        Assert.Equal($"{Folder} is a link.", new LogFile(Folder, adminOnly).Append("lost", Severity.Error));

        Assert.Empty(Directory.GetFileSystemEntries(target));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Append_WhenTheLogIsALink_WritesNothing(bool targetExists)
    {
        Assert.SkipUnless(Environment.IsPrivilegedProcess, "Creating a link to a file needs administrator rights.");
        Assert.True(Directory.CreateDirectory(Folder).Exists);
        var target = Path.Combine(_root, "target.txt");
        if (targetExists)
            File.WriteAllText(target, "keep");
        File.CreateSymbolicLink(LogPath, target);

        Assert.Equal($"{LogPath} is a link.", new LogFile(Folder, false).Append("lost", Severity.Error));

        Assert.Equal(targetExists ? "keep" : null, File.Exists(target) ? File.ReadAllText(target) : null);
    }

    [Theory]
    [InlineData(false, @"C:\Users\alex\AppData\Local\MemCleaner")]
    [InlineData(true, @"C:\ProgramData\MemCleaner")]
    public void DefaultFolder_DependsOnAdministratorRights(bool admin, string expected)
    {
        var environment = new EnvironmentMock
        {
            IsAdministrator = admin,
            Folders =
            {
                [Environment.SpecialFolder.LocalApplicationData] = @"C:\Users\alex\AppData\Local",
                [Environment.SpecialFolder.CommonApplicationData] = @"C:\ProgramData"
            }
        };

        Assert.Equal(expected, LogFile.DefaultFolder(environment));
    }

    [Fact]
    public void DefaultFolder_WhenWindowsHasNone_UsesTemp()
    {
        Assert.Equal(@"C:\Temp\MemCleaner", LogFile.DefaultFolder(new EnvironmentMock()));
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} ERROR Could not start: broken$")]
    private static partial Regex ErrorLine();
}
