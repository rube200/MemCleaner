using Windows.Win32;
using MemCleaner.Platform;
using MemCleaner.Tray;
using MemCleaner.Tray.Native;

namespace MemCleaner.Tests.Tray.Native;

[Collection(nameof(HiddenDesktop))]
public sealed class NativeWindowTests
{
    private const nuint Timer = 1;
    private const uint TimerIntervalMs = 60_000;
    private const uint KeyDown = 0x0100;
    private const nuint Escape = 0x1B;

    private static readonly uint[] Handled = [WindowMessages.CleanDone, PInvoke.WM_DESTROY];

    [Fact]
    public void Window_GoesThroughItsWholeLife()
    {
        HiddenDesktop.Run(Live);
    }

    private static void Live()
    {
        var window = new NativeWindow();
        var received = new List<uint>();
        int? destroyError = null;

        Assert.Null(window.RegisterClass((message, _, _) =>
        {
            switch (message)
            {
                case WindowMessages.CleanDone:
                    received.Add(message);
                    destroyError = window.Destroy();
                    return true;
                case PInvoke.WM_DESTROY:
                    received.Add(message);
                    window.Quit();
                    return true;
                default:
                    return false;
            }
        }));
        Assert.Null(window.Create());
        Assert.True(window.Exists);
        Assert.NotEqual(0u, window.RegisterMessage("TaskbarCreated"));
        Assert.Null(window.AllowMessage(WindowMessages.RemoteClean));
        Assert.Null(window.StartTimer(Timer, TimerIntervalMs, 0));
        window.StopTimer(Timer);
        Assert.True(window.RegisterSessionNotifications());
        window.UnregisterSessionNotifications();
        Assert.True(PInvoke.PostMessage(window.Handle, KeyDown, Escape, default));
        Assert.Equal(MenuCommand.None, window.ShowMenu(0, 0, false, false));
        Assert.Null(window.Post(WindowMessages.CleanDone));

        window.RunMessageLoop();

        Assert.Equal(Handled, received);
        Assert.Null(destroyError);
        Assert.False(window.Exists);
        Assert.NotNull(window.Post(WindowMessages.CleanDone));
        Assert.NotNull(window.Destroy());
    }
}
