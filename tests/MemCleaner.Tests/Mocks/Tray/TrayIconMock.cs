using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class TrayIconMock : ITrayIcon
{
    public List<(int? Percent, string Tooltip)> Updates { get; } = [];

    public List<Notification> Balloons { get; } = [];

    public void Update(int? percent, string tooltip)
    {
        Updates.Add((percent, tooltip));
    }

    public void Show(Notification notification)
    {
        Balloons.Add(notification);
    }
}
