using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Metrics;

public readonly record struct DiskMetrics(
    double ReadBytesPerSec,
    double WriteBytesPerSec,
    double ActivityPercent
);

/// <summary>
/// Reads disk throughput and activity percentage from PhysicalDrive devices without requiring elevation.
/// </summary>
public sealed class DiskReader : IDisposable
{
    private readonly nint[] _driveHandles = new nint[16];
    private readonly RateCalculator _readRateCalc = new();
    private readonly RateCalculator _writeRateCalc = new();
    private ulong _prevIdleTime;
    private ulong _prevQueryTime;
    private bool _initialized;

    public void Initialize()
    {
        if (_initialized) return;

        for (int i = 0; i < _driveHandles.Length; i++)
        {
            string path = $"\\\\.\\PhysicalDrive{i}";
            nint h = Win32Perf.CreateFileW(
                path,
                0, // dwDesiredAccess = 0 allows query without admin
                Win32Perf.FILE_SHARE_READ | Win32Perf.FILE_SHARE_WRITE,
                0,
                Win32Perf.OPEN_EXISTING,
                Win32Perf.FILE_ATTRIBUTE_NORMAL,
                0);

            if (h != 0 && h != new nint(-1))
            {
                _driveHandles[i] = h;
            }
            else
            {
                _driveHandles[i] = 0;
            }
        }

        _initialized = true;
    }

    public DiskMetrics ReadDiskMetrics()
    {
        if (!_initialized)
        {
            Initialize();
        }

        ulong totalReadBytes = 0;
        ulong totalWriteBytes = 0;
        ulong totalIdleTime = 0;
        ulong totalQueryTime = 0;

        uint perfStructSize = (uint)Marshal.SizeOf<DISK_PERFORMANCE>();

        for (int i = 0; i < _driveHandles.Length; i++)
        {
            nint h = _driveHandles[i];
            if (h == 0) continue;

            if (Win32Perf.DeviceIoControl(
                h,
                Win32Perf.IOCTL_DISK_PERFORMANCE,
                0,
                0,
                out var perf,
                perfStructSize,
                out _,
                0))
            {
                totalReadBytes += (ulong)perf.BytesRead;
                totalWriteBytes += (ulong)perf.BytesWritten;
                totalIdleTime += (ulong)perf.IdleTime;
                totalQueryTime += (ulong)perf.QueryTime;
            }
            else
            {
                int err = Marshal.GetLastPInvokeError();
                // 5 = ERROR_ACCESS_DENIED
                if (err == 5)
                {
                    Log.LogPInvokeErrorOnce($"PhysicalDrive{i}_IoControl", err);
                    Win32.CloseHandle(h);
                    _driveHandles[i] = 0;
                }
            }
        }

        Win32.QueryPerformanceCounter(out long currentTicks);
        Win32.QueryPerformanceFrequency(out long frequency);

        double readRate = _readRateCalc.CalculateRate(totalReadBytes, currentTicks, frequency);
        double writeRate = _writeRateCalc.CalculateRate(totalWriteBytes, currentTicks, frequency);

        double activityPercent = 0.0;
        if (_prevQueryTime > 0 && totalQueryTime > _prevQueryTime)
        {
            ulong dIdle = totalIdleTime >= _prevIdleTime ? (totalIdleTime - _prevIdleTime) : 0;
            ulong dQuery = totalQueryTime - _prevQueryTime;
            activityPercent = RateCalculator.CalculateDiskActivityPercent(dIdle, dQuery);
        }

        _prevIdleTime = totalIdleTime;
        _prevQueryTime = totalQueryTime;

        return new DiskMetrics(
            ReadBytesPerSec: readRate,
            WriteBytesPerSec: writeRate,
            ActivityPercent: activityPercent
        );
    }

    public void Dispose()
    {
        for (int i = 0; i < _driveHandles.Length; i++)
        {
            if (_driveHandles[i] != 0)
            {
                Win32.CloseHandle(_driveHandles[i]);
                _driveHandles[i] = 0;
            }
        }
        _initialized = false;
    }
}
