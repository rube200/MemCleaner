using Windows.Win32.UI.Shell;

namespace MemCleaner.Tests.Reporting;

public sealed class ProblemReporterTests
{
    private readonly ReportingMock _reporting = new();
    private readonly NotifierMock _tray = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Report_WithoutTray_ShowsAStandaloneNotification(bool isError)
    {
        var severity = isError ? Severity.Error : Severity.Warning;
        var flags = isError ? NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR : NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING;

        _reporting.Reporter.Report("Title", "message", severity);

        Assert.Equal(new Notification("Title", "message", flags), Assert.Single(_reporting.Notifier.Shown));
        Assert.Equal(("Title: message", severity), Assert.Single(_reporting.LogFile.Lines));
    }

    [Fact]
    public void Report_WithTray_ShowsATrayBalloon()
    {
        _reporting.Reporter.UseTray(_tray);

        _reporting.Reporter.Report("Title", "message", Severity.Error);

        Assert.Equal(new Notification("Title", "message", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_tray.Shown));
        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Report_AfterTheTrayIsGone_ShowsAStandaloneNotificationAgain()
    {
        _reporting.Reporter.UseTray(_tray);
        _reporting.Reporter.UseTray(null);

        _reporting.Reporter.Report("Title", "message", Severity.Warning);

        Assert.Equal("message", Assert.Single(_reporting.Notifier.Shown).Text);
        Assert.Empty(_tray.Shown);
    }

    [Fact]
    public void Report_LogsTheDetailsButShowsTheMessage()
    {
        _reporting.Reporter.Report("Title", "short", Severity.Error, "long stack trace");

        Assert.Equal("Title: long stack trace", Assert.Single(_reporting.LogFile.Lines).Text);
        Assert.Equal("short", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Report_WhenNothingCouldBeLogged_SaysSo()
    {
        _reporting.LogFile.Error = "disk full";
        _reporting.EventLog.WriteError = 5;

        _reporting.Reporter.Report("Title", "message", Severity.Error);

        Assert.Equal("message\n(The error log could not be written either.)",
            Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void ReportWithoutTray_IgnoresTheTray()
    {
        _reporting.Reporter.UseTray(_tray);

        _reporting.Reporter.ReportWithoutTray("Title", "message", Severity.Warning, "details");

        Assert.Equal(new Notification("Title", "message", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING),
            Assert.Single(_reporting.Notifier.Shown));
        Assert.Empty(_tray.Shown);
        Assert.Equal("Title: details", Assert.Single(_reporting.LogFile.Lines).Text);
    }

    [Fact]
    public void Inform_ShowsInfoWithoutLogging()
    {
        _reporting.Reporter.Inform("Uninstalled", "Deleted MemCleaner.exe.");

        Assert.Equal(new Notification("Uninstalled", "Deleted MemCleaner.exe.", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO),
            Assert.Single(_reporting.Notifier.Shown));
        Assert.Empty(_reporting.LogFile.Lines);
        Assert.Empty(_reporting.EventLog.Events);
    }
}
