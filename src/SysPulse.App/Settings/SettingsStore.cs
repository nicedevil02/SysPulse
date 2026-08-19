using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Settings;

namespace SysPulse.App.Settings;

/// <summary>
/// Manages loading and atomic persistence of application settings.
/// Supports portable mode and corruption recovery.
/// </summary>
public static class SettingsStore
{
    private static string? _settingsFilePath;
    private static AppSettings _current = new();
    private static readonly object FileLock = new();

    public static AppSettings Current => _current;

    public static void Initialize()
    {
        _settingsFilePath = ResolveSettingsPath();
        Load();
    }

    public static void Load()
    {
        if (_settingsFilePath == null) return;

        lock (FileLock)
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    string json = File.ReadAllText(_settingsFilePath);
                    var (loaded, wasMigratedOrRecovered) = SettingsMigrator.LoadFromJson(json);
                    _current = loaded;

                    if (wasMigratedOrRecovered)
                    {
                        Log.Warn("Settings were migrated or recovered from defaults.");
                        Save();
                    }
                }
                else
                {
                    _current = new AppSettings();
                    Save();
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load settings from '{_settingsFilePath}': {ex.Message}");
                BackupCorruptFile();
                _current = new AppSettings();
            }
        }
    }

    public static void Save()
    {
        if (_settingsFilePath == null) return;

        lock (FileLock)
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsFilePath)!;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempFile = _settingsFilePath + ".tmp";
                string json = SettingsMigrator.SerializeToJson(_current);

                // Atomic write with write-through and flush
                using (var fs = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                using (var writer = new StreamWriter(fs))
                {
                    writer.Write(json);
                    writer.Flush();
                    fs.Flush(true);
                }

                // MoveFileExW with MOVEFILE_REPLACE_EXISTING (1) | MOVEFILE_WRITE_THROUGH (8)
                const uint flags = 0x00000001 | 0x00000008;
                if (!Win32.MoveFileExW(tempFile, _settingsFilePath, flags))
                {
                    File.Copy(tempFile, _settingsFilePath, true);
                    File.Delete(tempFile);
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to atomically save settings to '{_settingsFilePath}': {ex.Message}");
            }
        }
    }

    private static string ResolveSettingsPath()
    {
        try
        {
            string exeDir = AppContext.BaseDirectory;
            string portableMarker = Path.Combine(exeDir, "SysPulse.portable");

            if (File.Exists(portableMarker) && IsDirectoryWritable(exeDir))
            {
                return Path.Combine(exeDir, "SysPulse.settings.json");
            }
        }
        catch
        {
            // Fallback to LocalAppData
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string pulseDir = Path.Combine(appData, "SysPulse");
        return Path.Combine(pulseDir, "settings.json");
    }

    private static bool IsDirectoryWritable(string dirPath)
    {
        try
        {
            string testFile = Path.Combine(dirPath, Path.GetRandomFileName() + ".test");
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void BackupCorruptFile()
    {
        if (_settingsFilePath == null || !File.Exists(_settingsFilePath)) return;

        try
        {
            string badFile = _settingsFilePath + ".bad";
            if (File.Exists(badFile)) File.Delete(badFile);
            File.Move(_settingsFilePath, badFile);
        }
        catch
        {
            // Ignore backup errors
        }
    }
}
