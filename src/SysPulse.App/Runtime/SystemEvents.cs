using SysPulse.App.Native;

namespace SysPulse.App.Runtime;

/// <summary>
/// Central handler for OS lifecycle, power, display, theme, session, and taskbar events.
/// </summary>
public static class SystemEvents
{
    public const uint PBT_APMSUSPEND = 0x0004;
    public const uint PBT_APMRESUMEAUTOMATIC = 0x0012;
    public const uint PBT_POWERSETTINGCHANGE = 0x8013;

    public const uint WTS_CONSOLE_CONNECT = 0x1;
    public const uint WTS_CONSOLE_DISCONNECT = 0x2;
    public const uint WTS_SESSION_LOCK = 0x7;
    public const uint WTS_SESSION_UNLOCK = 0x8;

    public static readonly uint TaskbarCreatedMessage = Win32.RegisterWindowMessageW("TaskbarCreated");

    public static event Action? OnSleep;
    public static event Action? OnResume;
    public static event Action? OnSessionLocked;
    public static event Action? OnSessionUnlocked;
    public static event Action? OnDisplayChanged;
    public static event Action? OnDpiChanged;
    public static event Action? OnThemeChanged;
    public static event Action? OnTaskbarRecreated;

    public static void HandleMessage(uint msg, nuint wParam, nint lParam)
    {
        if (msg == TaskbarCreatedMessage && TaskbarCreatedMessage != 0)
        {
            OnTaskbarRecreated?.Invoke();
            return;
        }

        switch (msg)
        {
            case Win32.WM_POWERBROADCAST:
                if (wParam == PBT_APMSUSPEND)
                {
                    OnSleep?.Invoke();
                }
                else if (wParam == PBT_APMRESUMEAUTOMATIC)
                {
                    OnResume?.Invoke();
                }
                break;

            case Win32.WM_WTSSESSION_CHANGE:
                if (wParam == WTS_SESSION_LOCK)
                {
                    OnSessionLocked?.Invoke();
                }
                else if (wParam == WTS_SESSION_UNLOCK)
                {
                    OnSessionUnlocked?.Invoke();
                }
                break;

            case Win32.WM_DISPLAYCHANGE:
                OnDisplayChanged?.Invoke();
                break;

            case Win32.WM_DPICHANGED:
                OnDpiChanged?.Invoke();
                break;

            case Win32.WM_THEMECHANGED:
            case Win32.WM_SETTINGCHANGE:
                OnThemeChanged?.Invoke();
                break;
        }
    }
}
