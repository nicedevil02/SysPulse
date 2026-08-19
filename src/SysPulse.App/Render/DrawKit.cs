using SysPulse.App.Native;
using SysPulse.Core.I18n;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Render;

/// <summary>
/// 2026 Advanced GDI Vector Graphics and Typography Drawing Engine.
/// Provides pixel-perfect radial donut rings, multi-series spline charts, and glass cards.
/// </summary>
public static class DrawKit
{
    /// <summary>
    /// Draws a filled rounded rectangle directly into a 32-bit BGRA pixel buffer.
    /// </summary>
    public static unsafe void FillRoundedRect(
        uint* buffer,
        int bufferWidth,
        int bufferHeight,
        int x,
        int y,
        int width,
        int height,
        int radius,
        uint bgraColor)
    {
        if (buffer == null || width <= 0 || height <= 0) return;

        int r = Math.Min(radius, Math.Min(width, height) / 2);
        int r2 = r * r;

        byte fillA = (byte)((bgraColor >> 24) & 0xFF);
        uint fillRgb = bgraColor & 0x00FFFFFF;

        int x0 = Math.Max(0, x);
        int y0 = Math.Max(0, y);
        int x1 = Math.Min(bufferWidth, x + width);
        int y1 = Math.Min(bufferHeight, y + height);

        for (int py = y0; py < y1; py++)
        {
            int dy = 0;
            if (py < y + r) dy = (y + r) - py;
            else if (py >= y + height - r) dy = py - (y + height - r - 1);

            int dy2 = dy * dy;

            for (int px = x0; px < x1; px++)
            {
                int dx = 0;
                if (px < x + r) dx = (x + r) - px;
                else if (px >= x + width - r) dx = px - (x + width - r - 1);

                int dist2 = dx * dx + dy2;

                if (dist2 <= r2)
                {
                    buffer[py * bufferWidth + px] = bgraColor;
                }
                else if (dist2 <= (r + 1) * (r + 1))
                {
                    double dist = Math.Sqrt(dist2);
                    double alphaFactor = Math.Clamp(1.0 - (dist - r), 0.0, 1.0);
                    byte cornerA = (byte)(fillA * alphaFactor);
                    buffer[py * bufferWidth + px] = fillRgb | ((uint)cornerA << 24);
                }
            }
        }
    }

    /// <summary>
    /// Renders text with GDI DrawTextW, culture-aware RTL shaping, and font caching.
    /// </summary>
    public static void DrawGdiText(
        nint hdc,
        string text,
        RECT rect,
        int fontSize,
        uint colorRef,
        int fontWeight = 400,
        uint alignment = Win32Gdi.DT_LEFT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE)
    {
        if (string.IsNullOrEmpty(text)) return;

        nint font = FontCache.GetFont(-fontSize, fontWeight);
        nint oldFont = Win32Gdi.SelectObject(hdc, font);

        Win32Gdi.SetBkMode(hdc, Win32Gdi.TRANSPARENT);
        Win32Gdi.SetTextColor(hdc, colorRef);

        uint format = alignment | Win32Gdi.DT_NOPREFIX;
        if (Strings.IsRtl)
        {
            format |= Win32Gdi.DT_RTLREADING;
        }

        var r = rect;
        Win32Gdi.DrawTextW(hdc, text, text.Length, ref r, format);

        Win32Gdi.SelectObject(hdc, oldFont);
    }

    /// <summary>
    /// Draws a modern elevated glass card with 1px border.
    /// </summary>
    public static void DrawCard(nint hdc, RECT rect, uint bg = Theme.ColorCard, uint border = Theme.ColorCardBorder)
    {
        nint bgBrush = Win32Gdi.CreateSolidBrush(bg);
        Win32Gdi.FillRect(hdc, in rect, bgBrush);
        Win32Gdi.DeleteObject(bgBrush);

        nint borderBrush = Win32Gdi.CreateSolidBrush(border);
        Win32Gdi.FrameRect(hdc, in rect, borderBrush);
        Win32Gdi.DeleteObject(borderBrush);
    }

    /// <summary>
    /// Draws a sleek, thick horizontal progress bar capsule.
    /// </summary>
    public static void DrawProgressBar(nint hdc, RECT rect, double percent, uint fillColor)
    {
        nint trackBrush = Win32Gdi.CreateSolidBrush(Theme.ColorProgressBg);
        Win32Gdi.FillRect(hdc, in rect, trackBrush);
        Win32Gdi.DeleteObject(trackBrush);

        int filledWidth = (int)Math.Round(Math.Clamp(percent, 0.0, 100.0) / 100.0 * rect.Width);
        if (filledWidth > 0)
        {
            var fillRect = new RECT(rect.left, rect.top, rect.left + filledWidth, rect.bottom);
            nint fillBrush = Win32Gdi.CreateSolidBrush(fillColor);
            Win32Gdi.FillRect(hdc, in fillRect, fillBrush);
            Win32Gdi.DeleteObject(fillBrush);
        }
    }

