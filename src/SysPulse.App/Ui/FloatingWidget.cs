using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.App.Settings;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;
using SysPulse.Core.Layout;
using SysPulse.Core.Metrics;
using SysPulse.Core.Settings;

namespace SysPulse.App.Ui;

/// <summary>
/// 2026 Minimalist Desktop HUD Capsule.
/// Hidden by default, sleek rounded translucent glass pill when activated.
/// </summary>
public sealed class FloatingWidget : IDisposable
{
    private const string WindowClassName = "SysPulse_Widget_Class";
    private readonly nint _hwnd;
    private readonly LayeredSurface _surface;
    private readonly Win32.WndProc _wndProcDelegate;
    private readonly Action _onRightClick;

    private readonly RingBuffer<double> _cpuHistory = new(60);
    private readonly RingBuffer<double> _ramHistory = new(60);

    private bool _isDragging;
    private POINT _dragStartCursor;
    private POINT _dragStartWindow;
    private bool _isVisible;

    private int _width = 170;
    private int _height = 42;
    private int _currentX = -10000;
    private int _currentY = -10000;

    public bool IsVisible => _isVisible;
    public nint Hwnd => _hwnd;

    public unsafe FloatingWidget(Action onRightClick)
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
            "SysPulseWidget",
            Win32.WS_POPUP,
            -10000, -10000, _width, _height,
            0, 0, 0, 0);

        _surface = new LayeredSurface(_hwnd);

        LoadPosition();
        SetVisible(false);
    }

    public void SetVisible(bool visible)
    {
        _isVisible = visible;
        if (visible)
        {
            LoadPosition();
            Win32.ShowWindow(_hwnd, 5 /* SW_SHOW */);
            Win32.SetWindowPos(_hwnd, Win32.HWND_TOPMOST, _currentX, _currentY, _width, _height, Win32.SWP_SHOWWINDOW | Win32.SWP_NOACTIVATE);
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
        SettingsStore.Current.ShowWidget = _isVisible;
        SettingsStore.Save();
    }

    private void LoadPosition()
    {
        var settings = SettingsStore.Current;

        int screenW = Win32.GetSystemMetrics(0);
        int screenH = Win32.GetSystemMetrics(1);
        var workArea = new Rect(0, 0, screenW, screenH);

        int targetX = settings.WidgetX >= 0 ? settings.WidgetX : screenW - _width - 32;
        int targetY = settings.WidgetY >= 0 ? settings.WidgetY : 48;

        var validPos = WidgetPlacement.ValidateOrReset(
            targetX,
            targetY,
            _width,
            _height,
            workArea,
            isMonitorAvailable: true);

        _currentX = validPos.X;
        _currentY = validPos.Y;
    }

    public unsafe void Render(in MetricsSnapshot snapshot)
    {
        _cpuHistory.Push(snapshot.CpuPercent);
        _ramHistory.Push(snapshot.RamPercent);

        if (!_isVisible) return;

        _surface.EnsureSize(_width, _height);
        _surface.Clear(0);

        // 1. Draw rounded obsidian capsule (r = 14)
        DrawKit.FillRoundedRect(_surface.PixelBuffer, _width, _height, 0, 0, _width, _height, 14, Theme.BgraBackground);

        int cpuVal = (int)Math.Round(snapshot.CpuPercent);
        int ramVal = (int)Math.Round(snapshot.RamPercent);

        var settings = SettingsStore.Current;
        var cpuSev = Thresholds.GetSeverity(snapshot.CpuPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);
        var ramSev = Thresholds.GetSeverity(snapshot.RamPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);

        uint cpuColor = (cpuSev == MetricSeverity.Critical) ? Theme.ColorNeonCoral :
                        (cpuSev == MetricSeverity.Warning) ? Theme.ColorNeonAmber : Theme.ColorNeonGreen;

        uint ramColor = (ramSev == MetricSeverity.Critical) ? Theme.ColorNeonCoral :
                        (ramSev == MetricSeverity.Warning) ? Theme.ColorNeonAmber : Theme.ColorAccentViolet;

        string cpuText = $"CPU  {cpuVal}%";
        string ramText = $"RAM  {ramVal}%";

        DrawKit.DrawGdiText(_surface.HdcMem, cpuText, new RECT(14, 6, 85, _height - 6), 11, cpuColor, 700);
        DrawKit.DrawGdiText(_surface.HdcMem, ramText, new RECT(90, 6, 160, _height - 6), 11, ramColor, 700);

        _surface.Present(_currentX, _currentY);
    }

    private nint WndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        switch (msg)
        {
            case Win32.WM_LBUTTONDOWN:
                _isDragging = true;
                Win32.SetCapture(hWnd);
                Win32.GetCursorPos(out _dragStartCursor);
                _dragStartWindow = new POINT(_currentX, _currentY);
                return 0;

            case Win32.WM_MOUSEMOVE:
                if (_isDragging)
                {
                    Win32.GetCursorPos(out var pt);
                    int dx = pt.x - _dragStartCursor.x;
                    int dy = pt.y - _dragStartCursor.y;

                    int newX = _dragStartWindow.x + dx;
                    int newY = _dragStartWindow.y + dy;

                    int screenW = Win32.GetSystemMetrics(0);
                    int screenH = Win32.GetSystemMetrics(1);
                    var workArea = new Rect(0, 0, screenW, screenH);

                    var snapped = WidgetPlacement.ApplyEdgeSnap(newX, newY, _width, _height, workArea);
                    _currentX = snapped.X;
                    _currentY = snapped.Y;

                    Win32.SetWindowPos(hWnd, Win32.HWND_TOPMOST, _currentX, _currentY, _width, _height, Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
                }
                return 0;

            case Win32.WM_LBUTTONUP:
                if (_isDragging)
                {
                    _isDragging = false;
                    Win32.ReleaseCapture();

                    SettingsStore.Current.WidgetX = _currentX;
                    SettingsStore.Current.WidgetY = _currentY;
                    SettingsStore.Save();
                }
                return 0;

            case Win32.WM_RBUTTONUP:
            case Win32.WM_CONTEXTMENU:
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
