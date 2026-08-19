using SysPulse.Core.Format;
using SysPulse.Core.Metrics;
using Xunit;

namespace SysPulse.Core.Tests;

public class AllocationTests
{
    [Fact]
    public void SteadyStateMetricFormatting_ZeroAllocations()
    {
        var cpuCalc = new CpuCalculator();
        var rateCalc = new RateCalculator();
        var ringBuffer = new RingBuffer<double>(120);

        // Warm up JIT and static constructs
        cpuCalc.CalculateTotalCpu(1000, 2000, 1000);
        rateCalc.CalculateRate(1000, 1000, 1000);
        Span<char> span = stackalloc char[64];
        ValueFormatter.FormatPercent(span, 50.0);
        ValueFormatter.FormatBytes(span, 1024 * 1024);
        ValueFormatter.FormatRate(span, 1024 * 1024);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        long startBytes = GC.GetAllocatedBytesForCurrentThread();

        // Perform steady-state iteration
        double cpu = cpuCalc.CalculateTotalCpu(1500, 3000, 2000);
        double rate = rateCalc.CalculateRate(5000, 2000, 1000);
        ringBuffer.Push(cpu);

        int written1 = ValueFormatter.FormatPercent(span, cpu);
        int written2 = ValueFormatter.FormatBytes(span, 1024 * 1024 * 50);
        int written3 = ValueFormatter.FormatRate(span, rate);

        long endBytes = GC.GetAllocatedBytesForCurrentThread();
        long allocated = endBytes - startBytes;

        Assert.Equal(0, allocated);
        Assert.True(written1 > 0);
        Assert.True(written2 > 0);
        Assert.True(written3 > 0);
    }
}
