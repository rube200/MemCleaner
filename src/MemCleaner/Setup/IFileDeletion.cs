namespace MemCleaner.Setup;

internal interface IFileDeletion
{
    bool Move(string from, string to);

    bool AtRestart(string path);

    bool RemoveEmptyFolder(string folder);
}
