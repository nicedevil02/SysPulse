using SysPulse.Core.Format;
using Xunit;

namespace SysPulse.Core.Tests;

public class ValueFormatterTests
{
    [Fact]
    public void FormatPercent_LatinDigits_FormatsCorrectly()
    {
        Span<char> buffer = stackalloc char[32];

        int len = ValueFormatter.FormatPercent(buffer, 75.4, usePersianDigits: false, decimals: 0);
        Assert.Equal("75%", buffer[..len].ToString());

        len = ValueFormatter.FormatPercent(buffer, 99.8, usePersianDigits: false, decimals: 1);
        Assert.Equal("99.8%", buffer[..len].ToString());
    }

    [Fact]
    public void FormatPercent_PersianDigits_ConvertsNumerals()
    {
        Span<char> buffer = stackalloc char[32];

        int len = ValueFormatter.FormatPercent(buffer, 85.0, usePersianDigits: true, decimals: 0);
        Assert.Equal("۸۵%", buffer[..len].ToString());
    }

    [Fact]
    public void FormatBytes_FormatsVariousUnits()
    {
        Span<char> buffer = stackalloc char[32];

        // 500 B
        int len = ValueFormatter.FormatBytes(buffer, 500);
        Assert.Equal("500 B", buffer[..len].ToString());

        // 2 MB
        len = ValueFormatter.FormatBytes(buffer, 2 * 1024 * 1024);
        Assert.Equal("2.0 MB", buffer[..len].ToString());

        // 16 GB
        len = ValueFormatter.FormatBytes(buffer, 16UL * 1024 * 1024 * 1024);
        Assert.Equal("16.0 GB", buffer[..len].ToString());
    }

    [Fact]
    public void FormatRate_FormatsCorrectly()
    {
        Span<char> buffer = stackalloc char[32];

        int len = ValueFormatter.FormatRate(buffer, 10.5 * 1024 * 1024);
        Assert.Equal("10.5 MB/s", buffer[..len].ToString());
    }
}
