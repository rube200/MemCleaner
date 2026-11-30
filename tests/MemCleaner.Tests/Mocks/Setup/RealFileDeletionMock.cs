using MemCleaner.Setup;
using MemCleaner.Setup.Native;

namespace MemCleaner.Tests.Mocks.Setup;

internal sealed class RealFileDeletionMock : IFileDeletion
{
    private readonly FileDeletion _files = new();

    public List<string> ScheduledAtRestart { get; } = [];

    public bool Move(string from, string to)
    {
        return _files.Move(from, to);
    }

    public bool AtRestart(string path)
    {
        ScheduledAtRestart.Add(path);
        return true;
    }

    public bool RemoveEmptyFolder(string folder)
    {
        return _files.RemoveEmptyFolder(folder);
    }
}
