namespace SysPulse.App.Metrics;

/// <summary>
/// Classifies raw process executables into user-friendly names, descriptions, and app types.
/// </summary>
public static class AppClassifier
{
    private static readonly Dictionary<string, (string FriendlyName, string CategoryFa, string CategoryEn, bool IsUserApp)> _knownApps =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["chrome.exe"] = ("Google Chrome", "مرورگر وب", "Web Browser", true),
            ["msedge.exe"] = ("Microsoft Edge", "مرورگر وب", "Web Browser", true),
            ["firefox.exe"] = ("Mozilla Firefox", "مرورگر وب", "Web Browser", true),
            ["brave.exe"] = ("Brave Browser", "مرورگر وب", "Web Browser", true),
            ["code.exe"] = ("Visual Studio Code", "ویرایشگر کد", "Code Editor", true),
            ["devenv.exe"] = ("Visual Studio", "محیط توسعه", "IDE", true),
            ["spotify.exe"] = ("Spotify", "پخش موسیقی", "Music Player", true),
            ["telegram.exe"] = ("Telegram Desktop", "پیام‌رسان", "Messenger", true),
            ["discord.exe"] = ("Discord", "ارتباط و اجتماع", "Chat & Voice", true),
            ["notion.exe"] = ("Notion", "یادداشت و بهره‌وری", "Notes & Productivity", true),
            ["figma.exe"] = ("Figma", "طراحی رابط کاربری", "UI Design", true),
            ["explorer.exe"] = ("Windows Explorer", "مدیریت فایل‌ها", "File Manager", true),
            ["windowsterminal.exe"] = ("Windows Terminal", "خط فرمان", "Terminal", true),
            ["cmd.exe"] = ("Command Prompt", "خط فرمان", "Terminal", true),
            ["powershell.exe"] = ("PowerShell", "خط فرمان", "PowerShell", true),
            ["pwsh.exe"] = ("PowerShell 7", "خط فرمان", "PowerShell", true),
            ["snippingtool.exe"] = ("Snipping Tool", "ابزار سیستم", "System Utility", true),
            ["systemsettings.exe"] = ("Settings", "تنظیمات ویندوز", "Windows Settings", true),
            ["taskmgr.exe"] = ("Task Manager", "مدیریت سیستم", "Task Manager", true),
            ["obs64.exe"] = ("OBS Studio", "ضبط و پخش زنده", "Broadcasting", true),
            ["steam.exe"] = ("Steam", "بازی و سرگرمی", "Gaming", true),
            ["vlc.exe"] = ("VLC Media Player", "پخش‌کننده ویدیو", "Media Player", true),
            ["postman.exe"] = ("Postman", "تست API", "API Client", true),
            ["docker desktop.exe"] = ("Docker Desktop", "کانتینر و توسعه", "Containers", true),
            ["antigravity.exe"] = ("Antigravity", "دستیار هوش مصنوعی", "AI Assistant", true),
        };

    public static (string FriendlyName, string Category, bool IsUserApp) Classify(string processName, bool isPersian)
    {
        string key = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName : processName + ".exe";

        if (_knownApps.TryGetValue(key, out var info))
        {
            return (info.FriendlyName, isPersian ? info.CategoryFa : info.CategoryEn, info.IsUserApp);
        }

        // Clean up name
        string cleanName = processName;
        if (cleanName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            cleanName = cleanName[..^4];
        }

        // Determine if system process
        bool isSystem = IsSystemProcess(cleanName);
        string cat = isSystem ? (isPersian ? "پردازه سیستمی" : "System Service") : (isPersian ? "برنامه کاربردی" : "Application");

        return (cleanName, cat, !isSystem);
    }

    private static bool IsSystemProcess(string name)
    {
        string lower = name.ToLowerInvariant();
        return lower is "system" or "system idle process" or "svchost" or "dwm" or "csrss" or "smss"
            or "services" or "lsass" or "wininit" or "winlogon" or "fontdrvhost" or "sihost"
            or "ctfmon" or "searchhost" or "startmenuexperiencehost" or "shellexperiencehost"
            or "audiodg" or "spoolsv" or "wlanext" or "conhost" or "runtimebroker" or "taskhostw";
    }
}
