using System.Runtime.InteropServices;
using SysPulse.App.Features;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Render;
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
/// SysPulse 2026 dashboard. Native Win32/GDI renderer with a deliberately
/// quiet, premium three-column layout: navigation, activity workspace, telemetry.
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

    private int _width = 1480;
    private int _height = 900;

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

        _hwnd = Win32.CreateWindowExW(
            0, WindowClassName, "SysPulse — مدیریت سیستم",
            Win32.WS_OVERLAPPEDWINDOW,
            60, 40, _width, _height, 0, 0, 0, 0);

        ApplyDarkThemeAndStyling();
    }

    private void ApplyDarkThemeAndStyling()
    {
        int darkMode = 1;
        Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_USE_IMMERSIVE_DARK_MODE, in darkMode, (uint)sizeof(int));
        int roundCorner = 2;
        Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_WINDOW_CORNER_PREFERENCE, in roundCorner, (uint)sizeof(int));
        int backdrop = 2; // Mica on supported Windows builds.
        Win32Gdi.DwmSetWindowAttribute(_hwnd, Win32Gdi.DWMWA_SYSTEMBACKDROP_TYPE, in backdrop, (uint)sizeof(int));
    }

    public void Show()
    {
        _isVisible = true;
        Win32.ShowWindow(_hwnd, 5);
        Win32.SetForegroundWindow(_hwnd);
        RefreshProcesses();
        Invalidate();
    }

    public void Hide()
    {
        _isVisible = false;
        Win32.ShowWindow(_hwnd, 0);
    }

    public void Toggle() { if (_isVisible) Hide(); else Show(); }

    public void Invalidate()
    {
        if (_isVisible) Win32.InvalidateRect(_hwnd, 0, false);
    }

    public void UpdateMetrics(in MetricsSnapshot snapshot)
    {
        _latestSnapshot = snapshot;
        _cpuHistory.Push(snapshot.CpuPercent);
        _ramHistory.Push(snapshot.RamPercent);
        _gpuHistory.Push(Math.Clamp(snapshot.CpuPercent * 0.65, 5.0, 85.0));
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
            _processListView.SetFilter(_searchQuery);
        }
        catch { }
    }

    private void Paint(nint hdc)
    {
        Win32.GetClientRect(_hwnd, out var rc);
        int w = rc.Width;
        int h = rc.Height;

        nint memDc = Win32Gdi.CreateCompatibleDC(hdc);
        nint bitmap = Win32Gdi.CreateBitmap(w, h, 1, 32, 0);
        nint oldBitmap = Win32Gdi.SelectObject(memDc, bitmap);

        try
        {
            FillBackground(memDc, w, h);

            const int margin = 18;
            const int sidebarW = 258;
            const int rightW = 352;
            const int gap = 16;
            const int headerH = 72;

            var sidebar = new RECT(margin, margin, margin + sidebarW, h - margin);
            var main = new RECT(sidebar.right + gap, margin, w - margin - rightW - gap, h - margin);
            var right = new RECT(w - margin - rightW, margin, w - margin, h - margin);
            var header = new RECT(main.left, margin, main.right, margin + headerH);
            var workspace = new RECT(main.left, header.bottom + gap, main.right, main.bottom);

            RenderSidebar(memDc, sidebar);
            RenderHeader(memDc, header);
            RenderWorkspace(memDc, workspace);
            RenderTelemetry(memDc, right);

            Win32Gdi.BitBlt(hdc, 0, 0, w, h, memDc, 0, 0, 0x00CC0020);
        }
        finally
        {
            Win32Gdi.SelectObject(memDc, oldBitmap);
            Win32Gdi.DeleteObject(bitmap);
            Win32Gdi.DeleteDC(memDc);
        }
    }

    private static void FillBackground(nint hdc, int w, int h)
    {
        var rect = new RECT(0, 0, w, h);
        nint brush = Win32Gdi.CreateSolidBrush(Theme.ColorBackground);
        Win32Gdi.FillRect(hdc, in rect, brush);
        Win32Gdi.DeleteObject(brush);

        // Large low-contrast atmospheric blobs. They are intentionally simple
        // so the native renderer remains fast even during 1-second telemetry ticks.
        DrawAmbientBlob(hdc, new RECT(w - 500, -180, w + 80, 390), Theme.ColorBlueActive);
        DrawAmbientBlob(hdc, new RECT(-220, h - 360, 420, h + 100), Theme.ColorSelection);
    }

    private static void DrawAmbientBlob(nint hdc, RECT rect, uint color)
    {
        nint brush = Win32Gdi.CreateSolidBrush(color);
        nint old = Win32Gdi.SelectObject(hdc, brush);
        Win32Gdi.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, 180, 180);
        Win32Gdi.SelectObject(hdc, old);
        Win32Gdi.DeleteObject(brush);
    }

    private void RenderSidebar(nint hdc, RECT rect)
    {
        DrawKit.DrawCard(hdc, rect, Theme.ColorSidebar, Theme.ColorCardBorder);

        // Brand row
        DrawKit.DrawDot(hdc, rect.left + 28, rect.top + 31, 5, Theme.ColorNeonGreen);
        DrawKit.DrawGdiText(hdc, "مدیریت سیستم", new RECT(rect.left + 44, rect.top + 16, rect.right - 20, rect.top + 40),
            14, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "کنترل هوشمند، عملکرد بهتر", new RECT(rect.left + 44, rect.top + 39, rect.right - 20, rect.top + 56),
            8, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        DrawKit.DrawDivider(hdc, rect.left + 18, rect.right - 18, rect.top + 76);

        string[] titles = { "برنامه‌های فعال", "پردازه‌ها", "عملکرد سیستم", "راهکارها", "تنظیمات" };
        string[] subs = { "مدیریت برنامه‌های باز", "نمایش همه پردازه‌ها", "نمودارهای زنده منابع", "پیشنهادهای بهینه‌سازی", "شخصی‌سازی و ظاهر" };
        string[] icons = { "▣", "◈", "⌁", "✦", "⚙" };

        int y = rect.top + 92;
        for (int i = 0; i < titles.Length; i++)
        {
            DrawNavMenuItem(hdc, rect.left + 12, y, rect.Width - 24, 64, titles[i], subs[i], icons[i], _currentTab == (NavTab)i);
            y += 72;
        }

        var insight = new RECT(rect.left + 14, rect.bottom - 192, rect.right - 14, rect.bottom - 54);
        DrawKit.DrawCard(hdc, insight, Theme.ColorCardRaised, Theme.ColorCardBorder);
        DrawKit.DrawGdiText(hdc, "سیستمی آرام", new RECT(insight.left + 14, insight.top + 16, insight.right - 14, insight.top + 39),
            12, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "برای کارهای بزرگ", new RECT(insight.left + 14, insight.top + 39, insight.right - 14, insight.top + 61),
            12, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "A calmer system for bigger work", new RECT(insight.left + 14, insight.top + 72, insight.right - 14, insight.top + 100),
            8, Theme.ColorTextMuted, 500, Win32Gdi.DT_LEFT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawDot(hdc, insight.right - 24, insight.bottom - 18, 4, Theme.ColorAccentPurple);

        DrawKit.DrawGdiText(hdc, "v2.0.0", new RECT(rect.left + 18, rect.bottom - 40, rect.left + 86, rect.bottom - 18),
            8, Theme.ColorTextDim, 600, Win32Gdi.DT_LEFT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawPillButton(hdc, new RECT(rect.right - 70, rect.bottom - 42, rect.right - 18, rect.bottom - 16), "☾", false, Theme.ColorPillBg, 10);
    }

    private static void DrawNavMenuItem(nint hdc, int x, int y, int width, int height, string title, string sub, string icon, bool active)
    {
        var rect = new RECT(x, y, x + width, y + height);
        if (active)
        {
            DrawKit.DrawCard(hdc, rect, Theme.ColorBlueActive, Theme.ColorAccentCyan);
            DrawKit.DrawDot(hdc, rect.left + 10, rect.top + height / 2, 3, Theme.ColorAccentCyan);
        }

        var iconRect = new RECT(rect.left + 14, rect.top + 13, rect.left + 48, rect.top + 47);
        DrawKit.DrawGdiText(hdc, icon, iconRect, 14, active ? Theme.ColorAccentCyan : Theme.ColorTextMuted, 700,
            Win32Gdi.DT_CENTER | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, title, new RECT(rect.left + 58, rect.top + 9, rect.right - 16, rect.top + 31),
            10, active ? Theme.ColorTextPrimary : Theme.ColorTextSecondary, active ? 750 : 600,
            Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, sub, new RECT(rect.left + 58, rect.top + 31, rect.right - 16, rect.top + 52),
            7, Theme.ColorTextMuted, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
    }

    private void RenderHeader(nint hdc, RECT rect)
    {
        DrawKit.DrawGdiText(hdc, "داشبورد", new RECT(rect.right - 150, rect.top + 4, rect.right, rect.top + 30),
            9, Theme.ColorTextMuted, 600, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, "مدیریت هوشمند سیستم", new RECT(rect.right - 250, rect.top + 24, rect.right, rect.top + 52),
            17, Theme.ColorTextPrimary, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

        int searchW = Math.Min(470, rect.Width - 320);
        var search = new RECT(rect.left + (rect.Width - searchW) / 2, rect.top + 13,
            rect.left + (rect.Width + searchW) / 2, rect.top + 55);
        DrawKit.DrawSearchBox(hdc, search, _searchQuery, "جستجو در برنامه‌ها و پردازه‌ها...");

        var status = new RECT(rect.left + 4, rect.top + 16, rect.left + 132, rect.top + 52);
        DrawKit.DrawPillButton(hdc, status, "●  سیستم پایدار", false, Theme.ColorPillBg, 8);
    }

    private void RenderWorkspace(nint hdc, RECT bounds)
    {
        _processListView.Render(hdc, bounds);
    }

    private void RenderTelemetry(nint hdc, RECT rect)
    {
        DrawKit.DrawCard(hdc, rect, Theme.ColorSidebar, Theme.ColorCardBorder);

        int y = rect.top + 14;
        var status = new RECT(rect.left + 14, y, rect.right - 14, y + 84);
        DrawKit.DrawCard(hdc, status, Theme.ColorCardRaised, Theme.ColorCardBorder);
        bool high = _latestSnapshot.CpuPercent > 85 || _latestSnapshot.RamPercent > 90;
        uint statusColor = high ? Theme.ColorNeonCoral : Theme.ColorNeonGreen;
        DrawKit.DrawDot(hdc, status.right - 24, status.top + 24, 4, statusColor);
        DrawKit.DrawGdiText(hdc, "وضعیت کلی سیستم", new RECT(status.left + 18, status.top + 13, status.right - 36, status.top + 35),
            11, Theme.ColorTextPrimary, 750, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        DrawKit.DrawGdiText(hdc, high ? "نیازمند توجه" : "همه چیز عالی است", new RECT(status.left + 18, status.top + 38, status.right - 18, status.top + 65),
            14, statusColor, 800, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
        y += 96;

        int gap = 10;
        int cardW = (rect.Width - 28 - gap) / 2;
        int cardH = 104;
        Span<char> span = stackalloc char[32];
        int totalLen = ValueFormatter.FormatBytes(span, _latestSnapshot.RamTotalBytes);
        string totalRam = span[..totalLen].ToString();

        DrawKit.DrawRadialGauge(hdc, new RECT(rect.left + 14, y, rect.left + 14 + cardW, y + cardH), "حافظه", _latestSnapshot.RamPercent, $"از {totalRam}", Theme.ColorAccentPurple, "▥");
        DrawKit.DrawRadialGauge(hdc, new RECT(rect.left + 14 + cardW + gap, y, rect.right - 14, y + cardH), "پردازنده", _latestSnapshot.CpuPercent, "در حال پردازش", Theme.ColorAccentCyan, "◉");
        y += cardH + gap;
        DrawKit.DrawRadialGauge(hdc, new RECT(rect.left + 14, y, rect.left + 14 + cardW, y + cardH), "گرافیک", _latestSnapshot.CpuPercent * 0.45, "فعالیت تخمینی", Theme.ColorNeonGreen, "▣");
        DrawKit.DrawRadialGauge(hdc, new RECT(rect.left + 14 + cardW + gap, y, rect.right - 14, y + cardH), "دیسک", _latestSnapshot.DiskActivityPercent, "I/O لحظه‌ای", Theme.ColorNeonAmber, "◫");
        y += cardH + 14;

        int chartH = 226;
        DrawKit.DrawMultiSeriesChart(hdc, new RECT(rect.left + 14, y, rect.right - 14, y + chartH),
            _cpuHistory, _ramHistory, _gpuHistory, _diskHistory);
        y += chartH + 14;

        int advisorBottom = rect.bottom - 16;
        if (y < advisorBottom - 90)
        {
            var advisor = new RECT(rect.left + 14, y, rect.right - 14, advisorBottom);
            DrawKit.DrawCard(hdc, advisor, Theme.ColorCardRaised, Theme.ColorCardBorder);
            var rec = SmartAdvisor.GenerateRecommendation(_lastProcesses, true);
            DrawKit.DrawGdiText(hdc, "پیشنهاد هوشمند", new RECT(advisor.left + 16, advisor.top + 13, advisor.right - 16, advisor.top + 36),
                11, Theme.ColorTextPrimary, 750, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            DrawKit.DrawGdiText(hdc, $"✦ {rec.Title}", new RECT(advisor.left + 16, advisor.top + 38, advisor.right - 16, advisor.top + 60),
                9, Theme.ColorNeonAmber, 700, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
            DrawKit.DrawGdiText(hdc, rec.Description, new RECT(advisor.left + 16, advisor.top + 62, advisor.right - 16, advisor.bottom - 42),
                8, Theme.ColorTextSecondary, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_TOP);
            DrawKit.DrawPillButton(hdc, new RECT(advisor.right - 134, advisor.bottom - 34, advisor.right - 16, advisor.bottom - 10),
                rec.ActionText, true, Theme.ColorPillBg, 8);
        }

        DrawKit.DrawGdiText(hdc, "عملکرد بهتر، تمرکز بیشتر  ♥", new RECT(rect.left + 14, rect.bottom - 34, rect.right - 14, rect.bottom - 12),
            8, Theme.ColorTextDim, 500, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);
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

            case 0x020A:
                int wheelDelta = (short)((wParam.ToUInt64() >> 16) & 0xFFFF);
                _processListView.Scroll(wheelDelta > 0 ? 3 : -3);
                Invalidate();
                return 0;

            case Win32.WM_LBUTTONDOWN:
                int clickX = (int)(lParam.ToInt64() & 0xFFFF);
                int clickY = (int)((lParam.ToInt64() >> 16) & 0xFFFF);
                Win32.GetClientRect(hWnd, out var rcClient);

                const int margin = 18;
                const int sidebarW = 258;
                const int rightW = 352;
                const int gap = 16;
                const int headerH = 72;

                var sidebar = new RECT(margin, margin, margin + sidebarW, rcClient.Height - margin);
                if (clickX >= sidebar.left && clickX <= sidebar.right && clickY >= sidebar.top && clickY <= sidebar.bottom)
                {
                    int menuY = sidebar.top + 92;
                    for (int i = 0; i < 5; i++)
                    {
                        if (clickY >= menuY && clickY <= menuY + 64)
                        {
                            _currentTab = (NavTab)i;
                            Invalidate();
                            return 0;
                        }
                        menuY += 72;
                    }
                    return 0;
                }

                var main = new RECT(sidebar.right + gap, margin, rcClient.Width - margin - rightW - gap, rcClient.Height - margin);
                var workspace = new RECT(main.left, main.top + headerH + gap, main.right, main.bottom);
                if (clickX >= workspace.left && clickX <= workspace.right && clickY >= workspace.top && clickY <= workspace.bottom)
                {
                    _processListView.HandleClick(clickX, clickY, workspace, hWnd);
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
        if (_hwnd != 0) Win32.DestroyWindow(_hwnd);
        Win32.UnregisterClassW(WindowClassName, 0);
    }
}
