using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Render;
using SysPulse.App.Runtime;
using SysPulse.App.Settings;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;
using SysPulse.Core.Metrics;
using SysPulse.Core.Settings;

namespace SysPulse.App.Ui;

/// <summary>
/// Manages system tray notification icons (Split and Combined modes).
/// Handles DPI scaling, tooltips, Explorer restart recovery, and click routing.
/// </summary>
public sealed class TrayIcons : IDisposable
{
    private const uint TrayIdCpu = 1001;
    private const uint TrayIdRam = 1002;
    private const uint TrayIdCombined = 1003;

    private readonly nint _hwnd;
    private nint _hIconCpu;
    private nint _hIconRam;
    private nint _hIconCombined;

    private int _lastCpuVal = -1;
    private int _lastRamVal = -1;
    private MetricSeverity _lastCpuSev = (MetricSeverity)(-1);
    private MetricSeverity _lastRamSev = (MetricSeverity)(-1);
    private uint _lastDpi;

    private readonly Action _onLeftClick;
    private readonly Action _onRightClick;
    private readonly Action _onDoubleClick;

    public TrayIcons(nint hwnd, Action onLeftClick, Action onRightClick, Action onDoubleClick)
    {
        _hwnd = hwnd;
        _onLeftClick = onLeftClick;
        _onRightClick = onRightClick;
        _onDoubleClick = onDoubleClick;

        _lastDpi = Win32.GetDpiForWindow(_hwnd);
        if (_lastDpi == 0) _lastDpi = 96;

        InitializeIcons();
        SystemEvents.OnTaskbarRecreated += HandleTaskbarRecreated;
    }

    public void InitializeIcons()
    {
        var settings = SettingsStore.Current;

        if (settings.TrayMode == TrayMode.Split)
        {
            RemoveIcon(TrayIdCombined);
            AddOrUpdateIcon(TrayIdCpu, "SysPulse - CPU: 0%", 0, "CPU", MetricSeverity.Normal, isNew: true);
            AddOrUpdateIcon(TrayIdRam, "SysPulse - RAM: 0%", 0, "RAM", MetricSeverity.Normal, isNew: true);
        }
        else
        {
            RemoveIcon(TrayIdCpu);
            RemoveIcon(TrayIdRam);
            AddOrUpdateIcon(TrayIdCombined, "SysPulse - CPU: 0% | RAM: 0%", 0, "CPU", MetricSeverity.Normal, isNew: true);
        }
    }

    public void UpdateMetrics(in MetricsSnapshot snapshot)
    {
        int cpuVal = (int)Math.Round(snapshot.CpuPercent);
        int ramVal = (int)Math.Round(snapshot.RamPercent);

        var settings = SettingsStore.Current;
        var cpuSev = Thresholds.GetSeverity(snapshot.CpuPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);
        var ramSev = Thresholds.GetSeverity(snapshot.RamPercent, settings.WarningThresholdPercent, settings.CriticalThresholdPercent);

        uint currentDpi = Win32.GetDpiForWindow(_hwnd);
        if (currentDpi == 0) currentDpi = 96;
        bool dpiChanged = currentDpi != _lastDpi;
        _lastDpi = currentDpi;

        if (settings.TrayMode == TrayMode.Split)
        {
            if (cpuVal != _lastCpuVal || cpuSev != _lastCpuSev || dpiChanged)
            {
                string tip = $"SysPulse\nCPU: {cpuVal}%\n{Strings.Get("ActivityLabel")}: {Thresholds.GetBarLevel(cpuVal)}/4";
                AddOrUpdateIcon(TrayIdCpu, tip, cpuVal, "CPU", cpuSev, isNew: false);
                _lastCpuVal = cpuVal;
                _lastCpuSev = cpuSev;
            }

            if (ramVal != _lastRamVal || ramSev != _lastRamSev || dpiChanged)
            {
                Span<char> bytesSpan = stackalloc char[32];
                int len = ValueFormatter.FormatBytes(bytesSpan, snapshot.RamUsedBytes);
                string tip = $"SysPulse\nRAM: {ramVal}% ({bytesSpan[..len]})\nCommit: {snapshot.CommitTotalBytes / (1024 * 1024 * 1024)}GB";
                AddOrUpdateIcon(TrayIdRam, tip, ramVal, "RAM", ramSev, isNew: false);
                _lastRamVal = ramVal;
                _lastRamSev = ramSev;
            }
        }
        else
        {
            if (cpuVal != _lastCpuVal || ramVal != _lastRamVal || cpuSev != _lastCpuSev || dpiChanged)
            {
                var worstSev = (cpuSev > ramSev) ? cpuSev : ramSev;
                string tip = $"SysPulse\nCPU: {cpuVal}% | RAM: {ramVal}%";
                AddOrUpdateIcon(TrayIdCombined, tip, cpuVal, "CPU", worstSev, isNew: false);
                _lastCpuVal = cpuVal;
                _lastRamVal = ramVal;
                _lastCpuSev = worstSev;
            }
        }
    }

