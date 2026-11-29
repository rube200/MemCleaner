using System.IO;
using System.Security;
using Windows.Win32.System.EventLog;
using Microsoft.Win32;

namespace MemCleaner.Reporting.Native;

internal sealed class EventLogWriter : IEventLog
{
    private const int SupportedEventTypes = (int)REPORT_EVENT_TYPE.EVENTLOG_ERROR_TYPE |
                                            (int)REPORT_EVENT_TYPE.EVENTLOG_WARNING_TYPE |
                                            (int)REPORT_EVENT_TYPE.EVENTLOG_INFORMATION_TYPE;

    private const uint EventId = 1;
    private const ushort NoCategory = 0;

    private const string SourceKey = @"SYSTEM\CurrentControlSet\Services\EventLog\Application\" + App.Name;
    private const string MessageFileName = "EventCreate.exe";
    private const string MessageFileValue = "EventMessageFile";
    private const string TypesSupportedValue = "TypesSupported";

    public string? RegisterSource()
    {
        var messageFile = Path.Combine(Environment.SystemDirectory, MessageFileName);
        if (!File.Exists(messageFile))
            return $"{messageFile} not found";

        try
        {
            using var key = Registry.LocalMachine.CreateSubKey(SourceKey);
            if (key.GetValue(MessageFileValue) as string != messageFile)
                key.SetValue(MessageFileValue, messageFile, RegistryValueKind.String);
            if (key.GetValue(TypesSupportedValue) is not SupportedEventTypes)
                key.SetValue(TypesSupportedValue, SupportedEventTypes, RegistryValueKind.DWord);
            return null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            return ex.Message;
        }
    }

    public int? Write(string text, Severity severity)
    {
        using var source = PInvoke.RegisterEventSource(null, App.Name);
        if (source.IsInvalid)
            return Marshal.GetLastPInvokeError();

        var type = severity == Severity.Error
            ? REPORT_EVENT_TYPE.EVENTLOG_ERROR_TYPE
            : REPORT_EVENT_TYPE.EVENTLOG_WARNING_TYPE;
        return PInvoke.ReportEvent(source, type, NoCategory, EventId, default, [text])
            ? null
            : Marshal.GetLastPInvokeError();
    }
}
