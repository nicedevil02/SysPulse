using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Metrics;

/// <summary>
/// Dedicated background sampler thread using Win32 waitable timers with coalescing and robust sleep fallback.
/// Publishes immutable MetricsSnapshot instances via lock-free double-buffering.
/// </summary>
public sealed class MetricsSampler : IDisposable
{
    private readonly Thread _samplerThread;
    private readonly CancellationTokenSource _cts = new();
    private nint _targetHwnd;
    private readonly CpuReader _cpuReader = new();
    private readonly MemoryReader _memoryReader = new();
    private readonly DiskReader _diskReader = new();
    private readonly NetworkReader _networkReader = new();

    private readonly MetricsSnapshot[] _snapshots = [MetricsSnapshot.Empty, MetricsSnapshot.Empty];
    private int _currentSnapshotIndex;

    private volatile bool _isPaused;
    private uint _intervalMs = 1000;

    public MetricsSnapshot CurrentSnapshot
    {
        get
        {
            int idx = Volatile.Read(ref _currentSnapshotIndex);
            return _snapshots[idx];
        }
    }

    public uint IntervalMs
    {
        get => _intervalMs;
        set => _intervalMs = Math.Clamp(value, 500u, 10000u);
    }

    public bool IsPaused
    {
        get => _isPaused;
        set => _isPaused = value;
    }

    public MetricsSampler(nint targetHwnd)
    {
        _targetHwnd = targetHwnd;
        _samplerThread = new Thread(SamplerLoop)
        {
            Name = "SysPulse_MetricsSampler",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal
        };
    }

    public void SetTargetHwnd(nint hwnd)
    {
        _targetHwnd = hwnd;
    }

    public void Start()
    {
        _samplerThread.Start();
    }

    private void SamplerLoop()
    {
        const uint TIMER_ALL_ACCESS = 0x001F0003;
        const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;

        nint hTimer = Win32.CreateWaitableTimerExW(0, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
        if (hTimer == 0)
        {
            hTimer = Win32.CreateWaitableTimerExW(0, null, 0, TIMER_ALL_ACCESS);
        }

        try
        {
            while (!_cts.IsCancellationRequested)
            {
                if (_isPaused)
                {
                    Thread.Sleep(500);
                    continue;
                }

                uint interval = _intervalMs;
                long dueTime = -(long)interval * 10_000L; // 100ns units (relative)

                bool timerFired = false;
                if (hTimer != 0 && Win32.SetWaitableTimerEx(hTimer, in dueTime, 0, 0, 0, 0, 50))
                {
                    uint waitRes = Win32.WaitForSingleObject(hTimer, interval + 500);
                    if (waitRes == 0) // WAIT_OBJECT_0
                    {
                        timerFired = true;
                    }
                }

                // If waitable timer failed or was not satisfied, sleep for exact interval
                if (!timerFired)
                {
                    Thread.Sleep((int)interval);
                }

                if (_cts.IsCancellationRequested) break;

                // Sample all metrics
                double cpu = _cpuReader.ReadTotalCpu(interval);
                var mem = _memoryReader.ReadMemory();
                var disk = _diskReader.ReadDiskMetrics();
                var net = _networkReader.ReadNetworkMetrics();

                var snapshot = new MetricsSnapshot(
                    CpuPercent: cpu,
                    RamPercent: mem.RamPercent,
                    RamUsedBytes: mem.UsedBytes,
                    RamTotalBytes: mem.TotalBytes,
                    RamAvailableBytes: mem.AvailableBytes,
                    CommitTotalBytes: mem.CommitTotalBytes,
                    CommitLimitBytes: mem.CommitLimitBytes,
                    SystemCacheBytes: mem.SystemCacheBytes,
                    HandleCount: mem.HandleCount,
                    ProcessCount: mem.ProcessCount,
                    ThreadCount: mem.ThreadCount,
                    DiskReadBytesPerSec: disk.ReadBytesPerSec,
                    DiskWriteBytesPerSec: disk.WriteBytesPerSec,
                    DiskActivityPercent: disk.ActivityPercent,
                    NetworkRecvBytesPerSec: net.RecvBytesPerSec,
                    NetworkSentBytesPerSec: net.SentBytesPerSec,
                    TimestampUtcTicks: DateTime.UtcNow.Ticks
                );

                int currIdx = Volatile.Read(ref _currentSnapshotIndex);
                int nextIdx = 1 - currIdx;
                _snapshots[nextIdx] = snapshot;
                Volatile.Write(ref _currentSnapshotIndex, nextIdx);

                if (_targetHwnd != 0)
                {
                    Win32.PostMessageW(_targetHwnd, Win32.WM_APP_METRICS, 0, 0);
                }
            }
        }
        finally
        {
            if (hTimer != 0)
            {
                Win32.CloseHandle(hTimer);
            }
            _diskReader.Dispose();
        }
    }

    public void ResetBaselines()
    {
        _cpuReader.Reset();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_samplerThread.IsAlive)
        {
            int joinTimeoutMs = (int)Math.Clamp(_intervalMs + 1_500u, 2_000u, 12_000u);
            if (!_samplerThread.Join(joinTimeoutMs))
            {
                return;
            }
        }
        _cts.Dispose();
    }
}
