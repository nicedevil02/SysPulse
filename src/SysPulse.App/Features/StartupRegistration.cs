using Microsoft.Win32;
using SysPulse.App.Runtime;

namespace SysPulse.App.Features;

/// <summary>
/// Manages Windows startup registration via HKCU Run key and detects Task Manager disabled state.
/// </summary>
public static class StartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "SysPulse";

    public static bool IsRegistered()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            if (key == null) return false;

            var val = key.GetValue(ValueName) as string;
            return !string.IsNullOrEmpty(val);
        }
        catch (Exception ex)
        {
            Log.Warn($"Failed to read startup registration: {ex.Message}");
            return false;
        }
    }

    public static bool IsEffectivelyEnabled()
    {
        if (!IsRegistered()) return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupApprovedPath, false);
            if (key == null) return true; // Enabled by default if no override exists

            var bytes = key.GetValue(ValueName) as byte[];
            if (bytes == null || bytes.Length == 0) return true;

            // In Windows 10/11, first byte: 0x02 = enabled, 0x03/odd = disabled by user in Task Manager
            return (bytes[0] % 2) == 0;
        }
        catch (Exception ex)
        {
            Log.Warn($"Failed to read StartupApproved state: {ex.Message}");
            return true;
        }
    }

    public static bool SetStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (key == null) return false;

            if (enable)
            {
                string exePath = Environment.ProcessPath ?? AppContext.BaseDirectory;
                string command = $"\"{exePath}\" --startup";
                key.SetValue(ValueName, command, RegistryValueKind.String);
            }
            else
            {
                if (key.GetValue(ValueName) != null)
                {
                    key.DeleteValue(ValueName, false);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"Failed to modify startup registry key: {ex.Message}");
            return false;
        }
    }
}
