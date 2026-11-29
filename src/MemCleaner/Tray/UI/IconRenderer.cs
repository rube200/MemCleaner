using Windows.Win32.Graphics.Gdi;

namespace MemCleaner.Tray.UI;

internal static class IconRenderer
{
    private const string UnknownText = "?";
    private const uint Gray = 0xFF616161;
    private const uint Green = 0xFF2E7D32;
    private const uint Amber = 0xFFC77700;
    private const uint Red = 0xFFC62828;
    private const uint TextColor = 0x00FFFFFF;
    private const uint InvalidColor = 0xFFFFFFFF;
    private const uint OpaqueAlpha = 0xFF000000;
    private const int AlphaShift = 24;

    private const int AmberFromPercent = 60;
    private const int RedFromPercent = 80;

    private const int FallbackSize = 16;
    private const ushort BitsPerPixel = 32;
    private const string FontFace = "Segoe UI";
    private const double TwoDigitFontScale = 0.78;
    private const double ThreeDigitFontScale = 0.56;
    private const int ThreeDigits = 3;
    private const int CornerRadiusDivisor = 5;
    private const int MinCornerRadius = 2;
    private const int MaskRowAlignmentBits = 16;
    private const int MaskRowAlignmentBytes = MaskRowAlignmentBits / 8;

    private const DRAW_TEXT_FORMAT TextFormat =
        DRAW_TEXT_FORMAT.DT_CENTER | DRAW_TEXT_FORMAT.DT_VCENTER | DRAW_TEXT_FORMAT.DT_SINGLELINE |
        DRAW_TEXT_FORMAT.DT_NOCLIP;

    private static HFONT _font;
    private static int _fontHeight;

    private static HDC _dc;
    private static HBITMAP _color;
    private static HBITMAP _mask;
    private static unsafe void* _bits;
    private static int _canvasSize;

    public static unsafe HICON Create(int? percent, HWND window)
    {
        var size = IconSize(window);
        if (!EnsureCanvas(size))
            return default;

        var oldBitmap = PInvoke.SelectObject(_dc, _color);
        if (oldBitmap.IsNull)
            return default;

        var pixels = new Span<uint>(_bits, size * size);
        var drawn = DrawPercent(_dc, pixels, size, percent);
        _ = PInvoke.SelectObject(_dc, oldBitmap);
        if (!drawn)
            return default;

        MakeOpaque(pixels);
        RoundCorners(pixels, size, CornerRadius(size));
        var info = new ICONINFO { fIcon = true, hbmMask = _mask, hbmColor = _color };
        return PInvoke.CreateIconIndirect(&info);
    }

    public static void Release()
    {
        ReleaseCanvas();
        _ = PInvoke.DeleteDC(_dc);
        _ = PInvoke.DeleteObject(_font);
        _dc = default;
        _font = default;
    }

