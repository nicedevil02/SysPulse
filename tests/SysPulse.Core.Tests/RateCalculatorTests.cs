using SysPulse.Core.Metrics;
using Xunit;

namespace SysPulse.Core.Tests;

public class RateCalculatorTests
{
    [Fact]
    public void CalculateRate_NormalThroughput_ReturnsCorrectRate()
    {
        var calc = new RateCalculator();
        long freq = 1_000_000; // 1MHz ticks

        // Baseline
        calc.CalculateRate(10_000, 1_000_000, freq);

        // 1 second later, 50,000 bytes transferred -> rate = 40,000 B/s
        double rate = calc.CalculateRate(50_000, 2_000_000, freq);

        Assert.Equal(40_000.0, rate);
    }

    [Fact]
    public void CalculateRate_CounterReset_ResetsBaselineAndReturnsZero()
    {
        var calc = new RateCalculator();
        long freq = 1_000_000;

        calc.CalculateRate(50_000, 1_000_000, freq);

        // Counter reset / interface restarted (current < previous)
        double rate = calc.CalculateRate(1_000, 2_000_000, freq);

        Assert.Equal(0.0, rate);
    }

    [Fact]
    public void CalculateRate_ZeroTimeDelta_ReturnsZero()
    {
        var calc = new RateCalculator();
        long freq = 1_000_000;

        calc.CalculateRate(10_000, 1_000_000, freq);
        double rate = calc.CalculateRate(20_000, 1_000_000, freq); // same timestamp

        Assert.Equal(0.0, rate);
    }

    [Fact]
    public void CalculateDiskActivityPercent_ComputesProperly()
    {
        // Query time = 1000, Idle time = 200 -> (1 - 200/1000) * 100 = 80%
        double act = RateCalculator.CalculateDiskActivityPercent(200, 1000);
        Assert.Equal(80.0, act, 2);

        // Fully idle
        double idle = RateCalculator.CalculateDiskActivityPercent(1000, 1000);
        Assert.Equal(0.0, idle);

        // Zero query time
        double zero = RateCalculator.CalculateDiskActivityPercent(0, 0);
        Assert.Equal(0.0, zero);
    }
}
