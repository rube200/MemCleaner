using Windows.Win32;
using MemCleaner.Tray;
using MemCleaner.Tray.Native;

namespace MemCleaner.Tests.Tray.Native;

[Collection(nameof(HiddenDesktop))]
public sealed class TrayMenuTests
{
    private const uint KeyDown = 0x0100;
    private const uint Enter = 0x0D;
    private const uint Escape = 0x1B;
    private const uint Down = 0x28;

    [Theory]
    [InlineData(false, false, MenuCommand.Clean, Down, Enter)]
    [InlineData(false, true, MenuCommand.StartWithWindows, Down, Down, Enter)]
    [InlineData(true, false, MenuCommand.Exit, Down, Down, Down, Enter)]
    [InlineData(true, true, MenuCommand.None, Escape)]
    public void Show_ReturnsTheChosenCommand(bool cleaning, bool startWithWindows, object expected,
        params uint[] keys)
    {
        HiddenDesktop.Run(() => HiddenDesktop.WithTrayWindow(window =>
        {
            foreach (var key in keys)
                Assert.True(PInvoke.PostMessage(window, KeyDown, key, default));

            Assert.Equal(expected, TrayMenu.Show(window, 0, 0, cleaning, startWithWindows));
        }));
    }
}
