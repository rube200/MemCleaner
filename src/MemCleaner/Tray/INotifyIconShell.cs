namespace MemCleaner.Tray;

internal interface INotifyIconShell
{
    bool Send(NOTIFY_ICON_MESSAGE message, in NOTIFYICONDATAW data);
}
