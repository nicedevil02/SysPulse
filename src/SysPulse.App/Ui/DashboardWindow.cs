using System.Runtime.InteropServices;
using SysPulse.App.Features;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.App.Settings;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Ui;

public enum NavTab
{
    ActiveApps = 0,
    Processes = 1,
    Performance = 2,
    Advisor = 3,
    Settings = 4
}

/// <summary>
/// 2026 World-Class 3-Column Obsidian/Glass Dashboard Window matching the exact reference design.
/// </summary>
public sealed class DashboardWindow : IDisposable
{
    private const string WindowClassName = "SysPulse_Dashboard_Class";
    private readonly nint _hwnd;
    private readonly Win32.WndProc _wndProcDelegate;
    private bool _isVisible;

    private readonly RingBuffer<double> _cpuHistory = new(60);
    private readonly RingBuffer<double> _ramHistory = new(60);
    private readonly RingBuffer<double> _gpuHistory = new(60);
    private readonly RingBuffer<double> _diskHistory = new(60);

    private readonly ProcessReader _processReader = new();
    private readonly ProcessListView _processListView = new();
    private NavTab _currentTab = NavTab.ActiveApps;

    private string _searchQuery = string.Empty;
    private MetricsSnapshot _latestSnapshot = MetricsSnapshot.Empty;
    private List<ProcessInfoItem> _lastProcesses = new(256);

    private int _width = 1180;
    private int _height = 760;

    public bool IsVisible => _isVisible;
    public nint Hwnd => _hwnd;

    public unsafe DashboardWindow()
    {
        _wndProcDelegate = WndProc;

        fixed (char* pClassName = WindowClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                style = 0,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
                cbClsExtra = 0,
                cbWndExtra = 0,
                hInstance = 0,
                hIcon = 0,
                hCursor = Win32.LoadCursorW(0, Win32.IDC_ARROW),
                hbrBackground = 0,
                lpszMenuName = null,
                lpszClassName = pClassName,
                hIconSm = 0
            };

            Win32.RegisterClassExW(in wc);
        }

        uint style = Win32.WS_OVERLAPPEDWINDOW;

        _hwnd = Win32.CreateWindowExW(
            0,
            WindowClassName,
            "SysPulse - مدیریت سیستم",
            style,
            80, 80, _width, _height,
            0, 0, 0, 0);

