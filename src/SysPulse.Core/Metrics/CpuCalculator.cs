namespace SysPulse.Core.Metrics;

/// <summary>
/// Pure mathematical engine for CPU utilization deltas, wraparound, anomaly detection,
/// and sleep/resume gap handling.
/// </summary>
public sealed class CpuCalculator
{
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private ulong _prevInterruptTime;
    private double _lastCpuPercent;
    private bool _hasBaseline;

    /// <summary>
    /// Resets the baseline state. Used after anomalies, counter resets, or sleep/resume.
    /// </summary>
    public void Reset()
    {
        _prevIdle = 0;
        _prevKernel = 0;
        _prevUser = 0;
        _prevInterruptTime = 0;
        _hasBaseline = false;
    }

    /// <summary>
    /// Calculates total CPU percentage from system times.
    /// </summary>
    /// <param name="rawIdle">Raw idle time ticks (100ns units).</param>
    /// <param name="rawKernel">Raw kernel time ticks (includes idle).</param>
    /// <param name="rawUser">Raw user time ticks.</param>
    /// <param name="interruptTime">Unbiased interrupt time (100ns units) for sleep detection.</param>
    /// <param name="expectedIntervalMs">Expected sampling interval in milliseconds.</param>
    /// <returns>CPU utilization percentage in range [0.0, 100.0].</returns>
    public double CalculateTotalCpu(
        ulong rawIdle,
        ulong rawKernel,
        ulong rawUser,
        ulong interruptTime = 0,
        uint expectedIntervalMs = 1000)
    {
        if (!_hasBaseline)
        {
            _prevIdle = rawIdle;
            _prevKernel = rawKernel;
            _prevUser = rawUser;
            _prevInterruptTime = interruptTime;
            _hasBaseline = true;
            return _lastCpuPercent;
        }

        // Sleep / resume gap detection
        if (interruptTime > 0 && _prevInterruptTime > 0 && expectedIntervalMs > 0)
        {
            // 100ns ticks to ms: 10,000 ticks per ms
            ulong elapsedMs = (interruptTime >= _prevInterruptTime)
                ? (interruptTime - _prevInterruptTime) / 10_000UL
                : 0;

            if (elapsedMs > (ulong)expectedIntervalMs * 2)
            {
                // Gap exceeded 2x sampling interval (e.g. system was sleeping or heavily stalled)
                Reset();
                _prevIdle = rawIdle;
                _prevKernel = rawKernel;
                _prevUser = rawUser;
                _prevInterruptTime = interruptTime;
                _hasBaseline = true;
                return _lastCpuPercent;
            }
        }

        // Handle counter overflow or backward jump
        if (rawKernel < _prevKernel || rawUser < _prevUser || rawIdle < _prevIdle)
        {
            Reset();
            _prevIdle = rawIdle;
            _prevKernel = rawKernel;
            _prevUser = rawUser;
            _prevInterruptTime = interruptTime;
            _hasBaseline = true;
            return _lastCpuPercent;
        }

        ulong dKernel = rawKernel - _prevKernel;
        ulong dUser = rawUser - _prevUser;
        ulong dIdle = rawIdle - _prevIdle;

        _prevIdle = rawIdle;
        _prevKernel = rawKernel;
        _prevUser = rawUser;
        _prevInterruptTime = interruptTime;

        // Note: Windows GetSystemTimes includes idle time inside kernel time
        ulong dTotal = dKernel + dUser;

        if (dTotal == 0)
        {
            return _lastCpuPercent;
        }

        if (dIdle > dTotal)
        {
            // Anomaly: Idle cannot exceed total time (dKernel + dUser)
            Reset();
            return _lastCpuPercent;
        }

        ulong dBusy = dTotal - dIdle;
        double cpuPercent = (100.0 * dBusy) / dTotal;

        // Clamp to [0, 100]
        if (cpuPercent < 0.0) cpuPercent = 0.0;
        else if (cpuPercent > 100.0) cpuPercent = 100.0;

        _lastCpuPercent = cpuPercent;
        return cpuPercent;
    }

    /// <summary>
    /// Computes CPU utilization percentage for a single core given deltas.
    /// </summary>
    public static double CalculateCoreCpu(ulong dKernel, ulong dUser, ulong dIdle)
    {
        ulong dTotal = dKernel + dUser;
        if (dTotal == 0) return 0.0;
        if (dIdle > dTotal) return 0.0;

        ulong dBusy = dTotal - dIdle;
        double percent = (100.0 * dBusy) / dTotal;
        return Math.Clamp(percent, 0.0, 100.0);
    }

    /// <summary>
    /// Computes CPU utilization percentage for a specific process.
    /// </summary>
    public static double CalculateProcessCpu(
        ulong dKernelTimeTicks,
        ulong dUserTimeTicks,
        ulong dWallClockTicks,
        int logicalProcessorCount)
    {
        if (dWallClockTicks == 0 || logicalProcessorCount <= 0) return 0.0;

        ulong dProcessTicks = dKernelTimeTicks + dUserTimeTicks;
        double totalCapacity = (double)dWallClockTicks * logicalProcessorCount;
        double percent = (100.0 * dProcessTicks) / totalCapacity;
        return Math.Clamp(percent, 0.0, 100.0);
    }
}
