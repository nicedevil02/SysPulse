using System.Collections.Concurrent;

namespace SysPulse.App.Runtime;

public enum LogLevel
{
    Info,
    Warning,
    Error
}

/// <summary>
/// Lightweight, rate-limited, circular file logger. Zero PII logging.
/// </summary>
public static class Log
{
    private static readonly object Lock = new();
    private static readonly ConcurrentDictionary<string, byte> SeenErrors = new();
    private static string? _logPath;
    private const long MaxFileSizeBytes = 1024 * 1024; // 1MB

    public static void Initialize()
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string logDir = Path.Combine(appData, "SysPulse", "logs");
            Directory.CreateDirectory(logDir);
            _logPath = Path.Combine(logDir, "syspulse.log");
        }
        catch
        {
            // Silently ignore logger initialization failures to prevent crashes
        }
    }

    public static void Info(string message) => Write(LogLevel.Info, message);
    public static void Warn(string message) => Write(LogLevel.Warning, message);
    public static void Error(string message) => Write(LogLevel.Error, message);

    /// <summary>
    /// Logs a P/Invoke error once per unique key (rate-limited).
    /// </summary>
    public static void LogPInvokeErrorOnce(string operation, int errorCode)
    {
        string key = $"{operation}:{errorCode}";
        if (SeenErrors.TryAdd(key, 0))
        {
            Warn($"P/Invoke '{operation}' failed with Win32 error code {errorCode}.");
        }
    }

    private static void Write(LogLevel level, string message)
    {
        if (_logPath == null) return;

        try
        {
            lock (Lock)
            {
                RotateIfNeeded();

                string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
                string logLine = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(_logPath, logLine);
            }
        }
        catch
        {
            // Logging failure must never crash the application
        }
    }

    private static void RotateIfNeeded()
    {
        if (_logPath == null || !File.Exists(_logPath)) return;

        try
        {
            var info = new FileInfo(_logPath);
            if (info.Length >= MaxFileSizeBytes)
            {
                string oldPath = _logPath + ".old";
                if (File.Exists(oldPath))
                {
                    File.Delete(oldPath);
                }
                File.Move(_logPath, oldPath);
            }
        }
        catch
        {
            // Ignore rotation errors
        }
    }
}
