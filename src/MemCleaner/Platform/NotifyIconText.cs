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

        var kept = capacity - 1;
        if (kept > 0 && char.IsHighSurrogate(text[kept - 1]))
            kept--;

        text.AsSpan(0, kept).CopyTo(buffer);
        buffer[kept] = Ellipsis;
        buffer[kept + 1] = '\0';
    }
}
