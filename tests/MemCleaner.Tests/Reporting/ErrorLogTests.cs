namespace MemCleaner.Tests.Reporting;

public sealed class ErrorLogTests
{
    private readonly EventLogMock _eventLog = new();
    private readonly LogFileMock _file = new();

    private ErrorLog Log => new(_file, _eventLog);

    [Fact]
    public void Write_SendsTheSameTextToBoth()
    {
        Assert.True(Log.Write("Could not exit", "denied", Severity.Error));

        Assert.Equal(("Could not exit: denied", Severity.Error), Assert.Single(_file.Lines));
        Assert.Equal(("Could not exit: denied", Severity.Error), Assert.Single(_eventLog.Events));
    }

    [Fact]
    public void Write_WhenTheFileFails_TellsTheEventLogWhy()
    {
        _file.Error = "disk full";

        Assert.True(Log.Write("Title", "message", Severity.Warning));

        Assert.Equal("Title: message\nCould not write error.log: disk full", Assert.Single(_eventLog.Events).Text);
    }

    [Fact]
    public void Write_WhenTheEventLogFails_NotesItInTheFile()
    {
        _eventLog.WriteError = 5;

        Assert.True(Log.Write("Title", "message", Severity.Error));

        Assert.Equal(2, _file.Lines.Count);
        Assert.Equal(("Could not write to the Windows Event Log (error 5).", Severity.Warning), _file.Lines[1]);
    }

    [Fact]
    public void Write_WhenBothFail_ReportsFailure()
    {
        _file.Error = "disk full";
        _eventLog.WriteError = 5;

        Assert.False(Log.Write("Title", "message", Severity.Error));
        Assert.Equal(("Title: message", Severity.Error), Assert.Single(_file.Lines));
    }
}
