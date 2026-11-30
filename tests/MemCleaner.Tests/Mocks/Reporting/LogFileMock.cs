namespace MemCleaner.Tests.Mocks.Reporting;

internal sealed class LogFileMock : ILogFile
{
    public string? Error { get; set; }

    public List<(string Text, Severity Severity)> Lines { get; } = [];
    public string Name => "error.log";

    public string? Append(string text, Severity severity)
    {
        Lines.Add((text, severity));
        return Error;
    }
}
