namespace MemCleaner.Reporting.Native;

internal sealed class StandaloneNotification : INotifier
{
    private const uint IconId = 1;
    private const uint FallbackDisplaySeconds = 5;
    private const uint MaxDisplaySeconds = 30;
    private const int MillisecondsPerSecond = 1000;
    private const int DisplayMarginMs = 1000;

    public void Show(Notification notification)
    {
        var (icon, boxStyle) = notification.Flags switch
        {
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR => (PInvoke.IDI_ERROR, MESSAGEBOX_STYLE.MB_ICONERROR),
            NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING => (PInvoke.IDI_WARNING, MESSAGEBOX_STYLE.MB_ICONWARNING),
            _ => (PInvoke.IDI_INFORMATION, MESSAGEBOX_STYLE.MB_ICONINFORMATION)
        };

        if (!TryShowBalloon(notification, icon))
            _ = PInvoke.MessageBox(default, notification.Text, notification.Title,
                boxStyle | MESSAGEBOX_STYLE.MB_SETFOREGROUND);
    }

    private static unsafe bool TryShowBalloon(Notification notification, PCWSTR icon)
    {
        var hwnd = PInvoke.CreateWindowEx(0, PInvoke.WC_STATIC, App.Name, 0, 0, 0, 0, 0, HWND.HWND_MESSAGE, null,
            null, null);
        if (hwnd.IsNull)
            return false;

        try
        {
            var data = new NOTIFYICONDATAW
            {
                cbSize = (uint)sizeof(NOTIFYICONDATAW),
                hWnd = hwnd,
                uID = IconId,
                uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP |
                         NOTIFY_ICON_DATA_FLAGS.NIF_INFO,
                hIcon = PInvoke.LoadIcon(default, icon)
            };
            NotifyIconText.Set(data.szTip.AsSpan(), App.Name);
            NotifyIconText.SetBalloon(ref data, notification.Title, notification.Text, notification.Flags);

            if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, in data))
                return false;

            Thread.Sleep(DisplayMilliseconds());
            _ = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, in data);
            return true;
        }
        finally
        {
            _ = PInvoke.DestroyWindow(hwnd);
        }
    }

    private static unsafe int DisplayMilliseconds()
    {
        uint seconds;
        if (!PInvoke.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETMESSAGEDURATION, 0, &seconds, 0))
            seconds = FallbackDisplaySeconds;

        return (int)(Math.Min(seconds, MaxDisplaySeconds) * MillisecondsPerSecond) + DisplayMarginMs;
    }
}
