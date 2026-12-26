using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class RunningInstanceMock : IRunningInstance
{
    private int _signals;

    public int AnswersAfter { get; set; } = int.MaxValue;

    public bool Stopped { get; set; } = true;

    public Exception? StopFails { get; set; }

    public uint? StopTimeoutMs { get; private set; }

    public string? Exe { get; set; }

    public Exception? ExePathFails { get; set; }

    public string? ExePath()
    {
        return ExePathFails is null ? Exe : throw ExePathFails;
    }

    public bool SignalClean()
    {
        _signals++;
        return _signals >= AnswersAfter;
    }

    public bool Stop(uint timeoutMs)
    {
        StopTimeoutMs = timeoutMs;
        return StopFails is null ? Stopped : throw StopFails;
    }
}
