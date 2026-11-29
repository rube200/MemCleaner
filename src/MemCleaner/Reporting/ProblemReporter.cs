using MemCleaner.Reporting.UI;

namespace MemCleaner.Reporting;

internal static class ProblemReporter
{
    private static Action<string, string, NOTIFY_ICON_INFOTIP_FLAGS>? _showInTray;

    public static void UseTray(Action<string, string, NOTIFY_ICON_INFOTIP_FLAGS>? showBalloon)
    {
        _showInTray = showBalloon;
    }

    public static void Report(string title, string message, bool isError, string? details = null)
    {
        message = Logged(title, message, isError, details);
        var flags = NotificationFlags(isError);
        if (_showInTray is { } showInTray)
            showInTray(title, message, flags);
        else
            StandaloneNotification.Show(title, message, flags);
    }

    public static void ReportWithoutTray(string title, string message, bool isError, string? details = null)
    {
        StandaloneNotification.Show(title, Logged(title, message, isError, details), NotificationFlags(isError));
    }

    public static void Inform(string title, string message)
    {
        StandaloneNotification.Show(title, message, NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO);
    }

    private static NOTIFY_ICON_INFOTIP_FLAGS NotificationFlags(bool isError)
    {
        return isError ? NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR : NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING;
    }

    private static string Logged(string title, string message, bool isError, string? details)
    {
        return ErrorLog.Write(title, details ?? message, isError)
            ? message
            : $"{message}\n(The error log could not be written either.)";
    }
}
