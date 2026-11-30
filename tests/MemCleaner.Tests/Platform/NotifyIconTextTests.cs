using Windows.Win32.UI.Shell;
using MemCleaner.Platform;

namespace MemCleaner.Tests.Platform;

public sealed class NotifyIconTextTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("abc", "abc")]
    [InlineData("abcd", "abcd")]
    [InlineData("abcde", "abc…")]
    [InlineData("abcdefgh", "abc…")]
    [InlineData("ab😀cd", "ab…")]
    [InlineData("a😀", "a😀")]
    public void Set_FitsTextOrEndsItWithEllipsis(string text, string expected)
    {
        Span<char> buffer = stackalloc char[5];
        buffer.Fill('x');

        NotifyIconText.Set(buffer, text);

        Assert.Equal(expected, Text(buffer));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("a", "a")]
    [InlineData("ab", "…")]
    [InlineData("😀", "…")]
    public void Set_InTheSmallestBuffer_StillEndsTheText(string text, string expected)
    {
        Span<char> buffer = stackalloc char[2];

        NotifyIconText.Set(buffer, text);

        Assert.Equal(expected, Text(buffer));
    }

    [Fact]
    public void SetBalloon_FillsTitleAndTextAndMutesSound()
    {
        var data = new NOTIFYICONDATAW();

        NotifyIconText.SetBalloon(ref data, "Freed 1.0 GB", "RAM 50% → 40%", NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO);

        Assert.Equal("Freed 1.0 GB", Text(data.szInfoTitle.AsSpan()));
        Assert.Equal("RAM 50% → 40%", Text(data.szInfo.AsSpan()));
        Assert.Equal(NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO | NOTIFY_ICON_INFOTIP_FLAGS.NIIF_NOSOUND, data.dwInfoFlags);
    }

    private static string Text(ReadOnlySpan<char> buffer)
    {
        return buffer[..buffer.IndexOf('\0')].ToString();
    }
}
