using SysPulse.Core.Metrics;
using Xunit;

namespace SysPulse.Core.Tests;

public class CpuCalculatorTests
{
    [Fact]
    public void CalculateTotalCpu_NormalDeltas_ReturnsCorrectPercentage()
    {
        var calc = new CpuCalculator();

        // Baseline: Idle=1000, Kernel=2000 (includes idle), User=1000
        calc.CalculateTotalCpu(1000, 2000, 1000, 10_000_000);

        // Next tick: Idle=1500 (dIdle=500), Kernel=3000 (dKernel=1000), User=2000 (dUser=1000)
        // dTotal = 1000 + 1000 = 2000
        // dBusy = 2000 - 500 = 1500
        // cpu% = 100 * 1500 / 2000 = 75.0%
        double cpu = calc.CalculateTotalCpu(1500, 3000, 2000, 20_000_000);

        Assert.Equal(75.0, cpu, 2);
    }

    [Fact]
    public void CalculateTotalCpu_ZeroDeltaTotal_ReturnsPreviousValue()
    {
        var calc = new CpuCalculator();
        calc.CalculateTotalCpu(1000, 2000, 1000);
        double first = calc.CalculateTotalCpu(1500, 3000, 2000); // 75.0%

        // Zero delta
        double second = calc.CalculateTotalCpu(1500, 3000, 2000);
        Assert.Equal(first, second);
    }

    [Fact]
    public void CalculateTotalCpu_IdleGreaterThanTotal_DiscardsAnomaly()
    {
        var calc = new CpuCalculator();
        calc.CalculateTotalCpu(1000, 2000, 1000);
        double first = calc.CalculateTotalCpu(1500, 3000, 2000); // 75.0%

        // Anomaly: dIdle = 2000, dKernel = 1000, dUser = 500 -> dTotal = 1500 < dIdle
        double anomaly = calc.CalculateTotalCpu(3500, 4000, 2500);

        Assert.Equal(first, anomaly);
    }

    [Fact]
    public void CalculateTotalCpu_SleepGapExceeded_ResetsBaseline()
    {
        var calc = new CpuCalculator();
        // 100ns units: 10_000 per ms. 1000ms = 10_000_000
        calc.CalculateTotalCpu(1000, 2000, 1000, interruptTime: 10_000_000, expectedIntervalMs: 1000);

        // Gap of 5000ms (50_000_000 ticks) > 2 * 1000ms
        double result = calc.CalculateTotalCpu(5000, 10000, 5000, interruptTime: 60_000_000, expectedIntervalMs: 1000);

        // Should reset baseline and return last known valid percentage without spike
        Assert.Equal(0.0, result);
    }

    [Fact]
    public void CalculateTotalCpu_ClampsBetweenZeroAndOneHundred()
    {
        var calc = new CpuCalculator();
        calc.CalculateTotalCpu(1000, 1000, 0);

        // 100% busy
        double full = calc.CalculateTotalCpu(1000, 2000, 1000);
        Assert.InRange(full, 0.0, 100.0);
    }

    [Fact]
    public void CalculateCoreCpu_CalculatesCorrectly()
    {
        // dKernel=100 (incl idle), dUser=100, dIdle=50 -> dTotal=200, dBusy=150 -> 75%
        double cpu = CpuCalculator.CalculateCoreCpu(100, 100, 50);
        Assert.Equal(75.0, cpu);
    }

    [Fact]
    public void CalculateProcessCpu_CalculatesWithinCapacity()
    {
        // 4 cores, wall clock = 1000 ticks. Process ticks = 1000 ticks -> 100 * 1000 / (1000 * 4) = 25%
        double cpu = CpuCalculator.CalculateProcessCpu(500, 500, 1000, 4);
        Assert.Equal(25.0, cpu);
    }
}
