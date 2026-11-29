namespace MemCleaner.Reporting;

internal interface ILogFile
{
    string Name { get; }

    string? Append(string text, Severity severity);
}
