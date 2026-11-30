using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class IconFactoryMock : IIconFactory
{
    private nint _next = 100;

    public bool Fails { get; set; }

    public List<(int? Percent, HWND Owner, HICON Icon)> Created { get; } = [];

    public List<HICON> Destroyed { get; } = [];

    public int Releases { get; private set; }

    public HICON Create(int? percent, HWND owner)
    {
        if (Fails)
            return default;

        var icon = (HICON)_next++;
        Created.Add((percent, owner, icon));
        return icon;
    }

    public void Destroy(HICON icon)
    {
        Destroyed.Add(icon);
    }

    public void Release()
    {
        Releases++;
    }
}
