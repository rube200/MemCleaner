using System.Runtime.CompilerServices;
using MemCleaner.Reporting;

namespace MemCleaner.Tray;

internal sealed class TrayIcon(ProblemReporter reporter, INotifyIconShell shell, IIconFactory icons)
    : ITrayIcon, IHostedTrayIcon
{
    private const uint IconId = 1;

    private bool _added;
    private HICON _icon;
    private int? _iconPercent;
    private HWND _owner;
    private Notification? _pending;
    private bool _pictureStale = true;
    private string? _tooltip;

    public bool ModernCallbacks { get; private set; }

    public void Attach(HWND owner)
    {
        _owner = owner;
        reporter.UseTray(this);
    }

    public void InvalidatePicture()
    {
        _pictureStale = true;
    }

    public void ExplorerRestarted()
    {
        _added = false;
        InvalidatePicture();
    }

    public void Close()
    {
        Remove();
        icons.Release();
    }

    public void Update(int? percent, string tooltip)
    {
        var pictureChanged = UpdatePicture(percent);
        if (_added && !pictureChanged && tooltip == _tooltip)
            return;

        var data = NewData(NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON |
                           NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
        NotifyIconText.Set(data.szTip.AsSpan(), tooltip);

        var expected = _added ? NOTIFY_ICON_MESSAGE.NIM_MODIFY : NOTIFY_ICON_MESSAGE.NIM_ADD;
        var fallback = _added ? NOTIFY_ICON_MESSAGE.NIM_ADD : NOTIFY_ICON_MESSAGE.NIM_MODIFY;
        NOTIFY_ICON_MESSAGE done;
        if (shell.Send(expected, in data))
        {
            done = expected;
        }
        else if (shell.Send(fallback, in data))
        {
            done = fallback;
        }
        else
        {
            _added = false;
            return;
        }

        _added = true;
        _tooltip = tooltip;

        if (done == NOTIFY_ICON_MESSAGE.NIM_ADD)
        {
            data.uVersion = PInvoke.NOTIFYICON_VERSION_4;
            ModernCallbacks = shell.Send(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, in data);
        }

        if (_pending is not { } pending)
            return;

        _pending = null;
        Show(pending);
    }

    public void Show(Notification notification)
    {
        if (!_added)
        {
            _pending = notification;
            return;
        }

        var data = NewData(NOTIFY_ICON_DATA_FLAGS.NIF_INFO);
        NotifyIconText.SetBalloon(ref data, notification.Title, notification.Text, notification.Flags);
        if (shell.Send(NOTIFY_ICON_MESSAGE.NIM_MODIFY, in data))
            return;

        _added = false;
        _pending = notification;
    }

    public void Remove()
    {
        reporter.UseTray(null);
        _ = shell.Send(NOTIFY_ICON_MESSAGE.NIM_DELETE, NewData(0));
        if (!_icon.IsNull)
            icons.Destroy(_icon);
        _icon = default;
        _pictureStale = true;
        _added = false;
        _owner = default;
    }

    private bool UpdatePicture(int? percent)
    {
        if (!_pictureStale && percent == _iconPercent && !_icon.IsNull)
            return false;

        var icon = icons.Create(percent, _owner);
        if (icon.IsNull)
            return false;

        if (!_icon.IsNull)
            icons.Destroy(_icon);
        _icon = icon;
        _iconPercent = percent;
        _pictureStale = false;
        return true;
    }

    private NOTIFYICONDATAW NewData(NOTIFY_ICON_DATA_FLAGS flags)
    {
        return new NOTIFYICONDATAW
        {
            cbSize = (uint)Unsafe.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _owner,
            uID = IconId,
            uFlags = flags,
            uCallbackMessage = WindowMessages.TrayIconCallback,
            hIcon = _icon
        };
    }
}
