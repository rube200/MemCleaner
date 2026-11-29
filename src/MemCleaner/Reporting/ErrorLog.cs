using System.Globalization;
using System.IO;
using System.Security;
using MemCleaner.Reporting.Native;
using Microsoft.Win32;

namespace MemCleaner.Reporting;

internal static class ErrorLog
{
    private const string LogFileName = "error.log";
    private const string OldLogFileName = "error.old.log";
    private const long MaxLogBytes = 1 << 20;
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";
    private const string LineSeparator = " | ";

    private const string EventSourceKey = @"SYSTEM\CurrentControlSet\Services\EventLog\Application\" + App.Name;
    private const string EventMessageFileName = "EventCreate.exe";
    private const string EventMessageFileValue = "EventMessageFile";
    private const string TypesSupportedValue = "TypesSupported";

    private static readonly Lock FileLock = new();

    private static string FolderPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), App.Name);

    public static string? RegisterEventSource()
    {
        var messageFile = Path.Combine(Environment.SystemDirectory, EventMessageFileName);
        if (!File.Exists(messageFile))
            return $"{messageFile} not found";

        try
        {
            using var key = Registry.LocalMachine.CreateSubKey(EventSourceKey);
            if (key.GetValue(EventMessageFileValue) as string != messageFile)
                key.SetValue(EventMessageFileValue, messageFile, RegistryValueKind.String);
            if (key.GetValue(TypesSupportedValue) is not EventLogWriter.SupportedEventTypes)
                key.SetValue(TypesSupportedValue, EventLogWriter.SupportedEventTypes, RegistryValueKind.DWord);
            return null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            return ex.Message;
        }
    }

    public static bool Write(string title, string message, bool isError)
    {
        var text = $"{title}: {message}";

        var fileError = WriteFile(text, isError);
        var eventLogText = fileError is null ? text : $"{text}\nCould not write {LogFileName}: {fileError}";
        var eventLogError = EventLogWriter.Write(eventLogText, isError);

        if (eventLogError is { } error && fileError is null)
            WriteFile($"Could not write to the Windows Event Log (error {error}).", false);

        return fileError is null || eventLogError is null;
    }

    private static string? WriteFile(string text, bool isError)
    {
        try
        {
            lock (FileLock)
            {
                var directory = FolderPath;
                Directory.CreateDirectory(directory);

                var path = Path.Combine(directory, LogFileName);
                var file = new FileInfo(path);
                if (file is { Exists: true, Length: > MaxLogBytes })
                    File.Move(path, Path.Combine(directory, OldLogFileName), true);

                var timestamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
                var level = isError ? "ERROR" : "WARN ";
                File.AppendAllText(path,
                    $"{timestamp} {level} {text.ReplaceLineEndings(LineSeparator)}{Environment.NewLine}");
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }
}
