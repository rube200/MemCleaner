namespace MemCleaner.Tests.Mocks.Reporting;

internal sealed class ReportingMock
{
    public ReportingMock()
    {
        Reporter = new ProblemReporter(new ErrorLog(LogFile, EventLog), Notifier);
    }

    public LogFileMock LogFile { get; } = new();

    public EventLogMock EventLog { get; } = new();

    public NotifierMock Notifier { get; } = new();

    public ProblemReporter Reporter { get; }
}
