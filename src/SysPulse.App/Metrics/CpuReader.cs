using SysPulse.App.Native;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Metrics;

/// <summary>
/// Reads CPU utilization using Win32 GetSystemTimes and high-resolution interrupt time.
/// </summary>
public sealed class CpuReader
{
    private readonly CpuCalculator _calculator = new();

    public void Reset()
    {
        _calculator.Reset();
    }

    public double ReadTotalCpu(uint expectedIntervalMs = 1000)
    {
        if (!Win32.GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
        {
            return 0.0;
        }

        Win32.QueryUnbiasedInterruptTime(out ulong interruptTime);

        return _calculator.CalculateTotalCpu(idle, kernel, user, interruptTime, expectedIntervalMs);
    }
}
