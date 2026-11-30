using Windows.Win32.UI.Shell;
using MemCleaner.Launch;

namespace MemCleaner.Tests.Launch;

public sealed class StartingInstanceTests
{
    private readonly ReportingMock _reporting = new();
    private readonly RunningInstanceMock _runningInstance = new();

    private StartingInstance StartingInstance => new(_runningInstance, _reporting.Reporter);

    [Fact]
    public void Signal_WhenTheOtherAnswers_Succeeds()
    {
        _runningInstance.AnswersAfter = 3;

        Assert.Equal(0, StartingInstance.Signal());

        Assert.Empty(_reporting.Notifier.Shown);
    }

    [Fact]
    public void Signal_WhenTheOtherNeverAnswers_GivesUpAndSaysSo()
    {
        Assert.Equal(1, StartingInstance.Signal());

        Assert.Equal(new Notification("Not cleaned", "Another MemCleaner is running but didn't respond.",
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING), Assert.Single(_reporting.Notifier.Shown));
    }
}
