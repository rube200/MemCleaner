namespace MemCleaner.Tray.Native;

internal sealed class NotifyIconShell : INotifyIconShell
{
    public bool Send(NOTIFY_ICON_MESSAGE message, in NOTIFYICONDATAW data)
    {
        return PInvoke.Shell_NotifyIcon(message, in data);
    }
}
