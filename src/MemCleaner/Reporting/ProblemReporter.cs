namespace MemCleaner.Reporting;

internal sealed class ProblemReporter(ErrorLog log, INotifier notifier)
{
    private INotifier? _tray;

    public void UseTray(INotifier? tray)
    {
        _tray = tray;
    }

    public void Report(string title, string message, Severity severity, string? details = null)
    {
        (_tray ?? notifier).Show(Logged(title, message, severity, details));
    }

    public void ReportWithoutTray(string title, string message, Severity severity, string? details = null)
    {
        notifier.Show(Logged(title, message, severity, details));
    }

    public void Inform(string title, string message)
    {
        notifier.Show(new Notification(title, message, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO));
    }

    private Notification Logged(string title, string message, Severity severity, string? details)
    {
        var text = log.Write(title, details ?? message, severity)
            ? message
            : $"{message}\n(The error log could not be written either.)";
        var flags = severity == Severity.Error
            ? NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR
            : NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING;
        return new Notification(title, text, flags);
    }
}
