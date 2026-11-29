namespace MemCleaner.Reporting;

internal interface IEventLog
{
    string? RegisterSource();

    int? Write(string text, Severity severity);
}
