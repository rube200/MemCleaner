namespace MemCleaner.Platform;

internal interface IShellRunAs
{
    int Start(string path, string parameters);
}
