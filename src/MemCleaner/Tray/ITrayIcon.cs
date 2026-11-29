using MemCleaner.Reporting;

namespace MemCleaner.Tray;

internal interface ITrayIcon : INotifier
{
    void Update(int? percent, string tooltip);
}
