using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.Core.Format;

namespace SysPulse.App.Ui;

/// <summary>
/// High-efficiency dynamic GDI icon generator for Windows System Tray.
/// Renders crisp metric numerals and non-color indicator bars with zero resource leaks.
/// </summary>
public static class TrayIconRenderer
{
    public static unsafe nint CreateMetricIcon(int value, string label, MetricSeverity severity, int iconSize = 16)
    {
        nint hdcScreen = Win32.GetDC(0);
        nint hdcColor = Win32Gdi.CreateCompatibleDC(hdcScreen);
        nint hdcMask = Win32Gdi.CreateCompatibleDC(hdcScreen);

        nint hbmColor = 0;

        try
        {
            var bmi = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = (uint)sizeof(BITMAPINFOHEADER),
                    biWidth = iconSize,
                    biHeight = -iconSize, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BITMAPINFOHEADER.BI_RGB
                }
            };

            hbmColor = Win32Gdi.CreateDIBSection(hdcScreen, in bmi, Win32Gdi.DIB_RGB_COLORS, out nint pBits, 0, 0);

            // Create 1-bit monochrome mask bitmap
            nint hMaskBitmap = Win32Gdi.CreateBitmap(iconSize, iconSize, 1, 1, 0);

            nint oldColorBmp = Win32Gdi.SelectObject(hdcColor, hbmColor);
            nint oldMaskBmp = Win32Gdi.SelectObject(hdcMask, hMaskBitmap);

            // Fill color background with dark tint
            var rc = new RECT(0, 0, iconSize, iconSize);
            nint bgBrush = Win32Gdi.CreateSolidBrush(Theme.ColorRefBackground);
            Win32Gdi.FillRect(hdcColor, in rc, bgBrush);
            Win32Gdi.DeleteObject(bgBrush);

            // Draw text numeral
            int fontSize = iconSize >= 24 ? 14 : 10;
            nint font = FontCache.GetFont(-fontSize, 700);
            nint oldFont = Win32Gdi.SelectObject(hdcColor, font);

            Win32Gdi.SetBkMode(hdcColor, Win32Gdi.TRANSPARENT);

            uint textColor = severity switch
            {
                MetricSeverity.Critical => Theme.ColorRefCritical,
                MetricSeverity.Warning => Theme.ColorRefWarning,
                _ => Theme.ColorRefTextPrimary
            };
            Win32Gdi.SetTextColor(hdcColor, textColor);

            string text = Math.Clamp(value, 0, 99).ToString();
            var textRect = new RECT(0, 0, iconSize, iconSize - 3);
            Win32Gdi.DrawTextW(hdcColor, text, text.Length, ref textRect,
                Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE | Win32Gdi.DT_NOPREFIX);

            // Draw indicator bar at bottom (non-color accessibility + color bucket)
            int barHeight = 2;
            int barY = iconSize - barHeight;
            int barWidth = (int)Math.Round((double)value / 100.0 * iconSize);
            barWidth = Math.Clamp(barWidth, 2, iconSize);

            var barRect = new RECT(0, barY, barWidth, iconSize);
            nint barBrush = Win32Gdi.CreateSolidBrush(textColor);
            Win32Gdi.FillRect(hdcColor, in barRect, barBrush);
            Win32Gdi.DeleteObject(barBrush);

            // Mask setup: fill with 0s (opaque)
            nint maskBrush = Win32Gdi.CreateSolidBrush(0x00000000);
            Win32Gdi.FillRect(hdcMask, in rc, maskBrush);
            Win32Gdi.DeleteObject(maskBrush);

            Win32Gdi.SelectObject(hdcColor, oldFont);
            Win32Gdi.SelectObject(hdcColor, oldColorBmp);
            Win32Gdi.SelectObject(hdcMask, oldMaskBmp);

            var iconInfo = new ICONINFO
            {
                fIcon = 1,
                xHotspot = 0,
                yHotspot = 0,
                hbmMask = hMaskBitmap,
                hbmColor = hbmColor
            };

            nint hIcon = Win32Shell.CreateIconIndirect(in iconInfo);

            // Immediately delete bitmaps per strict leak-prevention protocol
            Win32Gdi.DeleteObject(hbmColor);
            Win32Gdi.DeleteObject(hMaskBitmap);

            return hIcon;
        }
        finally
        {
            Win32Gdi.DeleteDC(hdcColor);
            Win32Gdi.DeleteDC(hdcMask);
            Win32.ReleaseDC(0, hdcScreen);
        }
    }
}
