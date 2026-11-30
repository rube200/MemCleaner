namespace MemCleaner.Tests.Mocks.Cleaning;

internal sealed class PrivilegesMock : IPrivileges
{
    public bool Result { get; set; } = true;

    public List<string> Requested { get; } = [];

    public bool Enable(params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
            Requested.Add(name);
        return Result;
    }
}
