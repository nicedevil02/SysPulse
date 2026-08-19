using SysPulse.App.Native;
using SysPulse.App.Settings;
using SysPulse.Core.I18n;

namespace SysPulse.App.Ui;

/// <summary>
/// Native Win32 Context Menu attached to the System Tray and Desktop Widget.
/// </summary>
public static class ContextMenu
{
    public const uint CmdOpenDashboard = 2001;
    public const uint CmdToggleWidget = 2002;
    public const uint CmdToggleDockedBar = 2003;
    public const uint CmdOpenSettings = 2004;
    public const uint CmdExit = 2005;

    public static void Show(
        nint hwnd,
        Action onOpenDashboard,
        Action onToggleWidget,
        Action onToggleDockedBar,
        Action onOpenSettings,
        Action onExit)
    {
        nint hMenu = Win32.CreatePopupMenu();
        if (hMenu == 0) return;

        try
        {
            var settings = SettingsStore.Current;

            Win32.AppendMenuW(hMenu, Win32.MF_STRING, CmdOpenDashboard, Strings.Get("TrayMenuOpenDashboard"));

            uint widgetFlag = Win32.MF_STRING | (settings.ShowWidget ? Win32.MF_CHECKED : Win32.MF_UNCHECKED);
            Win32.AppendMenuW(hMenu, widgetFlag, CmdToggleWidget, Strings.Get("TrayMenuToggleWidget"));

            uint dockedFlag = Win32.MF_STRING | (settings.ShowDockedBar ? Win32.MF_CHECKED : Win32.MF_UNCHECKED);
            Win32.AppendMenuW(hMenu, dockedFlag, CmdToggleDockedBar, Strings.Get("TrayMenuToggleDockedBar"));

            Win32.AppendMenuW(hMenu, Win32.MF_SEPARATOR, 0, string.Empty);
            Win32.AppendMenuW(hMenu, Win32.MF_STRING, CmdOpenSettings, Strings.Get("TrayMenuSettings"));
            Win32.AppendMenuW(hMenu, Win32.MF_SEPARATOR, 0, string.Empty);
            Win32.AppendMenuW(hMenu, Win32.MF_STRING, CmdExit, Strings.Get("TrayMenuExit"));

            Win32.SetForegroundWindow(hwnd);
            Win32.GetCursorPos(out var pt);

            uint selected = Win32.TrackPopupMenuEx(
                hMenu,
                Win32.TPM_RIGHTBUTTON | Win32.TPM_RETURNCMD,
                pt.x,
                pt.y,
                hwnd,
                0);

            // Win32 requirement to dismiss popup menu properly on blur
            Win32.PostMessageW(hwnd, Win32.WM_NULL, 0, 0);

            switch (selected)
            {
                case CmdOpenDashboard:
                    onOpenDashboard();
                    break;
                case CmdToggleWidget:
                    onToggleWidget();
                    break;
                case CmdToggleDockedBar:
                    onToggleDockedBar();
                    break;
                case CmdOpenSettings:
                    onOpenSettings();
                    break;
                case CmdExit:
                    onExit();
                    break;
            }
        }
        finally
        {
            Win32.DestroyMenu(hMenu);
        }
    }
}
