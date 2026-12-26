namespace MemCleaner.Setup;

internal interface IFileAccess
{
    string? FindChangeable(string file, string topFolder);
}
