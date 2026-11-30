using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class ShellRunAsMock : IShellRunAs
{
    public int Error { get; set; }

    public (string Path, string Parameters)? Started { get; private set; }

    public int Start(string path, string parameters)
    {
        Started = (path, parameters);
        return Error;
    }
}
