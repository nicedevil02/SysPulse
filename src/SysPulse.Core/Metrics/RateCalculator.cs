namespace SysPulse.Core.Metrics;

/// <summary>
/// Calculates throughput rates (bytes/second) and activity percentages for network and disk I/O.
/// Automatically detects counter resets and zero/negative delta time intervals.
/// </summary>
public sealed class RateCalculator
{
    private ulong _prevBytes;
    private long _prevTimestampTicks;
    private bool _hasBaseline;

    public void Reset()
    {
        _prevBytes = 0;
        _prevTimestampTicks = 0;
        _hasBaseline = false;
    }

    /// <summary>
    /// Calculates rate in units/sec given a monotonic counter and high-resolution timestamp.
    /// </summary>
    public double CalculateRate(ulong currentBytes, long currentTimestampTicks, long ticksPerSecond)
    {
        if (ticksPerSecond <= 0) return 0.0;

        if (!_hasBaseline)
        {
            _prevBytes = currentBytes;
            _prevTimestampTicks = currentTimestampTicks;
            _hasBaseline = true;
            return 0.0;
        }

        long dTimeTicks = currentTimestampTicks - _prevTimestampTicks;
        if (dTimeTicks <= 0)
        {
            return 0.0;
        }

        // Counter reset detection (e.g. network interface reset, overflow, or reconnect)
        if (currentBytes < _prevBytes)
        {
            _prevBytes = currentBytes;
            _prevTimestampTicks = currentTimestampTicks;
            return 0.0;
        }

        ulong dBytes = currentBytes - _prevBytes;
        _prevBytes = currentBytes;
        _prevTimestampTicks = currentTimestampTicks;

        double dSeconds = (double)dTimeTicks / ticksPerSecond;
        return dBytes / dSeconds;
    }

    /// <summary>
    /// Computes disk activity percentage from query time and idle time deltas.
    /// activity% = 100 * (1 - dIdleTime / dQueryTime)
    /// </summary>
    public static double CalculateDiskActivityPercent(ulong dIdleTime, ulong dQueryTime)
    {
        if (dQueryTime == 0) return 0.0;
        if (dIdleTime >= dQueryTime) return 0.0;

        double fraction = 1.0 - ((double)dIdleTime / dQueryTime);
        double percent = fraction * 100.0;
        return Math.Clamp(percent, 0.0, 100.0);
    }
}
