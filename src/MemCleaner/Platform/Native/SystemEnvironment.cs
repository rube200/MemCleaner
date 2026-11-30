using System.IO;

namespace MemCleaner.Platform.Native;

internal sealed class SystemEnvironment : IEnvironment
{
    public string? ProcessPath => Environment.ProcessPath;

    public bool IsAdministrator => Environment.IsPrivilegedProcess;

    public string UserDomainName => Environment.UserDomainName;

    public string UserName => Environment.UserName;

    public string TempFolder => Path.GetTempPath();

    public string GetFolderPath(Environment.SpecialFolder folder)
    {
        return Environment.GetFolderPath(folder);
    }
}
