using System.IO;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Setup.Native;

public sealed class ExeCopyTests : IDisposable
{
    private readonly ExeCopy _copy = new();
    private readonly string _exe;
    private readonly string _folder;
    private readonly string _root = Directory.CreateTempSubdirectory("MemCleaner test ").FullName;
    private readonly string _target;

    public ExeCopyTests()
    {
        _folder = Directory.CreateDirectory(Path.Combine(_root, "downloads")).FullName;
        _exe = Path.Combine(_folder, "MemCleaner.exe");
        _target = Path.Combine(_root, "installed", "MemCleaner", "MemCleaner.exe");
        File.WriteAllText(_exe, "new");
    }

    public void Dispose()
    {
        _copy.Dispose();
        Directory.Delete(_root, true);
    }

    [Fact]
    public void Exists_OnlyForAFile()
    {
        Assert.True(_copy.Exists(_exe));
        Assert.False(_copy.Exists(_target));
        Assert.False(_copy.Exists(_folder));
    }

    [Fact]
    public void VersionOf_ReadsTheVersionOfAnExe()
    {
        var assembly = typeof(ExeCopy).Assembly;

        Assert.Equal(assembly.GetName().Version, _copy.VersionOf(assembly.Location));
    }

    [Fact]
    public void VersionOf_WithoutAVersion_IsTheLowest()
    {
        Assert.Equal(new Version(0, 0, 0, 0), _copy.VersionOf(_exe));
    }

    [Fact]
    public void WorksAlone_NotWithItsDllNextToIt()
    {
        Assert.True(_copy.WorksAlone(_exe));

        File.WriteAllText(Path.Combine(_folder, "MemCleaner.dll"), "");

        Assert.False(_copy.WorksAlone(_exe));
    }

    [Fact]
    public void Lock_StopsTheExeFromBeingSwapped()
    {
        _copy.Lock(_exe);

        Assert.Throws<IOException>(() => File.WriteAllText(_exe, "swapped"));
        Assert.Throws<IOException>(() => File.Move(_exe, _exe + ".old"));
        Assert.Throws<IOException>(() => File.Delete(_exe));
        Assert.Throws<IOException>(() => Directory.Move(_folder, _folder + " old"));
        Assert.Equal("new", File.ReadAllText(_exe));
    }

    [Fact]
    public void Lock_WorksOnARunningExe()
    {
        var exe = Environment.ProcessPath;
        Assert.NotNull(exe);

        Assert.Null(Record.Exception(() => _copy.Lock(exe)));
    }

    [Fact]
    public void Dispose_ReleasesTheExe()
    {
        _copy.Lock(_exe);

        _copy.Dispose();

        File.WriteAllText(_exe, "changed");
        Assert.Equal("changed", File.ReadAllText(_exe));
    }

    [Fact]
    public void Copy_WithoutALock_Throws()
    {
        Assert.Equal("MemCleaner.exe could not be locked when it started.",
            Assert.Throws<InvalidOperationException>(() => _copy.Copy(_target)).Message);
        Assert.False(File.Exists(_target));
    }

    [Fact]
    public void Copy_CreatesTheFolderAndCanBeRepeated()
    {
        _copy.Lock(_exe);

        _copy.Copy(_target);
        _copy.Copy(_target);

        AssertInstalled("new");
    }

    [Fact]
    public void Copy_ReplacesAReadOnlyCopyWithOneThatIsNot()
    {
        Install("older and longer");
        File.SetAttributes(_target, FileAttributes.ReadOnly);
        _copy.Lock(_exe);

        _copy.Copy(_target);

        AssertInstalled("new");
        Assert.False(File.GetAttributes(_target).HasFlag(FileAttributes.ReadOnly));
    }

    [Fact]
    public void Copy_WhenTheInstalledCopyIsInUse_KeepsIt()
    {
        Install("old");
        _copy.Lock(_exe);

        using (new FileStream(_target, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.NotNull(Record.Exception(() => _copy.Copy(_target)));
        }

        AssertInstalled("old");
    }

    private void Install(string content)
    {
        Assert.True(Directory.CreateDirectory(Path.GetDirectoryName(_target)!).Exists);
        File.WriteAllText(_target, content);
    }

    private void AssertInstalled(string content)
    {
        Assert.Equal(content, File.ReadAllText(_target));
        Assert.Equal([_target], Directory.GetFiles(Path.GetDirectoryName(_target)!));
    }
}
