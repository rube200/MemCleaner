namespace MemCleaner.Platform;

internal static class NotifyIconText
{
    private const char Ellipsis = '…';

    public static void SetBalloon(ref NOTIFYICONDATAW data, string title, string text,
        NOTIFY_ICON_INFOTIP_FLAGS flags)
    {
        Set(data.szInfoTitle.AsSpan(), title);
        Set(data.szInfo.AsSpan(), text);
        data.dwInfoFlags = flags | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_NOSOUND;
    }

    public static void Set(Span<char> buffer, string text)
    {
        var capacity = buffer.Length - 1;
        if (text.Length <= capacity)
        {
            text.AsSpan().CopyTo(buffer);
            buffer[text.Length] = '\0';
            return;
        }

        text.AsSpan(0, capacity - 1).CopyTo(buffer);
        buffer[capacity - 1] = Ellipsis;
        buffer[capacity] = '\0';
    }
}
