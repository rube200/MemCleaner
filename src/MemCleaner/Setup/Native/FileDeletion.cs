using Windows.Win32.Storage.FileSystem;

namespace MemCleaner.Setup.Native;

internal sealed class FileDeletion : IFileDeletion
{
    public bool Move(string from, string to)
    {
        return PInvoke.MoveFileEx(from, to, MOVE_FILE_FLAGS.MOVEFILE_REPLACE_EXISTING);
    }

    public bool AtRestart(string path)
    {
        return PInvoke.MoveFileEx(path, null, MOVE_FILE_FLAGS.MOVEFILE_DELAY_UNTIL_REBOOT);
    }

    public bool RemoveEmptyFolder(string folder)
    {
        Environment.CurrentDirectory = Environment.SystemDirectory;
        return PInvoke.RemoveDirectory(folder);
    }
}
