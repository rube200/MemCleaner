using Windows.Win32;
using MemCleaner.Tray.Native;

namespace MemCleaner.Tests.Tray.Native;

[Collection(nameof(IconRenderer))]
public sealed class IconFactoryTests
{
    [Fact]
    public void Icon_IsCreatedAndDestroyed()
    {
        var icons = new IconFactory();

        var icon = icons.Create(50, default);
        Assert.False(icon.IsNull);

        icons.Destroy(icon);
        Assert.False(PInvoke.DestroyIcon(icon));
        icons.Release();
    }
}
