using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Metrics;

public sealed class ProcessInfoItem
{
    public uint ProcessId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double CpuPercent { get; set; }
    public ulong WorkingSetBytes { get; set; }
    public ulong PrivateBytes { get; set; }
    public uint HandleCount { get; set; }
    public uint ThreadCount { get; set; }
    public ulong CreateTimeTicks { get; set; }
    public ulong ReadTransferBytes { get; set; }
    public ulong WriteTransferBytes { get; set; }
}

/// <summary>
/// High-efficiency process enumerator using NtQuerySystemInformation.
/// Converts QPC units to 100ns standard ticks and handles System Idle Process (PID 0) accurately.
/// </summary>
public sealed class ProcessReader : IDisposable
{
    private nint _buffer;
    private uint _bufferSize;
    private readonly Dictionary<uint, (ulong KernelTime, ulong UserTime)> _prevTimes = new(512);
    private readonly Dictionary<uint, (ulong ReadTransferBytes, ulong WriteTransferBytes)> _prevIo = new(512);
    private long _prevWallClockTicks;
    private readonly long _qpcFrequency;
    private readonly int _processorCount = Environment.ProcessorCount;

    public ProcessReader()
    {
        _bufferSize = 512 * 1024; // 512 KB initial
        _buffer = Marshal.AllocHGlobal((int)_bufferSize);

        if (!Win32.QueryPerformanceFrequency(out _qpcFrequency) || _qpcFrequency <= 0)
        {
            _qpcFrequency = 10_000_000L;
        }
        Win32.QueryPerformanceCounter(out _prevWallClockTicks);
    }

