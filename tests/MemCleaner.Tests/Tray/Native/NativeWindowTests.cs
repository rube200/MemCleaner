using System.Threading;
using Windows.Win32;
using MemCleaner.Platform;
using MemCleaner.Tray.Native;

namespace MemCleaner.Tests.Tray.Native;

public sealed class NativeWindowTests
{
    private const nuint Timer = 1;
    private const uint TimerIntervalMs = 60_000;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly uint[] Handled = [WindowMessages.CleanDone, PInvoke.WM_DESTROY];

    [Fact]
    public void Window_GoesThroughItsWholeLife()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Live();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.Start();

        Assert.True(thread.Join(Timeout), "The window didn't finish in time.");
        Assert.Null(failure);
    }

    private static void Live()
    {
        var window = new NativeWindow();
        var received = new List<uint>();
        int? destroyError = null;

        Assert.Null(window.RegisterClass((message, _, _) =>
        {
            if (message == WindowMessages.CleanDone)
            {
                received.Add(message);
                destroyError = window.Destroy();
                return true;
            }

            if (message != PInvoke.WM_DESTROY)
                return false;

            received.Add(message);
            window.Quit();
            return true;
        }));
        Assert.Null(window.Create());
        Assert.True(window.Exists);
        Assert.NotEqual(0u, window.RegisterMessage("TaskbarCreated"));
        Assert.Null(window.AllowMessage(WindowMessages.RemoteClean));
        Assert.Null(window.StartTimer(Timer, TimerIntervalMs, 0));
        window.StopTimer(Timer);
        Assert.True(window.RegisterSessionNotifications());
        window.UnregisterSessionNotifications();
        Assert.Null(window.Post(WindowMessages.CleanDone));

        window.RunMessageLoop();

        Assert.Equal(Handled, received);
        Assert.Null(destroyError);
        Assert.False(window.Exists);
        Assert.NotNull(window.Post(WindowMessages.CleanDone));
        Assert.NotNull(window.Destroy());
    }
}
