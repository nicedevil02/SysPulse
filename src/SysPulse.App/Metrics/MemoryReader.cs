using System.Runtime.InteropServices;
using SysPulse.App.Native;

namespace SysPulse.App.Metrics;

public readonly record struct MemoryMetrics(
    double RamPercent,
    ulong UsedBytes,
    ulong TotalBytes,
    ulong AvailableBytes,
    ulong CommitTotalBytes,
    ulong CommitLimitBytes,
    ulong SystemCacheBytes,
    uint HandleCount,
    uint ProcessCount,
    uint ThreadCount
);

/// <summary>
/// Reads physical and virtual memory metrics using GlobalMemoryStatusEx and GetPerformanceInfo.
/// </summary>
public sealed class MemoryReader
{
    private MEMORYSTATUSEX _memStatus;

    public MemoryReader()
    {
        _memStatus = new MEMORYSTATUSEX
        {
            dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>()
        };
    }

    public MemoryMetrics ReadMemory()
    {
        ulong totalPhys = 0;
        ulong availPhys = 0;
        ulong usedPhys = 0;
        double ramPercent = 0.0;

        if (Win32Perf.GlobalMemoryStatusEx(ref _memStatus))
        {
            totalPhys = _memStatus.ullTotalPhys;
            availPhys = _memStatus.ullAvailPhys;
            usedPhys = (totalPhys >= availPhys) ? (totalPhys - availPhys) : 0;
            ramPercent = (totalPhys > 0) ? (100.0 * usedPhys / totalPhys) : 0.0;
        }

        ulong commitTotal = 0;
        ulong commitLimit = 0;
        ulong systemCache = 0;
        uint handleCount = 0;
        uint processCount = 0;
        uint threadCount = 0;

        if (Win32Perf.GetPerformanceInfo(out var perfInfo, (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>()))
        {
            ulong pageSize = (ulong)perfInfo.PageSize;
            commitTotal = (ulong)perfInfo.CommitTotal * pageSize;
            commitLimit = (ulong)perfInfo.CommitLimit * pageSize;
            systemCache = (ulong)perfInfo.SystemCache * pageSize;
            handleCount = perfInfo.HandleCount;
            processCount = perfInfo.ProcessCount;
            threadCount = perfInfo.ThreadCount;
        }

        return new MemoryMetrics(
            RamPercent: Math.Clamp(ramPercent, 0.0, 100.0),
            UsedBytes: usedPhys,
            TotalBytes: totalPhys,
            AvailableBytes: availPhys,
            CommitTotalBytes: commitTotal,
            CommitLimitBytes: commitLimit,
            SystemCacheBytes: systemCache,
            HandleCount: handleCount,
            ProcessCount: processCount,
            ThreadCount: threadCount
        );
    }
}