    public List<ProcessInfoItem> ReadProcesses()
    {
        var result = new List<ProcessInfoItem>(256);

        int status;
        uint returnLength = 0;

        while (true)
        {
            status = Win32Perf.NtQuerySystemInformation(
                Win32Perf.SystemProcessInformation,
                _buffer,
                _bufferSize,
                out returnLength);

            // 0xC0000004 = STATUS_INFO_LENGTH_MISMATCH
            if ((uint)status == 0xC0000004)
            {
                if (_bufferSize >= 8 * 1024 * 1024)
                {
                    return result;
                }
                Marshal.FreeHGlobal(_buffer);
                _bufferSize = Math.Max(returnLength + 32 * 1024, _bufferSize * 2);
                _buffer = Marshal.AllocHGlobal((int)_bufferSize);
            }
            else
            {
                break;
            }
        }

        if (status != 0)
        {
            return result;
        }

        Win32.QueryPerformanceCounter(out long currentWallClock);
        long dWallClock = currentWallClock - _prevWallClockTicks;
        _prevWallClockTicks = currentWallClock;

        // Convert QPC delta to standard 100-nanosecond units (10,000,000 units/sec)
        ulong dWallClock100ns = (_qpcFrequency > 0 && dWallClock > 0)
            ? (ulong)Math.Round((double)dWallClock * 10_000_000.0 / _qpcFrequency)
            : 0;

        var seenPids = new HashSet<uint>();

        nint currPtr = _buffer;
        while (currPtr != 0)
        {
            uint nextEntryOffset = (uint)Marshal.ReadInt32(currPtr, 0);
            uint threadCount = (uint)Marshal.ReadInt32(currPtr, 4);

            // CreateTime at offset 32 (8 bytes)
            ulong createTime = (ulong)Marshal.ReadInt64(currPtr, 32);
            // UserTime at offset 40 (8 bytes)
            ulong userTime = (ulong)Marshal.ReadInt64(currPtr, 40);
            // KernelTime at offset 48 (8 bytes)
            ulong kernelTime = (ulong)Marshal.ReadInt64(currPtr, 48);

            // ImageName UNICODE_STRING: Length (2), MaxLength (2), Buffer (8 bytes on x64)
            ushort nameLen = (ushort)Marshal.ReadInt16(currPtr, 56);
            nint nameBuf = Marshal.ReadIntPtr(currPtr, 64);

            // UniqueProcessId at offset 80 on 64-bit
            uint pid = (uint)Marshal.ReadIntPtr(currPtr, 80).ToInt64();

            string processName;
            if (pid == 0)
            {
                processName = "System Idle Process";
            }
            else if (nameLen > 0 && nameBuf != 0)
            {
                processName = Marshal.PtrToStringUni(nameBuf, nameLen / 2) ?? "Unknown";
            }
            else
            {
                processName = pid == 4 ? "System" : "Unknown";
            }

            seenPids.Add(pid);

            // HandleCount at offset 88
            uint handleCount = (uint)Marshal.ReadInt32(currPtr, 88);

            // WorkingSetPrivateSize (nuint) at offset 136
            ulong privateWorkingSet = (ulong)Marshal.ReadIntPtr(currPtr, 136).ToInt64();
            // WorkingSetSize at offset 152
            ulong workingSet = (ulong)Marshal.ReadIntPtr(currPtr, 152).ToInt64();
            // SYSTEM_PROCESS_INFORMATION ends with IO_COUNTERS on 64-bit. These offsets map to
            // ReadTransferCount and WriteTransferCount and are cumulative byte counters.
            ulong readTransferBytes = (ulong)Math.Max(0, Marshal.ReadInt64(currPtr, 200));
            ulong writeTransferBytes = (ulong)Math.Max(0, Marshal.ReadInt64(currPtr, 208));

            double cpuPercent = 0.0;
            if (pid != 0 && _prevTimes.TryGetValue(pid, out var prev))
            {
                if (kernelTime >= prev.KernelTime && userTime >= prev.UserTime && dWallClock100ns > 0)
                {
                    ulong dKernel = kernelTime - prev.KernelTime;
                    ulong dUser = userTime - prev.UserTime;
                    cpuPercent = CpuCalculator.CalculateProcessCpu(dKernel, dUser, dWallClock100ns, _processorCount);
                }
            }

            ulong readBytesPerSec = 0;
            ulong writeBytesPerSec = 0;
            if (dWallClock100ns > 0 && _prevIo.TryGetValue(pid, out var prevIo))
            {
                double elapsedSeconds = dWallClock100ns / 10_000_000.0;
                if (elapsedSeconds > 0)
                {
                    ulong dRead = readTransferBytes >= prevIo.ReadTransferBytes ? readTransferBytes - prevIo.ReadTransferBytes : 0;
                    ulong dWrite = writeTransferBytes >= prevIo.WriteTransferBytes ? writeTransferBytes - prevIo.WriteTransferBytes : 0;
                    readBytesPerSec = (ulong)Math.Round(dRead / elapsedSeconds);
                    writeBytesPerSec = (ulong)Math.Round(dWrite / elapsedSeconds);
                }
            }

            _prevTimes[pid] = (kernelTime, userTime);
            _prevIo[pid] = (readTransferBytes, writeTransferBytes);

            result.Add(new ProcessInfoItem
            {
                ProcessId = pid,
                Name = processName,
                CpuPercent = cpuPercent,
                WorkingSetBytes = workingSet > 0 ? workingSet : privateWorkingSet,
                PrivateBytes = privateWorkingSet,
                HandleCount = handleCount,
                ThreadCount = threadCount,
                CreateTimeTicks = createTime,
                ReadTransferBytes = readBytesPerSec,
                WriteTransferBytes = writeBytesPerSec
            });

            if (nextEntryOffset == 0) break;
            currPtr += (nint)nextEntryOffset;
        }

        PruneExitedProcesses(seenPids);

        return result;
    }

    private void PruneExitedProcesses(HashSet<uint> seenPids)
    {
        foreach (uint pid in _prevTimes.Keys.ToArray())
        {
            if (!seenPids.Contains(pid))
            {
                _prevTimes.Remove(pid);
                _prevIo.Remove(pid);
            }
        }
    }

    public void Dispose()
    {
        if (_buffer != 0)
        {
            Marshal.FreeHGlobal(_buffer);
            _buffer = 0;
        }
    }
}
