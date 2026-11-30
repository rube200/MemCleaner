namespace MemCleaner.Tests.Mocks.Reporting;

internal sealed class NotifierMock : INotifier
{
    public List<Notification> Shown { get; } = [];

    public void Show(Notification notification)
    {
        Shown.Add(notification);
    }
}
