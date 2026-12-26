using System.ComponentModel;
using MemCleaner.Platform;

namespace MemCleaner.Tests.Platform;

public sealed class RunningInstanceExtensionsTests
{
    private readonly RunningInstanceMock _runningInstance = new();

    [Fact]
    public void Close_WhenItExits_HasNoProblem()
    {
        Assert.Null(_runningInstance.Close());
        Assert.Equal(5000u, _runningInstance.StopTimeoutMs);
    }

    [Fact]
    public void Close_WhenItDoesNotExit_SaysSo()
    {
        _runningInstance.Stopped = false;

        Assert.Equal("MemCleaner is still running. Exit it and try again.", _runningInstance.Close());
    }

    [Fact]
    public void Close_WhenItCannotBeReached_ReturnsTheReason()
    {
        _runningInstance.StopFails = new Win32Exception(5, "Access is denied.");

        Assert.Equal("Could not close the running MemCleaner: Access is denied.", _runningInstance.Close());
    }
}
