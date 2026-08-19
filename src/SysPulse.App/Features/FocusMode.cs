using System.Runtime.InteropServices;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Focus;

namespace SysPulse.App.Features;

/// <summary>
/// Reversible Focus Mode engine with transactional JSONL journal, PID reuse protection,
/// and crash recovery at startup.
/// </summary>
public static class FocusMode
{
    private static readonly string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private static bool _isActive;
    private static string? _savedPowerSchemeGuid;
    private static readonly object JournalLock = new();

    public static bool IsActive => _isActive;

    private static string GetJournalPath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(appData, "SysPulse");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "focus-journal.jsonl");
    }

    /// <summary>
    /// Checks for unfinished transaction journals from prior crashes or forced terminations,
    /// restoring all modified processes and power settings.
    /// </summary>
    public static void PerformStartupRecovery()
    {
        string path = GetJournalPath();
        if (!File.Exists(path)) return;

        Log.Info("Unfinished Focus Mode journal detected at startup. Initiating crash recovery...");

        try
        {
            string content = File.ReadAllText(path);
            var entries = FocusJournal.ParseJournal(content);

            // Replay backwards (LIFO)
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                ReplayEntry(entry);
            }

            File.Delete(path);
            Log.Info($"Successfully recovered and reverted {entries.Count} Focus Mode transactions.");
        }
        catch (Exception ex)
        {
            Log.Error($"Focus Mode startup recovery error: {ex.Message}");
        }
    }

    public static bool Enable(uint? targetAppPid = null)
    {
        if (_isActive) return true;

        string journalPath = GetJournalPath();
        lock (JournalLock)
        {
            if (File.Exists(journalPath))
            {
                File.Delete(journalPath);
            }

            try
            {
                // 1. Save and switch Power Scheme
                SaveAndSwitchPowerScheme();

                // 2. Enumerate candidate background processes
                using var processReader = new ProcessReader();
                var processes = processReader.ReadProcesses();

                uint foregroundPid = targetAppPid ?? 0;

                foreach (var proc in processes)
                {
                    if (FocusPolicy.IsFocusCandidate(proc.ProcessId, proc.Name, foregroundPid))
                    {
                        ApplyEcoQosAndLowPriority(proc.ProcessId, proc.Name, proc.CreateTimeTicks);
                    }
                }

                if (targetAppPid.HasValue && targetAppPid.Value > 4)
                {
                    BoostTargetApp(targetAppPid.Value);
                }

                _isActive = true;
                Log.Info("Focus Mode enabled successfully.");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to enable Focus Mode: {ex.Message}");
                Disable();
                return false;
            }
        }
    }

    public static void Disable()
    {
        string journalPath = GetJournalPath();
        if (!_isActive && !File.Exists(journalPath)) return;

        lock (JournalLock)
        {
            try
            {
                if (File.Exists(journalPath))
                {
                    string content = File.ReadAllText(journalPath);
                    var entries = FocusJournal.ParseJournal(content);

                    // Replay in reverse order (LIFO)
                    for (int i = entries.Count - 1; i >= 0; i--)
                    {
                        ReplayEntry(entries[i]);
                    }

                    File.Delete(journalPath);
                }

                // Restore Power Scheme. When disabling after a normal Enable() call, use the
                // in-memory saved value; crash/startup recovery restores via journal replay above.
                RestorePowerScheme();

                _isActive = false;
                Log.Info("Focus Mode disabled and all changes safely reverted.");
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to cleanly disable Focus Mode: {ex.Message}");
                _isActive = false;
            }
        }
    }

    private static void SaveAndSwitchPowerScheme()
    {
        if (Win32Perf.PowerGetActiveScheme(0, out nint pGuid) == 0 && pGuid != 0)
        {
            var currentGuid = Marshal.PtrToStructure<Guid>(pGuid);
            _savedPowerSchemeGuid = currentGuid.ToString();
            Win32Perf.LocalFree(pGuid);

            LogJournalEntry(new FocusJournalEntry
            {
                Timestamp = DateTime.UtcNow.ToString("o"),
                ProcessId = 0,
                ImageName = "PowerScheme",
                Field = "powerScheme",
                OldValue = _savedPowerSchemeGuid,
                NewValue = HighPerformanceGuid
            });

            if (Guid.TryParse(HighPerformanceGuid, out var highPerfGuid))
            {
                Win32Perf.PowerSetActiveScheme(0, in highPerfGuid);
            }
        }
    }

    private static void RestorePowerScheme()
    {
        if (!string.IsNullOrEmpty(_savedPowerSchemeGuid) && Guid.TryParse(_savedPowerSchemeGuid, out var origGuid))
        {
            Win32Perf.PowerSetActiveScheme(0, in origGuid);
            _savedPowerSchemeGuid = null;
        }
    }

    private static void ApplyEcoQosAndLowPriority(uint pid, string imageName, ulong createTimeTicks)
    {
        nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_INFORMATION | Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == 0) return;

        try
        {
            // Verify creation timestamp
            if (!Win32.GetProcessTimes(hProc, out ulong cTime, out _, out _, out _)) return;
            long actualCreateTime = (long)cTime;

            // Log EcoQoS change before applying
            LogJournalEntry(new FocusJournalEntry
            {
                Timestamp = DateTime.UtcNow.ToString("o"),
                ProcessId = pid,
                ImageName = imageName,
                ProcessCreateTimeUtcTicks = actualCreateTime,
                Field = "ecoQos",
                OldValue = "Disabled",
                NewValue = "Enabled"
            });

            var throttling = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                ControlMask = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_EXECUTION_SPEED
            };
            Win32.SetProcessInformation(hProc, Win32.ProcessPowerThrottling, in throttling, (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());

            // Log Priority change
            LogJournalEntry(new FocusJournalEntry
            {
                Timestamp = DateTime.UtcNow.ToString("o"),
                ProcessId = pid,
                ImageName = imageName,
                ProcessCreateTimeUtcTicks = actualCreateTime,
                Field = "priority",
                OldValue = Win32.NORMAL_PRIORITY_CLASS.ToString(),
                NewValue = Win32.IDLE_PRIORITY_CLASS.ToString()
            });

            Win32.SetPriorityClass(hProc, Win32.IDLE_PRIORITY_CLASS);
        }
        finally
        {
            Win32.CloseHandle(hProc);
        }
    }

    private static void BoostTargetApp(uint pid)
    {
        nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_INFORMATION | Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == 0) return;

        try
        {
            if (Win32.GetProcessTimes(hProc, out ulong cTime, out _, out _, out _))
            {
                LogJournalEntry(new FocusJournalEntry
                {
                    Timestamp = DateTime.UtcNow.ToString("o"),
                    ProcessId = pid,
                    ImageName = "TargetApp",
                    ProcessCreateTimeUtcTicks = (long)cTime,
                    Field = "priority",
                    OldValue = Win32.NORMAL_PRIORITY_CLASS.ToString(),
                    NewValue = Win32.ABOVE_NORMAL_PRIORITY_CLASS.ToString()
                });

                Win32.SetPriorityClass(hProc, Win32.ABOVE_NORMAL_PRIORITY_CLASS);
            }
        }
        finally
        {
            Win32.CloseHandle(hProc);
        }
    }

    private static void ReplayEntry(FocusJournalEntry entry)
    {
        if (entry.Field == "powerScheme")
        {
            if (Guid.TryParse(entry.OldValue, out var guid))
            {
                Win32Perf.PowerSetActiveScheme(0, in guid);
            }
            return;
        }

        if (entry.ProcessId <= 4) return;

        nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_INFORMATION | Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, entry.ProcessId);
        if (hProc == 0) return; // Process already terminated

        try
        {
            if (Win32.GetProcessTimes(hProc, out ulong cTime, out _, out _, out _))
            {
                if (!FocusJournal.CanReplayEntry(entry, (long)cTime))
                {
                    // PID reused by a different process - skip
                    return;
                }

                if (entry.Field == "priority" && uint.TryParse(entry.OldValue, out uint origPriority))
                {
                    Win32.SetPriorityClass(hProc, origPriority);
                }
                else if (entry.Field == "ecoQos")
                {
                    var throttling = new PROCESS_POWER_THROTTLING_STATE
                    {
                        Version = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                        ControlMask = PROCESS_POWER_THROTTLING_STATE.PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                        StateMask = 0 // Disable EcoQoS
                    };
                    Win32.SetProcessInformation(hProc, Win32.ProcessPowerThrottling, in throttling, (uint)Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
                }
            }
        }
        finally
        {
            Win32.CloseHandle(hProc);
        }
    }

    private static void LogJournalEntry(FocusJournalEntry entry)
    {
        try
        {
            string journalPath = GetJournalPath();
            string line = FocusJournal.SerializeEntry(entry) + Environment.NewLine;

            using var fs = new FileStream(journalPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 1024, FileOptions.WriteThrough);
            using var writer = new StreamWriter(fs);
            writer.Write(line);
            writer.Flush();
            fs.Flush(true); // FlushFileBuffers
        }
        catch (Exception ex)
        {
            Log.Warn($"Failed to flush journal entry: {ex.Message}");
        }
    }
}
