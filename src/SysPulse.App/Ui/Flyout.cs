using System.Runtime.InteropServices;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.App.Settings;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Ui;

/// <summary>
/// 2026 Modern Glass Flyout panel displaying system metrics snapshot, top processes, and shortcuts.
/// </summary>
public sealed class Flyout : IDisposable
{
    private const string WindowClassName = "SysPulse_Flyout_Class";
    private readonly nint _hwnd;
    private readonly LayeredSurface _surface;
    private readonly Win32.WndProc _wndProcDelegate;
    private bool _isVisible;
    private readonly ProcessReader _processReader = new();
    private List<ProcessInfoItem> _topProcesses = new(8);

    private int _width = 320;
    private int _height = 380;

    public bool IsVisible => _isVisible;

    public unsafe Flyout()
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
            Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_TOPMOST,
            WindowClassName,
            "SysPulseFlyout",
            Win32.WS_POPUP,
            0, 0, _width, _height,
            0, 0, 0, 0);

        _surface = new LayeredSurface(_hwnd);
    }

    public void Toggle()
    {
        if (_isVisible) Hide();
        else Show();
    }

    public void Show()
    {
        _isVisible = true;

        Win32.GetCursorPos(out var pt);
        int x = pt.x - _width / 2;
        int y = pt.y - _height - 16;

        int screenW = Win32.GetSystemMetrics(0);
        int screenH = Win32.GetSystemMetrics(1);

        x = Math.Clamp(x, 16, screenW - _width - 16);
        y = Math.Clamp(y, 16, screenH - _height - 16);

        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, x, y, _width, _height, Win32.SWP_SHOWWINDOW);
        Win32.SetForegroundWindow(_hwnd);
    }

    public void Hide()
    {
        _isVisible = false;
        Win32.ShowWindow(_hwnd, 0);
    }

    public unsafe void Render(in MetricsSnapshot snapshot)
    {
        if (!_isVisible) return;

        _surface.EnsureSize(_width, _height);
        _surface.Clear(0);

        // 1. Draw rounded obsidian background card (r = 12)
        DrawKit.FillRoundedRect(
            _surface.PixelBuffer,
            _width,
            _height,
            0, 0,
            _width, _height,
            12,
            Theme.BgraBackground);

        // 2. Draw Top Header Bar
        DrawKit.FillRoundedRect(
            _surface.PixelBuffer,
            _width,
            _height,
            12, 12,
            _width - 24, 76,
            8,
            Theme.BgraCardSurface);

        // Header Title
        DrawKit.DrawGdiText(_surface.HdcMem, "SYSPULSE TELEMETRY", new RECT(24, 18, 200, 34), 9, Theme.ColorAccentCyan, 700);

        int cpuVal = (int)Math.Round(snapshot.CpuPercent);
        int ramVal = (int)Math.Round(snapshot.RamPercent);

        string cpuText = $"CPU  {cpuVal}%";
        string ramText = $"RAM  {ramVal}%";

        DrawKit.DrawGdiText(_surface.HdcMem, cpuText, new RECT(24, 38, 140, 72), 16, Theme.ColorNeonGreen, 700);
        DrawKit.DrawGdiText(_surface.HdcMem, ramText, new RECT(160, 38, 290, 72), 16, Theme.ColorAccentViolet, 700);

        // 3. Mini Progress Bars
        var cpuBar = new RECT(24, 68, 140, 72);
        DrawKit.DrawProgressBar(_surface.HdcMem, cpuBar, snapshot.CpuPercent, Theme.ColorNeonGreen);

        var ramBar = new RECT(160, 68, 280, 72);
        DrawKit.DrawProgressBar(_surface.HdcMem, ramBar, snapshot.RamPercent, Theme.ColorAccentViolet);

        // 4. Disk and Network rates card
        DrawKit.FillRoundedRect(
            _surface.PixelBuffer,
            _width,
            _height,
            12, 96,
            _width - 24, 38,
            6,
            Theme.BgraCardSurface);

        Span<char> rateSpan = stackalloc char[32];
        int readLen = ValueFormatter.FormatRate(rateSpan, snapshot.DiskReadBytesPerSec + snapshot.DiskWriteBytesPerSec);
        string diskSummary = $"DISK: {rateSpan[..readLen]}";

        int netLen = ValueFormatter.FormatRate(rateSpan, snapshot.NetworkRecvBytesPerSec + snapshot.NetworkSentBytesPerSec);
        string netSummary = $"NET: {rateSpan[..netLen]}";

        DrawKit.DrawGdiText(_surface.HdcMem, diskSummary, new RECT(24, 106, 145, 126), 9, Theme.ColorNeonAmber, 600);
        DrawKit.DrawGdiText(_surface.HdcMem, netSummary, new RECT(160, 106, 290, 126), 9, Theme.ColorAccentCyan, 600);

        // 5. Top Processes header
        DrawKit.DrawGdiText(_surface.HdcMem, "ACTIVE HIGH-LOAD PROCESSES", new RECT(24, 144, 290, 162), 9, Theme.ColorTextSecondary, 700);

        try
        {
            var processes = _processReader.ReadProcesses();
            _topProcesses = processes.OrderByDescending(p => p.CpuPercent).Take(5).ToList();
        }
        catch
        {
            // Ignore
        }

        int rowY = 168;
        foreach (var proc in _topProcesses)
        {
            string procName = proc.Name.Length > 20 ? proc.Name[..20] + ".." : proc.Name;
            string procCpu = $"{proc.CpuPercent:F1}%";

            DrawKit.DrawGdiText(_surface.HdcMem, procName, new RECT(24, rowY, 220, rowY + 22), 9, Theme.ColorTextPrimary, 500);
            DrawKit.DrawGdiText(_surface.HdcMem, procCpu, new RECT(225, rowY, 290, rowY + 22), 9, proc.CpuPercent > 20.0 ? Theme.ColorNeonCoral : Theme.ColorTextSecondary, 600, Win32Gdi.DT_RIGHT | Win32Gdi.DT_VCENTER | Win32Gdi.DT_SINGLELINE);

            rowY += 26;
        }

        // Present to screen
        Win32.GetWindowRect(_hwnd, out var currentRc);
        _surface.Present(currentRc.left, currentRc.top);
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_ACTIVATE)
        {
            if (((uint)wParam & 0xFFFF) == 0)
            {
                Hide();
                return 0;
            }
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        _processReader.Dispose();
        _surface.Dispose();
        if (_hwnd != 0)
        {
            Win32.DestroyWindow(_hwnd);
        }
        Win32.UnregisterClassW(WindowClassName, 0);
    }
}
