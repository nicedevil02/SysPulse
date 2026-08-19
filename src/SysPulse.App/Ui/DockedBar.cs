using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.App.Settings;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;
using SysPulse.Core.Layout;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Ui;

/// <summary>
/// Taskbar-attached status bar rendered using LayeredSurface.
/// Strictly hidden when disabled and positioned safely without overlapping the clock.
/// </summary>
public sealed class DockedBar : IDisposable
{
    private const string WindowClassName = "SysPulse_DockedBar_Class";
    private readonly nint _hwnd;
    private readonly LayeredSurface _surface;
    private readonly Win32.WndProc _wndProcDelegate;
    private readonly Action _onRightClick;

    private bool _isVisible;
    private int _barWidth = 140;
    private int _barHeight = 30;
    private int _currentX = -10000;
    private int _currentY = -10000;

    public bool IsVisible => _isVisible;
    public nint Hwnd => _hwnd;

    public unsafe DockedBar(Action onRightClick)
    {
        _onRightClick = onRightClick;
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

        uint exStyle = Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_TOPMOST | Win32.WS_EX_NOACTIVATE;

        _hwnd = Win32.CreateWindowExW(
            exStyle,
            WindowClassName,
            "SysPulseDockedBar",
            Win32.WS_POPUP,
            -10000, -10000, _barWidth, _barHeight,
            0, 0, 0, 0);

        _surface = new LayeredSurface(_hwnd);
        SetVisible(false);
    }

    public void SetVisible(bool visible)
    {
        _isVisible = visible;
        if (visible)
        {
            UpdatePosition();
            Win32.ShowWindow(_hwnd, 5 /* SW_SHOW */);
            Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _currentX, _currentY, _barWidth, _barHeight, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
        }
        else
        {
            Win32.ShowWindow(_hwnd, 0 /* SW_HIDE */);
            Win32.SetWindowPos(_hwnd, 0, -10000, -10000, 0, 0, Win32.SWP_HIDEWINDOW | Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
            _surface.Clear(0);
            _surface.Present(-10000, -10000);
        }
    }

    public void Toggle()
    {
        SetVisible(!_isVisible);
        SettingsStore.Current.ShowDockedBar = _isVisible;
        SettingsStore.Save();
    }

    public void UpdatePosition()
    {
        if (!_isVisible) return;

        // 1. Query fullscreen app state
        if (Win32Shell.SHQueryUserNotificationState(out int quns) == 0)
        {
            if (quns == 2 || quns == 3)
            {
                Win32.ShowWindow(_hwnd, 0);
                return;
            }
        }

        // 2. Query Taskbar position
        var appBarData = new Win32Shell.APPBARDATA
        {
            cbSize = (uint)Marshal.SizeOf<Win32Shell.APPBARDATA>()
        };

        Win32Shell.SHAppBarMessage(Win32Shell.ABM_GETTASKBARPOS, ref appBarData);
        var taskbarRect = new Rect(appBarData.rc.left, appBarData.rc.top, appBarData.rc.right, appBarData.rc.bottom);
        var edge = (TaskbarEdge)appBarData.uEdge;

        var settings = SettingsStore.Current;

        var placement = DockedBarPlacement.Calculate(
            taskbarRect,
            edge,
            trayNotifyRect: null,
            _barWidth,
            _barHeight,
            settings.DockedBarManualOffsetX,
            settings.DockedBarManualOffsetY,
            Strings.IsRtl);

        _currentX = placement.X;
        _currentY = placement.Y;

        Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _currentX, _currentY, _barWidth, _barHeight, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
    }

    public unsafe void Render(in MetricsSnapshot snapshot)
    {
        if (!_isVisible) return;

        UpdatePosition();

        _surface.EnsureSize(_barWidth, _barHeight);
        _surface.Clear(0);

        // Draw sleek translucent dark rounded capsule (r = 8)
        DrawKit.FillRoundedRect(_surface.PixelBuffer, _barWidth, _barHeight, 0, 0, _barWidth, _barHeight, 8, Theme.BgraBackground);

        int cpuVal = (int)Math.Round(snapshot.CpuPercent);
        int ramVal = (int)Math.Round(snapshot.RamPercent);

        var settings = SettingsStore.Current;
        var cpuSev = Thresholds.GetSeverity(snapshot.CpuPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);
        var ramSev = Thresholds.GetSeverity(snapshot.RamPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);

        uint cpuColor = (cpuSev == MetricSeverity.Critical) ? Theme.ColorNeonCoral :
                        (cpuSev == MetricSeverity.Warning) ? Theme.ColorNeonAmber : Theme.ColorNeonGreen;

        uint ramColor = (ramSev == MetricSeverity.Critical) ? Theme.ColorNeonCoral :
                        (ramSev == MetricSeverity.Warning) ? Theme.ColorNeonAmber : Theme.ColorAccentViolet;

        string cpuText = $"CPU {cpuVal}%";
        string ramText = $"RAM {ramVal}%";

        DrawKit.DrawGdiText(_surface.HdcMem, cpuText, new RECT(10, 4, 70, _barHeight - 4), 10, cpuColor, 700);
        DrawKit.DrawGdiText(_surface.HdcMem, ramText, new RECT(74, 4, 134, _barHeight - 4), 10, ramColor, 700);

        _surface.Present(_currentX, _currentY);
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_RBUTTONUP || msg == Win32.WM_CONTEXTMENU)
        {
            _onRightClick();
            return 0;
        }

        return Win32.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        _surface.Dispose();
        if (_hwnd != 0)
        {
            Win32.DestroyWindow(_hwnd);
        }
        Win32.UnregisterClassW(WindowClassName, 0);
    }
}
