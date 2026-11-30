namespace MemCleaner.Tests.Mocks.Reporting;

internal sealed class EventLogMock : IEventLog
{
    public string? RegisterError { get; set; }

    public int? WriteError { get; set; }

    public List<(string Text, Severity Severity)> Events { get; } = [];

    public string? RegisterSource()
    {
        return RegisterError;
    }

    public int? Write(string text, Severity severity)
    {
        Events.Add((text, severity));
        return WriteError;
    }
}
