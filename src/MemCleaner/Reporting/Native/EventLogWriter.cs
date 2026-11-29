using Windows.Win32.System.EventLog;

namespace MemCleaner.Reporting.Native;

internal static class EventLogWriter
{
    public const int SupportedEventTypes = (int)REPORT_EVENT_TYPE.EVENTLOG_ERROR_TYPE |
                                           (int)REPORT_EVENT_TYPE.EVENTLOG_WARNING_TYPE |
                                           (int)REPORT_EVENT_TYPE.EVENTLOG_INFORMATION_TYPE;

    private const uint EventId = 1;
    private const ushort NoCategory = 0;

    public static int? Write(string text, bool isError)
    {
        using var source = PInvoke.RegisterEventSource(null, App.Name);
        if (source.IsInvalid)
            return Marshal.GetLastPInvokeError();

        var type = isError ? REPORT_EVENT_TYPE.EVENTLOG_ERROR_TYPE : REPORT_EVENT_TYPE.EVENTLOG_WARNING_TYPE;
        return PInvoke.ReportEvent(source, type, NoCategory, EventId, default, [text])
            ? null
            : Marshal.GetLastPInvokeError();
    }
}
