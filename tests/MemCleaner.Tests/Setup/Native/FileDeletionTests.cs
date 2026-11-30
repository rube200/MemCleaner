using System.IO;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Setup.Native;

public sealed class FileDeletionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("MemCleaner test ").FullName;

    private static FileDeletion Files => new();

    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    [Fact]
    public void Move_RenamesTheFile()
    {
        var from = NewFile("from.txt", "content");
        var to = Path.Combine(_root, "to.txt");

        Assert.True(Files.Move(from, to));
        Assert.False(File.Exists(from));
        Assert.Equal("content", File.ReadAllText(to));
    }

    [Fact]
    public void Move_ReplacesAnExistingFile()
    {
        var from = NewFile("from.txt", "new");
        var to = NewFile("to.txt", "old");

        Assert.True(Files.Move(from, to));
        Assert.Equal("new", File.ReadAllText(to));
    }

    [Fact]
    public void Move_MissingFile_Fails()
    {
        Assert.False(Files.Move(Path.Combine(_root, "missing.txt"), Path.Combine(_root, "to.txt")));
    }

    [Fact]
    public void Move_LockedFile_Fails()
    {
        var from = NewFile("from.txt", "content");
        using var locked = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.False(Files.Move(from, Path.Combine(_root, "to.txt")));
        Assert.True(File.Exists(from));
    }

    [Fact]
    public void RemoveEmptyFolder_RemovesIt()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "empty")).FullName;

        Assert.True(Files.RemoveEmptyFolder(folder));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void RemoveEmptyFolder_KeepsAFolderWithFiles()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "full")).FullName;
        File.WriteAllText(Path.Combine(folder, "file.txt"), "keep");

        Assert.False(Files.RemoveEmptyFolder(folder));
        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public void AtRestart_WithoutAdministratorRights_Fails()
    {
        Assert.SkipWhen(Environment.IsPrivilegedProcess,
            "As administrator this would schedule a real delete at the next restart.");

        Assert.False(Files.AtRestart(NewFile("later.txt", "content")));
    }

    private string NewFile(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content);
        return path;
    }
}
