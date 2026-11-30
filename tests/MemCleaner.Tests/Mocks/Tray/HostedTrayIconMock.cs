using Windows.Win32.Foundation;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class HostedTrayIconMock : IHostedTrayIcon
{
    public HWND? AttachedTo { get; private set; }

    public int PictureInvalidations { get; private set; }

    public int ExplorerRestarts { get; private set; }

    public int Closes { get; private set; }
    public bool ModernCallbacks { get; set; } = true;

    public void Attach(HWND owner)
    {
        AttachedTo = owner;
    }

    public void InvalidatePicture()
    {
        PictureInvalidations++;
    }

    public void ExplorerRestarted()
    {
        ExplorerRestarts++;
    }

    public void Close()
    {
        Closes++;
    }
}
