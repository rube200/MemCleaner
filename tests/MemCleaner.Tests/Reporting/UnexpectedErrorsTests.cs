using Windows.Win32.UI.Shell;
using Microsoft.Extensions.Time.Testing;

namespace MemCleaner.Tests.Reporting;

public sealed class UnexpectedErrorsTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(5);
    private readonly UnexpectedErrors _errors;

    private readonly ReportingMock _reporting = new();
    private readonly FakeTimeProvider _time = new();

    public UnexpectedErrorsTests()
    {
        _errors = new UnexpectedErrors(_reporting.Reporter, _time);
    }

    [Fact]
    public void Report_ShowsTheMessageAndLogsTheException()
    {
        _errors.Report(new InvalidOperationException("broken"));

        Assert.Equal(new Notification("Unexpected error", "broken", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR),
            Assert.Single(_reporting.Notifier.Shown));
        Assert.StartsWith("Unexpected error: System.InvalidOperationException: broken",
            Assert.Single(_reporting.LogFile.Lines).Text);
    }

    [Fact]
    public void Report_SameErrorSoonAfter_IsHeldBack()
    {
        _errors.Report(new InvalidOperationException("broken"));
        _time.Advance(Quiet - TimeSpan.FromMilliseconds(1));
        _errors.Report(new InvalidOperationException("broken"));

        Assert.Equal("broken", Assert.Single(_reporting.Notifier.Shown).Text);
    }

    [Fact]
    public void Report_SameErrorLater_SaysHowOftenItHappened()
    {
        _errors.Report(new InvalidOperationException("broken"));
        _errors.Report(new InvalidOperationException("broken"));
        _time.Advance(Quiet);
        _errors.Report(new InvalidOperationException("broken"));

        Assert.Equal("broken\n(It also happened 1 more time since the last report.)",
            _reporting.Notifier.Shown[1].Text);
    }

    [Fact]
    public void Report_DifferentExceptionTypeWithTheSameMessage_IsNotHeldBack()
    {
        _errors.Report(new InvalidOperationException("broken"));
        _errors.Report(new ArgumentException("broken"));

        Assert.Equal(2, _reporting.Notifier.Shown.Count);
    }
}
