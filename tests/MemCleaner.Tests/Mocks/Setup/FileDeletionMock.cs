using MemCleaner.Setup;

namespace MemCleaner.Tests.Mocks.Setup;

internal sealed class FileDeletionMock : IFileDeletion
{
    public List<string> MoveFailsTo { get; } = [];

    public bool MoveFailsToTemp { get; set; }

    public List<string> AtRestartFails { get; } = [];

    public bool AtRestartFailsInTemp { get; set; }

    public bool FolderHasFiles { get; set; }

    public List<(string From, string To)> Moved { get; } = [];

    public List<string> ScheduledAtRestart { get; } = [];

    public List<string> RemovedFolders { get; } = [];

    public bool Move(string from, string to)
    {
        if (MoveFailsTo.Contains(to) || (MoveFailsToTemp && IsInTemp(to)))
            return false;

        Moved.Add((from, to));
        return true;
    }

    public bool AtRestart(string path)
    {
        if (AtRestartFails.Contains(path) || (AtRestartFailsInTemp && IsInTemp(path)))
            return false;

        ScheduledAtRestart.Add(path);
        return true;
    }

    public bool RemoveEmptyFolder(string folder)
    {
        if (FolderHasFiles)
            return false;

        RemovedFolders.Add(folder);
        return true;
    }

    private static bool IsInTemp(string path)
    {
        return path.StartsWith(@"C:\Temp\", StringComparison.OrdinalIgnoreCase);
    }
}
