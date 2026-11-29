namespace MemCleaner.Reporting;

internal sealed class ErrorLog(ILogFile file, IEventLog eventLog)
{
    public bool Write(string title, string message, Severity severity)
    {
        var text = $"{title}: {message}";

        var fileError = file.Append(text, severity);
        var eventLogText = fileError is null ? text : $"{text}\nCould not write {file.Name}: {fileError}";
        var eventLogError = eventLog.Write(eventLogText, severity);

        if (eventLogError is { } error && fileError is null)
            _ = file.Append($"Could not write to the Windows Event Log (error {error}).", Severity.Warning);

        return fileError is null || eventLogError is null;
    }
}