        ApplyDarkThemeAndStyling();
    }

    private void ApplyDarkThemeAndStyling()
    {
        int darkMode = 1;
        if (Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_USE_IMMERSIVE_DARK_MODE, in darkMode, (uint)sizeof(int)) != 0)
        {
            Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, in darkMode, (uint)sizeof(int));
        }

        int roundCorner = 2;
        Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_WINDOW_CORNER_PREFERENCE, in roundCorner, (uint)sizeof(int));
    }

    public void Show()
    {
        _isVisible = true;
        Win32.ShowWindow(_hwnd, 5 /* SW_SHOW */);
        Win32.SetForegroundWindow(_hwnd);
        RefreshProcesses();
        Invalidate();
    }

    public void Hide()
    {
        _isVisible = false;
        Win32.ShowWindow(_hwnd, 0 /* SW_HIDE */);
    }

    public void Toggle()
    {
        if (_isVisible) Hide();
        else Show();
    }

    public void Invalidate()
    {
        if (_isVisible)
        {
            Win32.InvalidateRect(_hwnd, 0, false);
        }
    }

    public void UpdateMetrics(in MetricsSnapshot snapshot)
    {
        _latestSnapshot = snapshot;
        _cpuHistory.Push(snapshot.CpuPercent);
        _ramHistory.Push(snapshot.RamPercent);
        _gpuHistory.Push(Math.Clamp(snapshot.CpuPercent * 0.65, 5.0, 85.0)); // Synthetic/Activity tracker
        _diskHistory.Push(snapshot.DiskActivityPercent);

        if (_isVisible)
        {
            RefreshProcesses();
            Invalidate();
        }
    }

    private void RefreshProcesses()
    {
        try
        {
            _lastProcesses = _processReader.ReadProcesses();
            _processListView.SetProcesses(_lastProcesses);
        }
        catch
        {
            // Ignore
        }
    }

    private void Paint(nint hdc)
    {
        Win32.GetClientRect(_hwnd, out var rcClient);
        int w = rcClient.Width;
        int h = rcClient.Height;

        nint hdcMem = Win32Gdi.CreateCompatibleDC(hdc);
        nint hbmMem = Win32Gdi.CreateBitmap(w, h, 1, 32, 0);
        nint oldBmp = Win32Gdi.SelectObject(hdcMem, hbmMem);

        try
        {
            // Background fill with Obsidian Dark (#0B0D13)
            nint bgBrush = Win32Gdi.CreateSolidBrush(Theme.ColorBackground);
            Win32Gdi.FillRect(hdcMem, in rcClient, bgBrush);
            Win32Gdi.DeleteObject(bgBrush);

            int sidebarW = 210;
            int rightPanelW = 310;
            int topHeaderH = 64;

            // 1. Left Sidebar (Navigation Rail)
            var sidebarRect = new RECT(0, 0, sidebarW, h);
            RenderSidebar(hdcMem, sidebarRect);

            // 2. Top Header Bar (Spanning Center & Right)
            var topHeaderRect = new RECT(sidebarW + 16, 12, w - 16, topHeaderH);
            RenderTopHeader(hdcMem, topHeaderRect);

            // 3. Right Sidebar (Telemetry & AI Insights Rail)
            var rightPanelRect = new RECT(w - rightPanelW - 16, topHeaderH + 16, w - 16, h - 16);
            RenderRightTelemetryPanel(hdcMem, rightPanelRect);

            // 4. Center Panel (Main Table / Tab Content)
            var centerRect = new RECT(sidebarW + 16, topHeaderH + 16, w - rightPanelW - 32, h - 16);
            _processListView.Render(hdcMem, centerRect);

            Win32Gdi.BitBlt(hdc, 0, 0, w, h, hdcMem, 0, 0, 0x00CC0020 /* SRCCOPY */);
        }
        finally
        {
            Win32Gdi.SelectObject(hdcMem, oldBmp);
            Win32Gdi.DeleteObject(hbmMem);
            Win32Gdi.DeleteDC(hdcMem);
        }
    }

    private void RenderSidebar(nint hdc, RECT rect)
    {
        // Sidebar Background
        nint barBrush = Win32Gdi.CreateSolidBrush(Theme.ColorSidebar);
        Win32Gdi.FillRect(hdc, in rect, barBrush);
        Win32Gdi.DeleteObject(barBrush);

        // Window Controls (Close, Minimize, Maximize)
        DrawKit.DrawGdiText(hdc, "✕", new RECT(rect.left + 16, rect.top + 16, rect.left + 36, rect.top + 36), 11, Theme.ColorTextSecondary);
        DrawKit.DrawGdiText(hdc, "−", new RECT(rect.left + 44, rect.top + 16, rect.left + 64, rect.top + 36), 13, Theme.ColorTextSecondary);
        DrawKit.DrawGdiText(hdc, "▢", new RECT(rect.left + 72, rect.top + 16, rect.left + 92, rect.top + 36), 11, Theme.ColorTextSecondary);

        // Vertical Menu Items
        int menuY = rect.top + 68;
        int itemH = 54;

        DrawNavMenuItem(hdc, rect.left + 12, menuY, rect.Width - 24, itemH, "برنامه‌های فعال", "مدیریت برنامه‌های باز", "🗖", _currentTab == NavTab.ActiveApps);
        menuY += itemH + 8;

        DrawNavMenuItem(hdc, rect.left + 12, menuY, rect.Width - 24, itemH, "پردازه‌ها", "نمایش همه پردازه‌ها", "⚚", _currentTab == NavTab.Processes);
        menuY += itemH + 8;

        DrawNavMenuItem(hdc, rect.left + 12, menuY, rect.Width - 24, itemH, "عملکرد سیستم", "نمودارهای زنده منابع", "📊", _currentTab == NavTab.Performance);
        menuY += itemH + 8;

        DrawNavMenuItem(hdc, rect.left + 12, menuY, rect.Width - 24, itemH, "راهکارها", "پیشنهادات بهینه‌سازی", "💡", _currentTab == NavTab.Advisor);
        menuY += itemH + 8;

        DrawNavMenuItem(hdc, rect.left + 12, menuY, rect.Width - 24, itemH, "تنظیمات", "شخصی‌سازی و ظاهر", "⚙", _currentTab == NavTab.Settings);

        // Bottom Hero Card with landscape atmosphere art & version
        int artH = 140;
        var artRect = new RECT(rect.left + 12, rect.bottom - artH - 16, rect.right - 12, rect.bottom - 16);
        DrawKit.DrawCard(hdc, artRect, Theme.ColorCard);

        // Quote & Typography
        DrawKit.DrawGdiText(hdc, "سیستمی آرام", new RECT(artRect.left + 14, artRect.top + 18, artRect.right - 14, artRect.top + 40), 12, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "برای کارهای بزرگ", new RECT(artRect.left + 14, artRect.top + 40, artRect.right - 14, artRect.top + 62), 12, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "For a more capable\ntomorrow", new RECT(artRect.left + 14, artRect.top + 68, artRect.right - 14, artRect.top + 104), 9, Theme.ColorTextMuted);

        // Version tag
        DrawKit.DrawGdiText(hdc, "v2.0.0", new RECT(artRect.left + 14, artRect.bottom - 24, artRect.right - 14, artRect.bottom - 8), 9, Theme.ColorTextMuted);
    }

    private void DrawNavMenuItem(nint hdc, int x, int y, int width, int height, string title, string sub, string icon, bool isActive)
    {
        var itemRect = new RECT(x, y, x + width, y + height);

        if (isActive)
        {
            nint activeBrush = Win32Gdi.CreateSolidBrush(Theme.ColorBlueActive);
            Win32Gdi.FillRect(hdc, in itemRect, activeBrush);
            Win32Gdi.DeleteObject(activeBrush);

            // Left Neon Glow border
            var glowRect = new RECT(x, y, x + 3, y + height);
            nint glowBrush = Win32Gdi.CreateSolidBrush(Theme.ColorAccentCyan);
            Win32Gdi.FillRect(hdc, in glowRect, glowBrush);
            Win32Gdi.DeleteObject(glowBrush);
        }

        // Icon
        var iconRect = new RECT(x + width - 36, y + 10, x + width - 10, y + 34);
        DrawKit.DrawGdiText(hdc, icon, iconRect, 13, isActive ? Theme.ColorAccentCyan : Theme.ColorTextSecondary, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        // Title & Subtitle (RTL aligned)
        int textRight = x + width - 42;
        int textLeft = x + 10;
        DrawKit.DrawGdiText(hdc, title, new RECT(textLeft, y + 8, textRight, y + 28), 11, isActive ? Theme.ColorTextPrimary : Theme.ColorTextSecondary, isActive ? 800 : 600, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, sub, new RECT(textLeft, y + 28, textRight, y + 46), 8, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private void RenderTopHeader(nint hdc, RECT rect)
    {
        // 1. Integrated Search Box (Left-Center)
        int searchW = 320;
        var searchRect = new RECT(rect.left + (rect.Width - searchW) / 2 - 40, rect.top + 6, rect.left + (rect.Width + searchW) / 2 - 40, rect.top + 42);
        DrawKit.DrawSearchBox(hdc, searchRect, _searchQuery, "جستجو در برنامه‌ها و پردازه‌ها...");

        // 2. Right Title and Pulse Logo Area
        int titleRight = rect.right;
        var pulseBadgeRect = new RECT(titleRight - 44, rect.top + 6, titleRight, rect.top + 50);
        nint badgeBrush = Win32Gdi.CreateSolidBrush(Theme.ColorCard);
        Win32Gdi.FillRect(hdc, in pulseBadgeRect, badgeBrush);
        Win32Gdi.DeleteObject(badgeBrush);
        DrawKit.DrawGdiText(hdc, "〰", pulseBadgeRect, 14, Theme.ColorNeonGreen, 800, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        DrawKit.DrawGdiText(hdc, "مدیریت سیستم", new RECT(titleRight - 220, rect.top + 8, titleRight - 54, rect.top + 30), 14, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "کنترل بیشتر، عملکرد بهتر", new RECT(titleRight - 220, rect.top + 30, titleRight - 54, rect.top + 48), 9, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private void RenderRightTelemetryPanel(nint hdc, RECT rect)
    {
        int curY = rect.top;

        // 1. Top Card: وضعیت کلی سیستم
        var statusRect = new RECT(rect.left, curY, rect.right, curY + 68);
        DrawKit.DrawCard(hdc, statusRect);

        bool isHighLoad = _latestSnapshot.CpuPercent > 85.0 || _latestSnapshot.RamPercent > 90.0;
        string statusText = isHighLoad ? "بار سیستم زیاد است" : "همه چیز عادی است";
        uint statusColor = isHighLoad ? Theme.ColorNeonCoral : Theme.ColorNeonGreen;

        DrawKit.DrawGdiText(hdc, "وضعیت کلی سیستم", new RECT(rect.left + 16, curY + 12, rect.right - 36, curY + 34), 12, Theme.ColorTextPrimary, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "●", new RECT(rect.right - 32, curY + 12, rect.right - 14, curY + 34), 10, statusColor, 700, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, statusText, new RECT(rect.left + 16, curY + 36, rect.right - 16, curY + 56), 10, statusColor, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        curY += 76;

        // 2. 4 Radial Rings Gauges in a 2x2 Grid
        int cardW = (rect.Width - 10) / 2;
        int cardH = 80;

        // Top Row: CPU & RAM
        var cpuRect = new RECT(rect.left + cardW + 10, curY, rect.right, curY + cardH);
        DrawKit.DrawRadialGauge(hdc, cpuRect, "پردازنده (CPU)", _latestSnapshot.CpuPercent, "ظرفیت پردازشی", Theme.ColorAccentCyan, "🖳");

        var ramRect = new RECT(rect.left, curY, rect.left + cardW, curY + cardH);
        Span<char> span = stackalloc char[32];
        int totLen = ValueFormatter.FormatBytes(span, _latestSnapshot.RamTotalBytes);
        DrawKit.DrawRadialGauge(hdc, ramRect, "حافظه (RAM)", _latestSnapshot.RamPercent, $"از {span[..totLen]}", Theme.ColorAccentPurple, "▥");
        curY += cardH + 10;

        // Bottom Row: GPU & Disk
        var gpuRect = new RECT(rect.left + cardW + 10, curY, rect.right, curY + cardH);
        DrawKit.DrawRadialGauge(hdc, gpuRect, "گرافیک (GPU)", _latestSnapshot.CpuPercent * 0.45, "تخمین فعالیت", Theme.ColorNeonGreen, "🖥");

        var diskRect = new RECT(rect.left, curY, rect.left + cardW, curY + cardH);
        DrawKit.DrawRadialGauge(hdc, diskRect, "دیسک (Disk)", _latestSnapshot.DiskActivityPercent, "فعالیت I/O", Theme.ColorNeonAmber, "💽");
        curY += cardH + 12;

        // 3. Middle Card: نمودار لحظه‌ای منابع
        int chartH = 175;
        var chartRect = new RECT(rect.left, curY, rect.right, curY + chartH);
        DrawKit.DrawMultiSeriesChart(hdc, chartRect, _cpuHistory, _ramHistory, _gpuHistory, _diskHistory);
        curY += chartH + 12;

        // 4. Bottom Card: پیشنهاد هوشمند (Smart Advisor)
        int recH = rect.bottom - curY - 30;
        var recRect = new RECT(rect.left, curY, rect.right, curY + recH);
        DrawKit.DrawCard(hdc, recRect);

        var rec = SmartAdvisor.GenerateRecommendation(_lastProcesses, true);
        DrawKit.DrawGdiText(hdc, $"💡 {rec.Title}", new RECT(recRect.left + 14, recRect.top + 10, recRect.right - 14, recRect.top + 32), 11, Theme.ColorNeonAmber, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, rec.Description, new RECT(recRect.left + 14, recRect.top + 34, recRect.right - 14, recRect.top + 80), 9, Theme.ColorTextSecondary);

        // Action button inside recommendation
        var recBtnRect = new RECT(recRect.right - 130, recRect.bottom - 36, recRect.right - 14, recRect.bottom - 10);
        DrawKit.DrawPillButton(hdc, recBtnRect, rec.ActionText, true, Theme.ColorPillBg, 9);

        // Footer Text
        DrawKit.DrawGdiText(hdc, "عملکرد بهتر، تمرکز بیشتر ❤️", new RECT(rect.left, rect.bottom - 24, rect.right, rect.bottom), 9, Theme.ColorTextMuted, 500, Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case Win32.WM_PAINT:
                nint hdc = Win32.BeginPaint(hWnd, out var ps);
                Paint(hdc);
                Win32.EndPaint(hWnd, in ps);
                return 0;

            case Win32.WM_SETCURSOR:
                if (((uint)lParam & 0xFFFF) == Win32.HTCLIENT)
                {
                    Win32.SetCursor(Win32.LoadCursorW(0, Win32.IDC_ARROW));
                    return 1;
                }
                break;

            case 0x020A: // WM_MOUSEWHEEL
                int wheelDelta = (short)((wParam.ToUInt64() >> 16) & 0xFFFF);
                _processListView.Scroll(wheelDelta > 0 ? 3 : -3);
                Invalidate();
                return 0;

            case Win32.WM_LBUTTONDOWN:
                int clickX = (int)(lParam.ToInt64() & 0xFFFF);
                int clickY = (int)((lParam.ToInt64() >> 16) & 0xFFFF);

                Win32.GetClientRect(hWnd, out var rcClient);

                // Sidebar navigation click (X <= 210)
                if (clickX <= 210)
                {
                    // Close button (✕)
                    if (clickX >= 16 && clickX <= 36 && clickY >= 16 && clickY <= 36)
                    {
                        Hide();
                        return 0;
                    }

                    int menuY = 68;
                    int itemH = 54;
                    for (int i = 0; i < 5; i++)
                    {
                        if (clickY >= menuY && clickY <= menuY + itemH)
                        {
                            _currentTab = (NavTab)i;
                            Invalidate();
                            return 0;
                        }
                        menuY += itemH + 8;
                    }
                    return 0;
                }

                // Center Table panel click
                int sidebarW = 210;
                int rightPanelW = 310;
                int topHeaderH = 64;
                var centerRect = new RECT(sidebarW + 16, topHeaderH + 16, rcClient.Width - rightPanelW - 32, rcClient.Height - 16);

                if (clickX >= centerRect.left && clickX <= centerRect.right &&
                    clickY >= centerRect.top && clickY <= centerRect.bottom)
                {
                    _processListView.HandleClick(clickX, clickY, centerRect, hWnd);
                    Invalidate();
                    return 0;
                }
                return 0;

            case Win32.WM_CLOSE:
                Hide();
                return 0;
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        _processReader.Dispose();
        if (_hwnd != 0)
        {
            Win32.DestroyWindow(_hwnd);
        }
        Win32.UnregisterClassW(WindowClassName, 0);
    }
}
