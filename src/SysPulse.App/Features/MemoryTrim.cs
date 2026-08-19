using System.Runtime.InteropServices;
using SysPulse.App.Metrics;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Focus;
using SysPulse.Core.Format;
using SysPulse.Core.I18n;

namespace SysPulse.App.Features;

public readonly record struct MemoryTrimResult(
    bool Success,
    ulong BytesTrimmed,
    string HonestSummary,
    string ErrorMessage
);

/// <summary>
/// Advanced Working Set trimming with honest cost evaluation and user acknowledgment enforcement.
/// </summary>
public static class MemoryTrim
{
    private static DateTime _lastTrimUtc = DateTime.MinValue;
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    public static MemoryTrimResult Execute(bool isAcknowledged)
    {
        if (!isAcknowledged)
        {
            return new MemoryTrimResult(false, 0, string.Empty, "User acknowledgment required.");
        }

        if (DateTime.UtcNow - _lastTrimUtc < Cooldown)
        {
            return new MemoryTrimResult(false, 0, string.Empty, "Memory trim is on cooldown (10s).");
        }

        _lastTrimUtc = DateTime.UtcNow;

        var memReader = new MemoryReader();
        var before = memReader.ReadMemory();

        using var procReader = new ProcessReader();
        var processes = procReader.ReadProcesses();

        ulong totalWorkingSetBefore = 0;
        foreach (var p in processes)
        {
            totalWorkingSetBefore += p.WorkingSetBytes;
        }

        int trimmedCount = 0;
        foreach (var proc in processes)
        {
            if (FocusPolicy.IsBlocked(proc.ProcessId, proc.Name))
            {
                continue;
            }

            nint hProc = Win32.OpenProcess(Win32.PROCESS_SET_QUOTA | Win32.PROCESS_QUERY_INFORMATION, false, proc.ProcessId);
            if (hProc != 0)
            {
                try
                {
                    if (Win32.K32EmptyWorkingSet(hProc))
                    {
                        trimmedCount++;
                    }
                }
                finally
                {
                    Win32.CloseHandle(hProc);
                }
            }
        }

        var after = memReader.ReadMemory();

        ulong freedBytes = (after.AvailableBytes > before.AvailableBytes)
            ? (after.AvailableBytes - before.AvailableBytes)
            : 0;

        Span<char> bytesSpan = stackalloc char[32];
        int len = ValueFormatter.FormatBytes(bytesSpan, freedBytes);
        string freedStr = bytesSpan[..len].ToString();

        string netEffectKey = (freedBytes > 100 * 1024 * 1024)
            ? "NetEffectLikelyPositive"
            : (freedBytes > 10 * 1024 * 1024)
                ? "NetEffectNeutral"
                : "NetEffectLikelyNegative";

        string netEffectText = Strings.Get(netEffectKey);
        string summary = Strings.Format("MemoryTrimHonestCost", freedStr, netEffectText);

        Log.Info($"Memory trim executed across {trimmedCount} processes. {summary}");

        return new MemoryTrimResult(true, freedBytes, summary, string.Empty);
    }
}
