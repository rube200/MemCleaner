using MemCleaner.Reporting;

namespace MemCleaner.Launch;

internal sealed class StartingInstance(IRunningInstance runningInstance, ProblemReporter reporter)
{
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(2);

    public int Signal()
    {
        if (SpinWait.SpinUntil(runningInstance.SignalClean, SignalTimeout))
            return 0;

        reporter.Report("Not cleaned", $"Another {App.Name} is running but didn't respond.", Severity.Warning);
        return 1;
    }
}
