namespace MemCleaner.Tray;

internal static class IconPixels
{
    private const uint Gray = 0xFF616161;
    private const uint Green = 0xFF2E7D32;
    private const uint Amber = 0xFFC77700;
    private const uint Red = 0xFFC62828;
    private const uint OpaqueAlpha = 0xFF000000;
    private const int AlphaShift = 24;

    private const int AmberFromPercent = 60;
    private const int RedFromPercent = 80;

    private const double TwoDigitFontScale = 0.78;
    private const double ThreeDigitFontScale = 0.56;
    private const int ThreeDigits = 3;
    private const int CornerRadiusDivisor = 5;
    private const int MinCornerRadius = 2;

    public static uint BackgroundColor(int? percent)
    {
        return percent switch
        {
            null => Gray,
            < AmberFromPercent => Green,
            < RedFromPercent => Amber,
            _ => Red
        };
    }

    public static int FontHeight(int size, string text)
    {
        return -(int)Math.Round(size * (text.Length >= ThreeDigits ? ThreeDigitFontScale : TwoDigitFontScale));
    }

    public static RECT? InkBounds(ReadOnlySpan<uint> pixels, int size)
    {
        var ink = new RECT { left = size, top = size, right = 0, bottom = 0 };
        for (var y = 0; y < size; y++)
        {
            var row = pixels.Slice(y * size, size);
            for (var x = 0; x < size; x++)
            {
                if (row[x] >> AlphaShift != 0)
                    continue;

                ink.left = Math.Min(ink.left, x);
                ink.right = Math.Max(ink.right, x + 1);
                ink.top = Math.Min(ink.top, y);
                ink.bottom = Math.Max(ink.bottom, y + 1);
            }
        }

        return ink.right > ink.left ? ink : null;
    }

    public static (int X, int Y) CenteringShift(RECT ink, int size)
    {
        return ((size - (ink.right - ink.left)) / 2 - ink.left, (size - (ink.bottom - ink.top)) / 2 - ink.top);
    }

    public static void MakeOpaque(Span<uint> pixels)
    {
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] |= OpaqueAlpha;
    }

    public static int CornerRadius(int size)
    {
        return Math.Max(MinCornerRadius, size / CornerRadiusDivisor);
    }

    public static void RoundCorners(Span<uint> pixels, int size, int radius)
    {
        var limit = 4 * radius * radius;
        for (var y = 0; y < radius; y++)
        {
            var dy = 2 * (radius - y) - 1;
            var top = y * size;
            var bottom = (size - 1 - y) * size;
            for (var x = 0; x < radius; x++)
            {
                var dx = 2 * (radius - x) - 1;
                if (dx * dx + dy * dy <= limit)
                    break;

                var right = size - 1 - x;
                pixels[top + x] = 0;
                pixels[top + right] = 0;
                pixels[bottom + x] = 0;
                pixels[bottom + right] = 0;
            }
        }
    }
}