    /// <summary>
    /// Draws a modern 2026 Radial / Donut Ring Gauge with progress arc, inner glyph, and value.
    /// </summary>
    public static void DrawRadialGauge(
        nint hdc,
        RECT bounds,
        string label,
        double percent,
        string subLabel,
        uint accentColor,
        string iconGlyph = "●")
    {
        DrawCard(hdc, bounds);

        int cx = bounds.left + bounds.Width - 46;
        int cy = bounds.top + bounds.Height / 2;
        int outerR = 30;
        int innerR = 23;

        // Draw track ring
        DrawRingArc(hdc, cx, cy, innerR, outerR, 0, 360, Theme.ColorProgressBg);

        // Draw active colored progress arc
        double clampedPercent = Math.Clamp(percent, 0.0, 100.0);
        int sweepAngle = (int)Math.Round(clampedPercent / 100.0 * 360.0);
        if (sweepAngle > 0)
        {
            DrawRingArc(hdc, cx, cy, innerR, outerR, -90, sweepAngle, accentColor);
        }

        // Center Icon inside ring
        var iconRect = new RECT(cx - 12, cy - 12, cx + 12, cy + 12);
        DrawGdiText(hdc, iconGlyph, iconRect, 10, accentColor, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        // Text Section on the left of the ring
        int textRight = cx - outerR - 10;
        int textLeft = bounds.left + 14;

        DrawGdiText(hdc, label, new RECT(textLeft, bounds.top + 10, textRight, bounds.top + 28), 10, Theme.ColorTextSecondary, 600);

        string valStr = $"{Math.Round(clampedPercent)}%";
        DrawGdiText(hdc, valStr, new RECT(textLeft, bounds.top + 28, textRight, bounds.top + 54), 18, Theme.ColorTextPrimary, 800);

        if (!string.IsNullOrEmpty(subLabel))
        {
            DrawGdiText(hdc, subLabel, new RECT(textLeft, bounds.top + 54, textRight, bounds.top + 72), 9, Theme.ColorTextMuted, 500);
        }
    }

    private static void DrawRingArc(nint hdc, int cx, int cy, int innerR, int outerR, int startAngleDeg, int sweepAngleDeg, uint color)
    {
        if (sweepAngleDeg <= 0) return;

        nint brush = Win32Gdi.CreateSolidBrush(color);
        nint oldBrush = Win32Gdi.SelectObject(hdc, brush);

        int steps = Math.Max(4, sweepAngleDeg / 8);
        double angleStep = (double)sweepAngleDeg / steps;

        for (int i = 0; i < steps; i++)
        {
            double a1 = (startAngleDeg + i * angleStep) * Math.PI / 180.0;
            double a2 = (startAngleDeg + (i + 1) * angleStep) * Math.PI / 180.0;

            var pts = new POINT[4];
            pts[0] = new POINT(cx + (int)(Math.Cos(a1) * innerR), cy + (int)(Math.Sin(a1) * innerR));
            pts[1] = new POINT(cx + (int)(Math.Cos(a1) * outerR), cy + (int)(Math.Sin(a1) * outerR));
            pts[2] = new POINT(cx + (int)(Math.Cos(a2) * outerR), cy + (int)(Math.Sin(a2) * outerR));
            pts[3] = new POINT(cx + (int)(Math.Cos(a2) * innerR), cy + (int)(Math.Sin(a2) * innerR));

            Win32Gdi.Polygon(hdc, pts, 4);
        }

        Win32Gdi.SelectObject(hdc, oldBrush);
        Win32Gdi.DeleteObject(brush);
    }

    /// <summary>
    /// Renders a Live Multi-Series Line Chart with 4 series (CPU, RAM, GPU, Disk).
    /// </summary>
    public static void DrawMultiSeriesChart(
        nint hdc,
        RECT bounds,
        RingBuffer<double> cpuHistory,
        RingBuffer<double> ramHistory,
        RingBuffer<double> gpuHistory,
        RingBuffer<double> diskHistory)
    {
        DrawCard(hdc, bounds);

        DrawGdiText(hdc, "نمودار لحظه‌ای منابع", new RECT(bounds.left + 14, bounds.top + 10, bounds.right - 14, bounds.top + 28), 11, Theme.ColorTextPrimary, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        int legY = bounds.top + 34;
        DrawGdiText(hdc, "● دیسک", new RECT(bounds.right - 70, legY, bounds.right - 14, legY + 16), 9, Theme.ColorNeonAmber, 600);
        DrawGdiText(hdc, "● GPU", new RECT(bounds.right - 130, legY, bounds.right - 75, legY + 16), 9, Theme.ColorNeonGreen, 600);
        DrawGdiText(hdc, "● حافظه", new RECT(bounds.right - 190, legY, bounds.right - 135, legY + 16), 9, Theme.ColorAccentPurple, 600);
        DrawGdiText(hdc, "● CPU", new RECT(bounds.right - 250, legY, bounds.right - 195, legY + 16), 9, Theme.ColorAccentCyan, 600);

        int graphLeft = bounds.left + 40;
        int graphRight = bounds.right - 20;
        int graphTop = bounds.top + 60;
        int graphBottom = bounds.bottom - 20;
        int graphW = graphRight - graphLeft;
        int graphH = graphBottom - graphTop;

        if (graphW <= 10 || graphH <= 10) return;

        DrawGridLine(hdc, graphLeft, graphRight, graphTop, "100%");
        DrawGridLine(hdc, graphLeft, graphRight, graphTop + graphH / 2, "50%");
        DrawGridLine(hdc, graphLeft, graphRight, graphBottom, "0%");

        DrawSeriesLine(hdc, cpuHistory, graphLeft, graphTop, graphW, graphH, Theme.ColorAccentCyan);
        DrawSeriesLine(hdc, ramHistory, graphLeft, graphTop, graphW, graphH, Theme.ColorAccentPurple);
        DrawSeriesLine(hdc, gpuHistory, graphLeft, graphTop, graphW, graphH, Theme.ColorNeonGreen);
        DrawSeriesLine(hdc, diskHistory, graphLeft, graphTop, graphW, graphH, Theme.ColorNeonAmber);
    }

    private static void DrawGridLine(nint hdc, int left, int right, int y, string label)
    {
        var lineRect = new RECT(left, y, right, y + 1);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorCardBorder);
        Win32Gdi.FillRect(hdc, in lineRect, brush);
        Win32Gdi.DeleteObject(brush);

        DrawGdiText(hdc, label, new RECT(left - 36, y - 8, left - 4, y + 8), 8, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private static void DrawSeriesLine(nint hdc, RingBuffer<double> history, int left, int top, int width, int height, uint color)
    {
        int count = history.Count;
        if (count < 2) return;

        var points = new POINT[count];
        for (int i = 0; i < count; i++)
        {
            double val = Math.Clamp(history[i], 0.0, 100.0);
            int px = left + (int)((double)i / (count - 1) * width);
            int py = top + height - (int)(val / 100.0 * height);
            points[i] = new POINT(px, py);
        }

        nint pen = Win32Gdi.CreateSolidBrush(color);
        Win32Gdi.Polyline(hdc, points, count);
        Win32Gdi.DeleteObject(pen);
    }

    /// <summary>
    /// Draws a modern Checkbox.
    /// </summary>
    public static void DrawCheckbox(nint hdc, RECT rect, bool isChecked)
    {
        uint bg = isChecked ? Theme.ColorAccentCyan : Theme.ColorPillBg;
        uint border = isChecked ? Theme.ColorAccentCyan : Theme.ColorCardBorder;

        nint bgBrush = Win32Gdi.CreateSolidBrush(bg);
        Win32Gdi.FillRect(hdc, in rect, bgBrush);
        Win32Gdi.DeleteObject(bgBrush);

        nint borderBrush = Win32Gdi.CreateSolidBrush(border);
        Win32Gdi.FrameRect(hdc, in rect, borderBrush);
        Win32Gdi.DeleteObject(borderBrush);

        if (isChecked)
        {
            DrawGdiText(hdc, "✓", rect, 11, Theme.ColorBackground, 900, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        }
    }

    /// <summary>
    /// Draws a modern Search Box.
    /// </summary>
    public static void DrawSearchBox(nint hdc, RECT rect, string query, string placeholder)
    {
        nint bgBrush = Win32Gdi.CreateSolidBrush(Theme.ColorSearchBg);
        Win32Gdi.FillRect(hdc, in rect, bgBrush);
        Win32Gdi.DeleteObject(bgBrush);

        nint borderBrush = Win32Gdi.CreateSolidBrush(Theme.ColorCardBorder);
        Win32Gdi.FrameRect(hdc, in rect, borderBrush);
        Win32Gdi.DeleteObject(borderBrush);

        DrawGdiText(hdc, "🔍", new RECT(rect.right - 28, rect.top, rect.right - 8, rect.bottom), 10, Theme.ColorTextSecondary, 400, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        string text = string.IsNullOrEmpty(query) ? placeholder : query;
        uint textColor = string.IsNullOrEmpty(query) ? Theme.ColorTextMuted : Theme.ColorTextPrimary;

        var textRect = new RECT(rect.left + 12, rect.top, rect.right - 32, rect.bottom);
        DrawGdiText(hdc, text, textRect, 11, textColor, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    /// <summary>
    /// Draws a modern Pill Button.
    /// </summary>
    public static void DrawPillButton(nint hdc, RECT rect, string text, bool isPrimary, uint accentColor = Theme.ColorPillBg, int fontSize = 11)
    {
        uint bg = isPrimary ? Theme.ColorPillBg : Theme.ColorCard;
        uint fg = isPrimary ? Theme.ColorTextPrimary : Theme.ColorTextSecondary;

        nint brush = Win32Gdi.CreateSolidBrush(bg);
        Win32Gdi.FillRect(hdc, in rect, brush);
        Win32Gdi.DeleteObject(brush);

        nint borderBrush = Win32Gdi.CreateSolidBrush(Theme.ColorCardBorder);
        Win32Gdi.FrameRect(hdc, in rect, borderBrush);
        Win32Gdi.DeleteObject(borderBrush);

        DrawGdiText(hdc, text, rect, fontSize, fg, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }
}
