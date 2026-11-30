using System.Linq;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Mocks.Tray;

internal sealed class NotifyIconShellMock : INotifyIconShell
{
    private readonly HashSet<NOTIFY_ICON_MESSAGE> _fails = [];

    public List<Sent> Calls { get; } = [];

    public IEnumerable<NOTIFY_ICON_MESSAGE> Messages => Calls.Select(call => call.Message);

    public bool Send(NOTIFY_ICON_MESSAGE message, in NOTIFYICONDATAW data)
    {
        var copy = data;
        Calls.Add(new Sent(message, copy.uFlags, copy.hWnd, copy.hIcon, Text(copy.szTip.AsSpan()),
            Text(copy.szInfoTitle.AsSpan()), Text(copy.szInfo.AsSpan()), copy.uVersion));
        return !_fails.Contains(message);
    }

    public void Fail(params NOTIFY_ICON_MESSAGE[] messages)
    {
        _fails.UnionWith(messages);
    }

    public void Recover()
    {
        _fails.Clear();
    }

    private static string Text(ReadOnlySpan<char> buffer)
    {
        var end = buffer.IndexOf('\0');
        return buffer[..(end < 0 ? buffer.Length : end)].ToString();
    }

    public sealed record Sent(
        NOTIFY_ICON_MESSAGE Message,
        NOTIFY_ICON_DATA_FLAGS Flags,
        HWND Owner,
        HICON Icon,
        string Tip,
        string InfoTitle,
        string Info,
        uint Version);
}
