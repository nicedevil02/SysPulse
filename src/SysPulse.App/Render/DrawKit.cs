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
        if (rect.Width <= 0 || rect.Height <= 0) return;

        int radius = Math.Min(18, Math.Min(rect.Width, rect.Height) / 2);
        nint brush = Win32Gdi.CreateSolidBrush(bg);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius, radius);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);

        // A subtle inner highlight creates the layered/glass edge without a heavy frame.
        var inner = new RECT(rect.left + 1, rect.top + 1, rect.right - 1, rect.bottom - 1);
        nint borderBrush = Win32Gdi.CreateSolidBrush(border);
        nint oldBorder = Win32Gdi.SelectObject(hdc, borderBrush);
        Win32Gdi.RoundRect(hdc, inner.left, inner.top, inner.right, inner.bottom, Math.Max(10, radius - 1), Math.Max(10, radius - 1));
        Win32Gdi.SelectObject(hdc, oldBorder);
        Win32Gdi.DeleteObject(borderBrush);

        var innerFill = new RECT(rect.left + 2, rect.top + 2, rect.right - 2, rect.bottom - 2);
        nint fillBrush = Win32Gdi.CreateSolidBrush(bg);
        nint oldFill = Win32Gdi.SelectObject(hdc, fillBrush);
        Win32Gdi.RoundRect(hdc, innerFill.left, innerFill.top, innerFill.right, innerFill.bottom, Math.Max(8, radius - 2), Math.Max(8, radius - 2));
        Win32Gdi.SelectObject(hdc, oldFill);
        Win32Gdi.DeleteObject(fillBrush);
    }


    public static void DrawOutlineCard(nint hdc, RECT rect, uint bg = Theme.ColorCard, uint border = Theme.ColorCardBorder)
    {
        DrawCard(hdc, rect, bg, border);
        var shine = new RECT(rect.left + 18, rect.top + 2, rect.right - 18, rect.top + 3);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorGlassBorder);
        Win32Gdi.FillRect(hdc, in shine, brush);
        Win32Gdi.DeleteObject(brush);
    }

    public static void DrawMetricChip(nint hdc, RECT rect, string label, string value, uint accent)
    {
        DrawCard(hdc, rect, Theme.ColorCardRaised, Theme.ColorCardBorder);
        DrawDot(hdc, rect.right - 24, rect.top + 22, 4, accent);
        DrawGdiText(hdc, label, new RECT(rect.left + 14, rect.top + 12, rect.right - 38, rect.top + 32), 8, Theme.ColorTextMuted, 650,
            Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawGdiText(hdc, value, new RECT(rect.left + 14, rect.top + 32, rect.right - 18, rect.bottom - 10), 13, Theme.ColorTextPrimary, 800,
            Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    public static void DrawDivider(nint hdc, int left, int right, int y)
    {
        var line = new RECT(left, y, right, y + 1);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorDivider);
        Win32Gdi.FillRect(hdc, in line, brush);
        Win32Gdi.DeleteObject(brush);
    }

    public static void DrawDot(nint hdc, int cx, int cy, int radius, uint color)
    {
        var rect = new RECT(cx - radius, cy - radius, cx + radius, cy + radius);
        nint brush = Win32Gdi.CreateSolidBrush(color);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius * 2, radius * 2);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);
    }

    public static void DrawCardHeader(nint hdc, RECT bounds, string title, string subtitle, string badge = "")
    {
        DrawGdiText(hdc, title,
            new RECT(bounds.left + 20, bounds.top + 14, bounds.right - 20, bounds.top + 40),
            16, Theme.ColorTextPrimary, 750, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            DrawGdiText(hdc, subtitle,
                new RECT(bounds.left + 20, bounds.top + 40, bounds.right - 20, bounds.top + 60),
                9, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        }
        if (!string.IsNullOrWhiteSpace(badge))
        {
            var badgeRect = new RECT(bounds.left + 20, bounds.top + 18, bounds.left + 122, bounds.top + 44);
            DrawPillButton(hdc, badgeRect, badge, true, Theme.ColorPillBg, 9);
        }
    }

    public static void DrawRadialGauge(
        nint hdc,
        RECT bounds,
        string label,
        double percent,
        string subLabel,
        uint accentColor,
        string iconGlyph = "●")
    {
        DrawCard(hdc, bounds, Theme.ColorCardRaised, Theme.ColorCardBorder);

        int cx = bounds.left + bounds.Width - 52;
        int cy = bounds.top + bounds.Height / 2;
        int outerR = Math.Min(31, bounds.Height / 2 - 10);
        int innerR = outerR - 6;

        DrawRingArc(hdc, cx, cy, innerR, outerR, 0, 360, Theme.ColorProgressBg);
        double clamped = Math.Clamp(percent, 0, 100);
        int sweep = (int)Math.Round(clamped * 3.6);
        if (sweep > 0) DrawRingArc(hdc, cx, cy, innerR, outerR, -90, sweep, accentColor);

        DrawGdiText(hdc, iconGlyph, new RECT(cx - 12, cy - 11, cx + 12, cy + 11), 9,
            accentColor, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        int textRight = cx - outerR - 12;
        DrawGdiText(hdc, label, new RECT(bounds.left + 16, bounds.top + 13, textRight, bounds.top + 34), 9,
            Theme.ColorTextSecondary, 650, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawGdiText(hdc, $"{Math.Round(clamped):0}%", new RECT(bounds.left + 16, bounds.top + 31, textRight, bounds.top + 61), 19,
            Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        if (!string.IsNullOrEmpty(subLabel))
        {
            DrawGdiText(hdc, subLabel, new RECT(bounds.left + 16, bounds.top + 58, textRight, bounds.bottom - 10), 8,
                Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        }
    }

    private static void DrawRingArc(nint hdc, int cx, int cy, int innerR, int outerR, int startAngleDeg, int sweepAngleDeg, uint color)
    {
        if (sweepAngleDeg <= 0) return;
        nint brush = Win32Gdi.CreateSolidBrush(color);
        nint oldBrush = Win32Gdi.SelectObject(hdc, brush);
        int steps = Math.Max(6, sweepAngleDeg / 6);
        double step = (double)sweepAngleDeg / steps;
        for (int i = 0; i < steps; i++)
        {
            double a1 = (startAngleDeg + i * step) * Math.PI / 180.0;
            double a2 = (startAngleDeg + (i + 1) * step) * Math.PI / 180.0;
            var pts = new POINT[4]
            {
                new(cx + (int)(Math.Cos(a1) * innerR), cy + (int)(Math.Sin(a1) * innerR)),
                new(cx + (int)(Math.Cos(a1) * outerR), cy + (int)(Math.Sin(a1) * outerR)),
                new(cx + (int)(Math.Cos(a2) * outerR), cy + (int)(Math.Sin(a2) * outerR)),
                new(cx + (int)(Math.Cos(a2) * innerR), cy + (int)(Math.Sin(a2) * innerR))
            };
            Win32Gdi.Polygon(hdc, pts, 4);
        }
        Win32Gdi.SelectObject(hdc, oldBrush);
        Win32Gdi.DeleteObject(brush);
    }

    public static void DrawMultiSeriesChart(
        nint hdc,
        RECT bounds,
        RingBuffer<double> cpuHistory,
        RingBuffer<double> ramHistory,
        RingBuffer<double> gpuHistory,
        RingBuffer<double> diskHistory)
    {
        DrawCard(hdc, bounds, Theme.ColorCard, Theme.ColorCardBorder);

        DrawGdiText(hdc, "نمودار لحظه‌ای منابع", new RECT(bounds.left + 18, bounds.top + 14, bounds.right - 18, bounds.top + 38),
            12, Theme.ColorTextPrimary, 750, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        var range = new RECT(bounds.left + 16, bounds.top + 14, bounds.left + 112, bounds.top + 38);
        DrawPillButton(hdc, range, "یک دقیقه اخیر  ˅", false, Theme.ColorPillBg, 8);

        int legendY = bounds.top + 45;
        DrawGdiText(hdc, "● CPU", new RECT(bounds.right - 86, legendY, bounds.right - 18, legendY + 18), 8, Theme.ColorAccentCyan, 600);
        DrawGdiText(hdc, "● حافظه", new RECT(bounds.right - 160, legendY, bounds.right - 92, legendY + 18), 8, Theme.ColorAccentPurple, 600);
        DrawGdiText(hdc, "● GPU", new RECT(bounds.right - 228, legendY, bounds.right - 166, legendY + 18), 8, Theme.ColorNeonGreen, 600);
        DrawGdiText(hdc, "● دیسک", new RECT(bounds.right - 294, legendY, bounds.right - 234, legendY + 18), 8, Theme.ColorNeonAmber, 600);

        int graphLeft = bounds.left + 42;
        int graphRight = bounds.right - 18;
        int graphTop = bounds.top + 70;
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
        var line = new RECT(left, y, right, y + 1);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorDivider);
        Win32Gdi.FillRect(hdc, in line, brush);
        Win32Gdi.DeleteObject(brush);
        DrawGdiText(hdc, label, new RECT(left - 38, y - 8, left - 4, y + 8), 7, Theme.ColorTextDim, 500,
            Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private static void DrawSeriesLine(nint hdc, RingBuffer<double> history, int left, int top, int width, int height, uint color)
    {
        int count = history.Count;
        if (count < 2) return;
        var points = new POINT[count];
        for (int i = 0; i < count; i++)
        {
            double value = Math.Clamp(history[i], 0, 100);
            points[i] = new POINT(
                left + (int)((double)i / (count - 1) * width),
                top + height - (int)(value / 100.0 * height));
        }
        nint pen = Win32Gdi.CreatePen(0, 2, color);
        nint oldPen = Win32Gdi.SelectObject(hdc, pen);
        Win32Gdi.Polyline(hdc, points, count);
        Win32Gdi.SelectObject(hdc, oldPen);
        Win32Gdi.DeleteObject(pen);
    }

    /// <summary>
    /// Draws a modern Checkbox.
    /// </summary>
    public static void DrawCheckbox(nint hdc, RECT rect, bool isChecked)
    {
        int radius = Math.Min(6, Math.Min(rect.Width, rect.Height) / 2);
        uint bg = isChecked ? Theme.ColorAccentCyan : Theme.ColorPillBg;
        uint border = isChecked ? Theme.ColorAccentCyan : Theme.ColorCardBorder;
        nint brush = Win32Gdi.CreateSolidBrush(bg);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius * 2, radius * 2);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);
        if (!isChecked)
        {
            nint borderBrush = Win32Gdi.CreateSolidBrush(border);
            nint oldBorder = Win32Gdi.SelectObject(hdc, borderBrush);
            Win32Gdi.RoundRect(hdc, rect.left + 1, rect.top + 1, rect.right - 1, rect.bottom - 1, radius * 2, radius * 2);
            Win32Gdi.SelectObject(hdc, oldBorder);
            Win32Gdi.DeleteObject(borderBrush);
        }
        if (isChecked)
            DrawGdiText(hdc, "✓", rect, 9, Theme.ColorBackground, 900, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    /// <summary>
    /// Draws a modern Search Box.
    /// </summary>
    public static void DrawSearchBox(nint hdc, RECT rect, string query, string placeholder)
    {
        int radius = Math.Min(18, rect.Height / 2);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorSearchBg);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius * 2, radius * 2);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);

        DrawGdiText(hdc, "⌕", new RECT(rect.right - 42, rect.top, rect.right - 12, rect.bottom), 14,
            Theme.ColorTextMuted, 500, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        string text = string.IsNullOrWhiteSpace(query) ? placeholder : query;
        uint textColor = string.IsNullOrWhiteSpace(query) ? Theme.ColorTextMuted : Theme.ColorTextPrimary;
        DrawGdiText(hdc, text, new RECT(rect.left + 18, rect.top, rect.right - 48, rect.bottom), 9,
            textColor, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    /// <summary>
    /// Draws a modern Pill Button.
    /// </summary>
    public static void DrawPillButton(nint hdc, RECT rect, string text, bool isPrimary, uint accentColor = Theme.ColorPillBg, int fontSize = 11)
    {
        uint bg = isPrimary ? accentColor : Theme.ColorPillBg;
        nint brush = Win32Gdi.CreateSolidBrush(bg);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        int radius = Math.Min(12, rect.Height / 2);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius * 2, radius * 2);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);

        DrawGdiText(hdc, text, rect, fontSize, isPrimary ? Theme.ColorTextPrimary : Theme.ColorTextSecondary, 700,
            Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

}
