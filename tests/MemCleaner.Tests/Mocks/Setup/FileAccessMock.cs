using MemCleaner.Setup;

namespace MemCleaner.Tests.Mocks.Setup;

internal sealed class FileAccessMock : IFileAccess
{
    public string? Changeable { get; set; }

    public (string File, string TopFolder)? Checked { get; private set; }

    public string? FindChangeable(string file, string topFolder)
    {
        Checked = (file, topFolder);
        return Changeable;
    }
}
