namespace SysPulse.Core.Format;

public enum MetricSeverity
{
    Normal = 0,
    Warning = 1,
    Critical = 2
}

/// <summary>
/// Configurable thresholds and accessibility helpers for metric severity levels.
/// </summary>
public static class Thresholds
{
    public const double DefaultWarningPercent = 60.0;
    public const double DefaultCriticalPercent = 85.0;

    /// <summary>
    /// Evaluates severity level for a given percentage.
    /// </summary>
    public static MetricSeverity GetSeverity(
        double percent,
        double warningThreshold = DefaultWarningPercent,
        double criticalThreshold = DefaultCriticalPercent)
    {
        if (percent >= criticalThreshold) return MetricSeverity.Critical;
        if (percent >= warningThreshold) return MetricSeverity.Warning;
        return MetricSeverity.Normal;
    }

    /// <summary>
    /// Gets a non-color bar level (1 to 4 bars) for accessibility.
    /// </summary>
    public static int GetBarLevel(double percent)
    {
        if (percent >= 85.0) return 4;
        if (percent >= 60.0) return 3;
        if (percent >= 30.0) return 2;
        return 1;
    }

    /// <summary>
    /// Returns default 32-bit BGR/BGRA color values for Win32 GDI brushes.
    /// </summary>
    public static uint GetColorBgra(
        MetricSeverity severity,
        uint normalColor = 0xFF4CAF50,    // Green (0xAARRGGBB) -> In BGRA: B=0x50, G=0xAF, R=0x4C, A=0xFF
        uint warningColor = 0xFFFFC107,   // Amber
        uint criticalColor = 0xFFF44336)  // Red
    {
        return severity switch
        {
            MetricSeverity.Critical => criticalColor,
            MetricSeverity.Warning => warningColor,
            _ => normalColor
        };
    }
}
