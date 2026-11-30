using Windows.Win32.Foundation;
using MemCleaner.Tray;

namespace MemCleaner.Tests.Tray;

public sealed class IconPixelsTests
{
    private const uint Gray = 0xFF616161;
    private const uint Green = 0xFF2E7D32;
    private const uint Amber = 0xFFC77700;
    private const uint Red = 0xFFC62828;

    private const uint Background = 0xFF123456;
    private const uint Ink = 0x00FFFFFF;
    private const int Size = 8;

    [Theory]
    [InlineData(0, Green)]
    [InlineData(59, Green)]
    [InlineData(60, Amber)]
    [InlineData(79, Amber)]
    [InlineData(80, Red)]
    [InlineData(100, Red)]
    [InlineData(null, Gray)]
    public void BackgroundColor_IsGreenAmberRedOrGrayForUnknown(int? percent, uint expected)
    {
        Assert.Equal(expected, IconPixels.BackgroundColor(percent));
    }

    [Theory]
    [InlineData("?", -12)]
    [InlineData("99", -12)]
    [InlineData("100", -9)]
    public void FontHeight_ShrinksForThreeDigits(string text, int expected)
    {
        Assert.Equal(expected, IconPixels.FontHeight(16, text));
    }

    [Fact]
    public void InkBounds_WithoutInk_IsNull()
    {
        Assert.Null(IconPixels.InkBounds(Canvas(), Size));
    }

    [Fact]
    public void InkBounds_SpansEveryInkPixel()
    {
        var pixels = Canvas();
        pixels[1 * Size + 2] = Ink;
        pixels[4 * Size + 5] = Ink;

        var ink = Assert.NotNull(IconPixels.InkBounds(pixels, Size));

        Assert.Equal((2, 1, 6, 5), (ink.left, ink.top, ink.right, ink.bottom));
    }

    [Theory]
    [InlineData(3, 3, 5, 5, 0, 0)]
    [InlineData(0, 0, 2, 2, 3, 3)]
    [InlineData(5, 1, 8, 4, -3, 1)]
    public void CenteringShift_MovesTheInkToTheMiddle(int left, int top, int right, int bottom, int x, int y)
    {
        var ink = new RECT { left = left, top = top, right = right, bottom = bottom };

        Assert.Equal((x, y), IconPixels.CenteringShift(ink, Size));
    }

    [Fact]
    public void MakeOpaque_KeepsTheColorAndSetsFullAlpha()
    {
        uint[] pixels = [0x00000000, 0x00ABCDEF, 0x80123456];
        uint[] opaque = [0xFF000000, 0xFFABCDEF, 0xFF123456];

        IconPixels.MakeOpaque(pixels);

        Assert.Equal(opaque, pixels);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(16, 3)]
    [InlineData(32, 6)]
    public void CornerRadius_GrowsWithTheIconButNeverBelowTwo(int size, int expected)
    {
        Assert.Equal(expected, IconPixels.CornerRadius(size));
    }

    [Fact]
    public void RoundCorners_ClearsOnlyTheCornerPixels()
    {
        var pixels = Canvas();

        IconPixels.RoundCorners(pixels, Size, 2);

        int[] corners = [0, Size - 1, (Size - 1) * Size, Size * Size - 1];
        for (var i = 0; i < pixels.Length; i++)
            Assert.Equal(corners.Contains(i) ? 0u : Background, pixels[i]);
    }

    private static uint[] Canvas()
    {
        var pixels = new uint[Size * Size];
        Array.Fill(pixels, Background);
        return pixels;
    }
}
