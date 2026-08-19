using System.Runtime.InteropServices;
using SysPulse.App.Native;
using SysPulse.App.Runtime;
using SysPulse.Core.Metrics;

namespace SysPulse.App.Metrics;

public readonly record struct NetworkMetrics(
    double RecvBytesPerSec,
    double SentBytesPerSec
);

/// <summary>
/// Reads active network interface throughput via GetIfTable2 and GetIfEntry2.
/// </summary>
public sealed class NetworkReader
{
    private readonly List<ulong> _cachedLuids = new(8);
    private readonly RateCalculator _recvRateCalc = new();
    private readonly RateCalculator _sentRateCalc = new();
    private DateTime _lastEnumerationUtc = DateTime.MinValue;
    private MIB_IF_ROW2 _rowBuffer;

    public unsafe NetworkMetrics ReadNetworkMetrics()
    {
        try
        {
            if ((DateTime.UtcNow - _lastEnumerationUtc).TotalSeconds >= 30 || _cachedLuids.Count == 0)
            {
                EnumerateInterfaces();
            }

            ulong totalRecv = 0;
            ulong totalSent = 0;

            for (int i = 0; i < _cachedLuids.Count; i++)
            {
                _rowBuffer.InterfaceLuid = _cachedLuids[i];
                _rowBuffer.InterfaceIndex = 0;

                if (Win32Perf.GetIfEntry2(ref _rowBuffer) == 0)
                {
                    if (_rowBuffer.OperStatus == 1) // IfOperStatusUp
                    {
                        totalRecv += _rowBuffer.InOctets;
                        totalSent += _rowBuffer.OutOctets;
                    }
                }
            }

            Win32.QueryPerformanceCounter(out long currentTicks);
            Win32.QueryPerformanceFrequency(out long frequency);

            double recvRate = _recvRateCalc.CalculateRate(totalRecv, currentTicks, frequency);
            double sentRate = _sentRateCalc.CalculateRate(totalSent, currentTicks, frequency);

            return new NetworkMetrics(
                RecvBytesPerSec: recvRate,
                SentBytesPerSec: sentRate
            );
        }
        catch (Exception ex)
        {
            Log.Warn($"ReadNetworkMetrics exception: {ex.Message}");
            return new NetworkMetrics(0, 0);
        }
    }

    public unsafe void EnumerateInterfaces()
    {
        _cachedLuids.Clear();
        _lastEnumerationUtc = DateTime.UtcNow;

        if (Win32Perf.GetIfTable2(out nint tablePtr) != 0 || tablePtr == 0)
        {
            return;
        }

        try
        {
            // First 4 bytes is NumEntries
            int numEntries = Marshal.ReadInt32(tablePtr);
            int rowSize = sizeof(MIB_IF_ROW2);
            byte* currentPtr = (byte*)tablePtr + 8;

            for (int i = 0; i < numEntries; i++)
            {
                MIB_IF_ROW2* pRow = (MIB_IF_ROW2*)currentPtr;

                // Type 24 is IF_TYPE_SOFTWARE_LOOPBACK
                if (pRow->Type != 24 && pRow->OperStatus == 1)
                {
                    _cachedLuids.Add(pRow->InterfaceLuid);
                }

                currentPtr += rowSize;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Network interface enumeration failed: {ex.Message}");
        }
        finally
        {
            Win32Perf.FreeMibTable(tablePtr);
        }
    }
}
