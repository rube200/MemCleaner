using MemCleaner.Setup;

namespace MemCleaner.Tests.Mocks.Setup;

internal sealed class ExeCopyMock : IExeCopy
{
    public bool Installed { get; set; }

    public Dictionary<string, Version> Versions { get; } = [];

    public HashSet<string> Missing { get; } = [];

    public bool Alone { get; set; }

    public Exception? LockError { get; set; }

    public Exception? CopyError { get; set; }

    public string? Locked { get; private set; }

    public string? Copied { get; private set; }

    public bool Exists(string exe)
    {
        return Installed && !Missing.Contains(exe);
    }

    public Version VersionOf(string exe)
    {
        return Versions.GetValueOrDefault(exe, new Version(1, 0));
    }

    public bool WorksAlone(string exe)
    {
        return Alone;
    }

    public void Lock(string exe)
    {
        if (LockError is not null)
            throw LockError;

        Locked = exe;
    }

    public void Copy(string to)
    {
        if (CopyError is not null)
            throw CopyError;

        Copied = to;
        if (Locked is not null)
            Versions[to] = VersionOf(Locked);
    }
}