    private unsafe void AddOrUpdateIcon(uint id, string tooltip, int value, string label, MetricSeverity severity, bool isNew)
    {
        int size = Win32.GetSystemMetricsForDpi(49 /* SM_CXSMICON */, _lastDpi);
        if (size <= 0) size = Win32.GetSystemMetrics(49);
        if (size <= 0) size = 16;

        nint newIcon = TrayIconRenderer.CreateMetricIcon(value, label, severity, size);

        nint oldIcon = 0;
        if (id == TrayIdCpu) { oldIcon = _hIconCpu; _hIconCpu = newIcon; }
        else if (id == TrayIdRam) { oldIcon = _hIconRam; _hIconRam = newIcon; }
        else if (id == TrayIdCombined) { oldIcon = _hIconCombined; _hIconCombined = newIcon; }

        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = id,
            uFlags = Win32Shell.NIF_MESSAGE | Win32Shell.NIF_ICON | Win32Shell.NIF_TIP | Win32Shell.NIF_SHOWTIP,
            uCallbackMessage = Win32.WM_APP_TRAY,
            hIcon = newIcon
        };

        fixed (char* pTip = tooltip)
        {
            int maxChars = Math.Min(127, tooltip.Length);
            for (int i = 0; i < maxChars; i++)
            {
                nid.szTip[i] = pTip[i];
            }
            nid.szTip[maxChars] = '\0';
        }

        if (isNew)
        {
            Win32Shell.Shell_NotifyIconW(Win32Shell.NIM_ADD, in nid);
            nid.uVersionOrTimeout = Win32Shell.NOTIFYICON_VERSION_4;
            Win32Shell.Shell_NotifyIconW(Win32Shell.NIM_SETVERSION, in nid);
        }
        else
        {
            Win32Shell.Shell_NotifyIconW(Win32Shell.NIM_MODIFY, in nid);
        }

        // Destroy previous icon ONLY AFTER NIM_MODIFY to prevent blank icon glitch and leak
        if (oldIcon != 0)
        {
            Win32Shell.DestroyIcon(oldIcon);
        }
    }

    private unsafe void RemoveIcon(uint id)
    {
        var nid = new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _hwnd,
            uID = id
        };
        Win32Shell.Shell_NotifyIconW(Win32Shell.NIM_DELETE, in nid);

        if (id == TrayIdCpu && _hIconCpu != 0) { Win32Shell.DestroyIcon(_hIconCpu); _hIconCpu = 0; }
        else if (id == TrayIdRam && _hIconRam != 0) { Win32Shell.DestroyIcon(_hIconRam); _hIconRam = 0; }
        else if (id == TrayIdCombined && _hIconCombined != 0) { Win32Shell.DestroyIcon(_hIconCombined); _hIconCombined = 0; }
    }

    public void HandleTrayMessage(nuint wParam, nint lParam)
    {
        uint eventMsg = (uint)(lParam.ToInt64() & 0xFFFF);

        if (eventMsg == Win32.WM_LBUTTONDBLCLK)
        {
            _onDoubleClick();
        }
        else if (eventMsg == Win32Shell.NIN_SELECT || eventMsg == Win32.WM_LBUTTONUP)
        {
            _onLeftClick();
        }
        else if (eventMsg == Win32.WM_CONTEXTMENU || eventMsg == Win32.WM_RBUTTONUP)
        {
            _onRightClick();
        }
    }

    private void HandleTaskbarRecreated()
    {
        // Explorer restarted: re-create tray icons with retry
        Task.Run(async () =>
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                await Task.Delay(500);
                try
                {
                    _lastCpuVal = -1;
                    _lastRamVal = -1;
                    InitializeIcons();
                    Log.Info($"Re-registered tray icons after Explorer restart (attempt {attempt}).");
                    break;
                }
                catch (Exception ex)
                {
                    Log.Warn($"Tray icon re-registration attempt {attempt} failed: {ex.Message}");
                }
            }
        });
    }

    public void Dispose()
    {
        SystemEvents.OnTaskbarRecreated -= HandleTaskbarRecreated;
        RemoveIcon(TrayIdCpu);
        RemoveIcon(TrayIdRam);
        RemoveIcon(TrayIdCombined);
    }
}
