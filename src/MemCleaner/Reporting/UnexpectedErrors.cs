namespace MemCleaner.Reporting;

internal sealed class UnexpectedErrors(ProblemReporter reporter, TimeProvider time)
{
    private readonly RepeatFilter _repeats = new(time);

    public void Report(Exception ex)
    {
        var key = $"{ex.GetType().FullName}: {ex.Message}";
        if (!_repeats.ShouldReport(key, ex.Message, out var note))
            return;

        reporter.Report("Unexpected error", ex.Message + note, Severity.Error, $"{ex}{note}");
    }
}
