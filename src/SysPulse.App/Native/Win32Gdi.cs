using System.Runtime.InteropServices;

namespace SysPulse.App.Native;

public static partial class Win32Gdi
{
    public const int TRANSPARENT = 1;
    public const int OPAQUE = 2;

    public const uint DT_TOP = 0x00000000;
    public const uint DT_LEFT = 0x00000000;
    public const uint DT_CENTER = 0x00000001;
    public const uint DT_RIGHT = 0x00000002;
    public const uint DT_VCENTER = 0x00000004;
    public const uint DT_BOTTOM = 0x00000008;
    public const uint DT_SINGLELINE = 0x00000020;
    public const uint DT_NOPREFIX = 0x00000800;
    public const uint DT_RTLREADING = 0x00020000;

    public const uint ULW_COLORKEY = 0x00000001;
    public const uint ULW_ALPHA = 0x00000002;
    public const uint ULW_OPAQUE = 0x00000004;

    public const byte ANTIALIASED_QUALITY = 4;
    public const byte CLEARTYPE_QUALITY = 5;

    public const uint DIB_RGB_COLORS = 0;

    public const uint DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    public const uint DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const uint DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const uint DWMWA_SYSTEMBACKDROP_TYPE = 38;

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, nint lpvBits);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint hdc);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint SelectObject(nint hdc, nint hgdiobj);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint hObject);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint CreateDIBSection(
        nint hdc,
        in BITMAPINFO pbmi,
        uint usage,
        out nint ppvBits,
        nint hSection,
        uint offset);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static partial nint CreatePen(int fnPenStyle, int nWidth, uint color);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool BitBlt(
        nint hdc,
        int x,
        int y,
        int cx,
        int cy,
        nint hdcSrc,
        int x1,
        int y1,
        uint rop);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    public static unsafe partial nint CreateFontIndirectW(in LOGFONTW lplf);

    [LibraryImport("gdi32.dll")]
    public static partial int SetBkMode(nint hdc, int mode);

    [LibraryImport("gdi32.dll")]
    public static partial uint SetTextColor(nint hdc, uint color);

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial int DrawTextW(
        nint hdc,
        string lpchText,
        int cchText,
        ref RECT lprc,
        uint format);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Polyline(nint hdc, [In] POINT[] apt, int cpt);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Polygon(nint hdc, [In] POINT[] apt, int cpt);

    [LibraryImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool RoundRect(nint hdc, int left, int top, int right, int bottom, int width, int height);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial int FillRect(nint hdc, in RECT lprc, nint hbr);

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial int FrameRect(nint hdc, in RECT lprc, nint hbr);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UpdateLayeredWindow(
        nint hWnd,
        nint hdcDst,
        in POINT pptDst,
        in SIZE psize,
        nint hdcSrc,
        in POINT pptSrc,
        uint crKey,
        in BLENDFUNCTION pblend,
        uint dwFlags);

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmSetWindowAttribute(
        nint hwnd,
        uint dwAttribute,
        in int pvAttribute,
        uint cbAttribute);
}
