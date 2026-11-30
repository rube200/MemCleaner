using System.IO;
using System.Text.RegularExpressions;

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
        Assert.Equal("error.log", new LogFile(Folder).Name);
    }

    [Fact]
    public void Append_CreatesTheFolderAndWritesOneTimestampedLine()
    {
        Assert.Null(new LogFile(Folder).Append("Could not start: broken", Severity.Error));

        Assert.Matches(ErrorLine(), Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_MarksWarningsAsWarn()
    {
        Assert.Null(new LogFile(Folder).Append("Heads up", Severity.Warning));

        Assert.Contains(" WARN  Heads up", File.ReadAllText(LogPath));
    }

    [Fact]
    public void Append_KeepsMultiLineTextOnOneLine()
    {
        Assert.Null(new LogFile(Folder).Append("first\nsecond\r\nthird", Severity.Error));

        Assert.EndsWith("first | second | third", Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_AddsToTheEnd()
    {
        var log = new LogFile(Folder);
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

        Assert.Null(new LogFile(Folder).Append("fresh", Severity.Error));

        Assert.Equal(MaxBytes + 1, new FileInfo(OldLogPath).Length);
        Assert.EndsWith("fresh", Assert.Single(File.ReadAllLines(LogPath)));
    }

    [Fact]
    public void Append_AtExactlyTheLimit_KeepsWriting()
    {
        Assert.True(Directory.CreateDirectory(Folder).Exists);
        File.WriteAllText(LogPath, new string('x', MaxBytes));

        Assert.Null(new LogFile(Folder).Append("more", Severity.Error));

        Assert.False(File.Exists(OldLogPath));
    }

    [Fact]
    public void Append_WhenTheFolderCannotBeCreated_ReturnsTheReason()
    {
        File.WriteAllText(Folder, "a file where the folder should be");

        Assert.False(string.IsNullOrEmpty(new LogFile(Folder).Append("lost", Severity.Error)));
    }

    [Fact]
    public void Append_WhenTheLogIsAFolder_ReturnsTheReason()
    {
        Assert.True(Directory.CreateDirectory(LogPath).Exists);

        Assert.False(string.IsNullOrEmpty(new LogFile(Folder).Append("lost", Severity.Error)));
    }

    [Fact]
    public void DefaultFolder_IsInLocalAppData()
    {
        var environment = new EnvironmentMock
        {
            Folders =
            {
                [Environment.SpecialFolder.LocalApplicationData] = @"C:\Users\alex\AppData\Local"
            }
        };

        Assert.Equal(@"C:\Users\alex\AppData\Local\MemCleaner", LogFile.DefaultFolder(environment));
    }

    [Fact]
    public void DefaultFolder_WithoutLocalAppData_UsesTemp()
    {
        Assert.Equal(@"C:\Temp\MemCleaner", LogFile.DefaultFolder(new EnvironmentMock()));
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} ERROR Could not start: broken$")]
    private static partial Regex ErrorLine();
}
