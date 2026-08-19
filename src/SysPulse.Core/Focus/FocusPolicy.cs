using System.Collections.Frozen;

namespace SysPulse.Core.Focus;

/// <summary>
/// Enforces critical process blocklists and safe candidate selection for Focus Mode optimizations.
/// </summary>
public static class FocusPolicy
{
    private static readonly FrozenSet<string> HardBlocklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "system",
        "system idle process",
        "registry",
        "secure system",
        "memory compression",
        "smss.exe",
        "csrss.exe",
        "wininit.exe",
        "winlogon.exe",
        "services.exe",
        "lsass.exe",
        "svchost.exe",
        "fontdrvhost.exe",
        "dwm.exe",
        "audiodg.exe",
        "msmpeng.exe",
        "nissrv.exe",
        "securityhealthservice.exe",
        "securityhealthsystray.exe",
        "smartscreen.exe",
        "sihost.exe",
        "taskhostw.exe",
        "explorer.exe",
        "syspulse.exe"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> DefaultAllowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "googleupdate.exe",
        "microsoftedgeupdate.exe",
        "onedrivestandaloneupdater.exe",
        "adobearm.exe",
        "adobeupdateservice.exe",
        "dropboxupdate.exe",
        "compattelrunner.exe",
        "devicecensus.exe",
        "epicgameslauncher.exe",
        "steamwebhelper.exe",
        "discord.exe",
        "spotify.exe"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsBlocked(uint pid, string? imageName)
    {
        if (pid <= 4) return true;
        if (string.IsNullOrWhiteSpace(imageName)) return true;

        string cleanName = Path.GetFileName(imageName);
        return HardBlocklist.Contains(cleanName) ||
               HardBlocklist.Contains(Path.GetFileNameWithoutExtension(cleanName));
    }

    public static bool IsFocusCandidate(
        uint pid,
        string? imageName,
        uint foregroundPid,
        IReadOnlySet<string>? userCustomAllowlist = null)
    {
        if (pid == foregroundPid) return false;
        if (IsBlocked(pid, imageName)) return false;

        string cleanName = Path.GetFileName(imageName ?? string.Empty);
        if (DefaultAllowlist.Contains(cleanName)) return true;

        if (userCustomAllowlist != null &&
            (userCustomAllowlist.Contains(cleanName) ||
             userCustomAllowlist.Contains(Path.GetFileNameWithoutExtension(cleanName))))
        {
            return true;
        }

        return false;
    }
}
