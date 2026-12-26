using Windows.Win32;
using MemCleaner.Tray.Native;

namespace MemCleaner.Tests.Tray.Native;

[Collection(nameof(IconRenderer))]
public sealed class IconRendererTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(59)]
    [InlineData(60)]
    [InlineData(79)]
    [InlineData(80)]
    [InlineData(100)]
    [InlineData(null)]
    public void Create_DrawsAnIconForEveryPercent(int? percent)
    {
        var icon = IconRenderer.Create(percent, default);

        Assert.False(icon.IsNull);
        Assert.True(PInvoke.DestroyIcon(icon));
    }

    [Fact]
    public void Create_WorksAgainAfterRelease()
    {
        Assert.True(PInvoke.DestroyIcon(IconRenderer.Create(50, default)));
        IconRenderer.Release();

        var icon = IconRenderer.Create(50, default);

        Assert.False(icon.IsNull);
        Assert.True(PInvoke.DestroyIcon(icon));
    }
}
