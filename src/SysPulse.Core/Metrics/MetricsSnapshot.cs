namespace SysPulse.Core.Metrics;

/// <summary>
/// Immutable snapshot of system performance metrics.
/// Zero-allocation, double-buffered across thread boundaries.
/// </summary>
public readonly record struct MetricsSnapshot(
    double CpuPercent,
    double RamPercent,
    ulong RamUsedBytes,
    ulong RamTotalBytes,
    ulong RamAvailableBytes,
    ulong CommitTotalBytes,
    ulong CommitLimitBytes,
    ulong SystemCacheBytes,
    uint HandleCount,
    uint ProcessCount,
    uint ThreadCount,
    double DiskReadBytesPerSec,
    double DiskWriteBytesPerSec,
    double DiskActivityPercent,
    double NetworkRecvBytesPerSec,
    double NetworkSentBytesPerSec,
    long TimestampUtcTicks
)
{
    public static readonly MetricsSnapshot Empty = new(
        CpuPercent: 0,
        RamPercent: 0,
        RamUsedBytes: 0,
        RamTotalBytes: 0,
        RamAvailableBytes: 0,
        CommitTotalBytes: 0,
        CommitLimitBytes: 0,
        SystemCacheBytes: 0,
        HandleCount: 0,
        ProcessCount: 0,
        ThreadCount: 0,
        DiskReadBytesPerSec: 0,
        DiskWriteBytesPerSec: 0,
        DiskActivityPercent: 0,
        NetworkRecvBytesPerSec: 0,
        NetworkSentBytesPerSec: 0,
        TimestampUtcTicks: 0
    );
}
