using System.IO;
using Windows.Win32;
using Windows.Win32.Foundation;
using MemCleaner.Platform;
using MemCleaner.Platform.Native;

namespace MemCleaner.Tests.Platform.Native;

[Collection(nameof(HiddenDesktop))]
public sealed class RunningInstanceTests
{
    private readonly RunningInstance _runningInstance = new();

    [Fact]
    public void WhenNoneIsRunning_ThereIsNothingToFindOrStop()
    {
        HiddenDesktop.Run(() =>
        {
            Assert.Null(_runningInstance.ExePath());
            Assert.False(_runningInstance.SignalClean());
            Assert.True(_runningInstance.Stop(0));
        });
    }

    [Fact]
    public void ExePath_LeadsToTheExeOfTheRunningOne()
    {
        HiddenDesktop.Run(() => HiddenDesktop.WithTrayWindow(_ =>
            Assert.EndsWith($@"\{Path.GetFileName(Environment.ProcessPath)}", _runningInstance.ExePath())));
    }

    [Fact]
    public void SignalClean_AsksTheRunningOneToClean()
    {
        HiddenDesktop.Run(() => HiddenDesktop.WithTrayWindow(window =>
        {
            Assert.True(_runningInstance.SignalClean());
            Assert.Equal(WindowMessages.RemoteClean, NextMessage(window));
        }));
    }

    [Fact]
    public void Stop_WhenTheRunningOneDoesNotExit_AsksItAndGivesUp()
    {
        HiddenDesktop.Run(() => HiddenDesktop.WithTrayWindow(window =>
        {
            Assert.False(_runningInstance.Stop(10));
            Assert.Equal(WindowMessages.RemoteExit, NextMessage(window));
        }));
    }

    private static uint NextMessage(HWND window)
    {
        Assert.True(PInvoke.GetMessage(out var message, window, PInvoke.WM_APP, WindowMessages.RemoteExit) > 0);
        return message.message;
    }
}