    private static int IconSize(HWND window)
    {
        var size = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, PInvoke.GetDpiForWindow(window));
        return size > 0 ? size : FallbackSize;
    }

    private static unsafe bool EnsureCanvas(int size)
    {
        if (size == _canvasSize)
            return true;

        ReleaseCanvas();
        if (_dc.IsNull)
            _dc = PInvoke.CreateCompatibleDC();
        _color = CreateColorBitmap(_dc, size, out _bits);
        _mask = CreateOpaqueMask(size);
        if (_dc.IsNull || _color.IsNull || _mask.IsNull)
        {
            ReleaseCanvas();
            return false;
        }

        _canvasSize = size;
        return true;
    }

    private static unsafe void ReleaseCanvas()
    {
        _ = PInvoke.DeleteObject(_color);
        _ = PInvoke.DeleteObject(_mask);
        _color = default;
        _mask = default;
        _bits = null;
        _canvasSize = 0;
    }

    private static unsafe HBITMAP CreateColorBitmap(HDC dc, int size, out void* pixels)
    {
        var bitmapInfo = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = size,
                biHeight = -size,
                biPlanes = 1,
                biBitCount = BitsPerPixel,
                biCompression = (uint)BI_COMPRESSION.BI_RGB
            }
        };

        void* bits;
        var bitmap = PInvoke.CreateDIBSection(dc, &bitmapInfo, DIB_USAGE.DIB_RGB_COLORS, &bits, default, 0);
        pixels = bitmap.IsNull ? null : bits;
        return bitmap;
    }

    private static unsafe HBITMAP CreateOpaqueMask(int size)
    {
        Span<byte> maskBits =
            stackalloc byte[(size + MaskRowAlignmentBits - 1) / MaskRowAlignmentBits * MaskRowAlignmentBytes * size];
        fixed (byte* maskPointer = maskBits)
        {
            return PInvoke.CreateBitmap(size, size, 1, 1, maskPointer);
        }
    }

    private static bool DrawPercent(HDC dc, Span<uint> pixels, int size, int? percent)
    {
        var text = percent?.ToString() ?? UnknownText;
        var oldFont = PInvoke.SelectObject(dc, Font(FontHeight(size, text)));
        if (oldFont.IsNull)
            return false;

        var drawn = PInvoke.SetBkMode(dc, BACKGROUND_MODE.TRANSPARENT) != 0 &&
                    PInvoke.SetTextColor(dc, (COLORREF)TextColor).Value != InvalidColor &&
                    DrawCentered(dc, pixels, size, BackgroundColor(percent), text);
        _ = PInvoke.SelectObject(dc, oldFont);
        return drawn;
    }

    private static bool DrawCentered(HDC dc, Span<uint> pixels, int size, uint background, string text)
    {
        if (!DrawText(dc, pixels, background, text, new RECT { right = size, bottom = size }))
            return false;

        if (InkBounds(pixels, size) is not { } ink)
            return true;

        var (shiftX, shiftY) = CenteringShift(ink, size);
        return (shiftX == 0 && shiftY == 0) ||
               DrawText(dc, pixels, background, text,
                   new RECT { left = shiftX, top = shiftY, right = size + shiftX, bottom = size + shiftY });
    }

    private static int FontHeight(int size, string text)
    {
        return -(int)Math.Round(size * (text.Length >= ThreeDigits ? ThreeDigitFontScale : TwoDigitFontScale));
    }

    private static HFONT Font(int height)
    {
        if (!_font.IsNull)
        {
            if (height == _fontHeight)
                return _font;

            _ = PInvoke.DeleteObject(_font);
        }

        _font = CreateFont(height);
        _fontHeight = height;
        return _font;
    }

    private static unsafe HFONT CreateFont(int height)
    {
        fixed (char* face = FontFace)
        {
            return PInvoke.CreateFont(height, 0, 0, 0, (int)FONT_WEIGHT.FW_BOLD, 0, 0, 0, FONT_CHARSET.DEFAULT_CHARSET,
                FONT_OUTPUT_PRECISION.OUT_DEFAULT_PRECIS, FONT_CLIP_PRECISION.CLIP_DEFAULT_PRECIS,
                FONT_QUALITY.ANTIALIASED_QUALITY, 0, face);
        }
    }

    private static uint BackgroundColor(int? percent)
    {
        return percent switch
        {
            null => Gray,
            < AmberFromPercent => Green,
            < RedFromPercent => Amber,
            _ => Red
        };
    }

    private static unsafe bool DrawText(HDC dc, Span<uint> pixels, uint background, string text, RECT area)
    {
        pixels.Fill(background);
        fixed (char* chars = text)
        {
            return PInvoke.DrawText(dc, chars, -1, &area, TextFormat) != 0 && PInvoke.GdiFlush();
        }
    }

    private static RECT? InkBounds(ReadOnlySpan<uint> pixels, int size)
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

    private static (int X, int Y) CenteringShift(RECT ink, int size)
    {
        return ((size - (ink.right - ink.left)) / 2 - ink.left, (size - (ink.bottom - ink.top)) / 2 - ink.top);
    }

    private static void MakeOpaque(Span<uint> pixels)
    {
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] |= OpaqueAlpha;
    }

    private static int CornerRadius(int size)
    {
        return Math.Max(MinCornerRadius, size / CornerRadiusDivisor);
    }

    private static void RoundCorners(Span<uint> pixels, int size, int radius)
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
