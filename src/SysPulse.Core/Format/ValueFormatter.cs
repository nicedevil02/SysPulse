using System.Globalization;

namespace SysPulse.Core.Format;

/// <summary>
/// High-performance, zero-allocation string formatter writing directly to Span&lt;char&gt;.
/// Supports Persian and Latin numerals.
/// </summary>
public static class ValueFormatter
{
    private static readonly string[] ByteUnits = ["B", "KB", "MB", "GB", "TB", "PB"];
    private static readonly string[] RateUnits = ["B/s", "KB/s", "MB/s", "GB/s", "TB/s"];

    /// <summary>
    /// Formats a percentage value (e.g. "45%" or "45.2%") into destination span.
    /// </summary>
    public static int FormatPercent(
        Span<char> destination,
        double percent,
        bool usePersianDigits = false,
        int decimals = 0)
    {
        if (destination.IsEmpty) return 0;

        int written = 0;
        if (decimals <= 0)
        {
            int rounded = (int)Math.Round(percent, MidpointRounding.AwayFromZero);
            if (!rounded.TryFormat(destination, out written, default, CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }
        else
        {
            // Format with decimals
            Span<char> formatSpan = stackalloc char[4];
            formatSpan[0] = 'F';
            decimals.TryFormat(formatSpan[1..], out int fmtWritten, default, CultureInfo.InvariantCulture);

            if (!percent.TryFormat(destination, out written, formatSpan[..(fmtWritten + 1)], CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }

        if (written < destination.Length)
        {
            destination[written++] = '%';
        }

        if (usePersianDigits)
        {
            ConvertToPersianDigits(destination[..written]);
        }

        return written;
    }

    /// <summary>
    /// Formats byte quantities (e.g. "128 MB", "1.45 GB") into destination span.
    /// </summary>
    public static int FormatBytes(
        Span<char> destination,
        ulong bytes,
        bool usePersianDigits = false)
    {
        if (destination.IsEmpty) return 0;

        double size = bytes;
        int unitIndex = 0;

        while (size >= 1024.0 && unitIndex < ByteUnits.Length - 1)
        {
            size /= 1024.0;
            unitIndex++;
        }

        int written;
        if (unitIndex == 0 || size >= 100.0)
        {
            int rounded = (int)Math.Round(size, MidpointRounding.AwayFromZero);
            if (!rounded.TryFormat(destination, out written, default, CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }
        else if (size >= 1.0)
        {
            if (!size.TryFormat(destination, out written, "F1", CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }
        else
        {
            if (!size.TryFormat(destination, out written, "F2", CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }

        string unit = ByteUnits[unitIndex];
        if (written + 1 + unit.Length <= destination.Length)
        {
            destination[written++] = ' ';
            unit.AsSpan().CopyTo(destination[written..]);
            written += unit.Length;
        }

        if (usePersianDigits)
        {
            ConvertToPersianDigits(destination[..written]);
        }

        return written;
    }

    /// <summary>
    /// Formats transfer rate (e.g. "12.4 MB/s") into destination span.
    /// </summary>
    public static int FormatRate(
        Span<char> destination,
        double bytesPerSec,
        bool usePersianDigits = false)
    {
        if (destination.IsEmpty) return 0;

        double size = Math.Max(0.0, bytesPerSec);
        int unitIndex = 0;

        while (size >= 1024.0 && unitIndex < RateUnits.Length - 1)
        {
            size /= 1024.0;
            unitIndex++;
        }

        int written;
        if (unitIndex == 0 || size >= 100.0)
        {
            int rounded = (int)Math.Round(size, MidpointRounding.AwayFromZero);
            if (!rounded.TryFormat(destination, out written, default, CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }
        else if (size >= 1.0)
        {
            if (!size.TryFormat(destination, out written, "F1", CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }
        else
        {
            if (!size.TryFormat(destination, out written, "F2", CultureInfo.InvariantCulture))
            {
                return 0;
            }
        }

        string unit = RateUnits[unitIndex];
        if (written + 1 + unit.Length <= destination.Length)
        {
            destination[written++] = ' ';
            unit.AsSpan().CopyTo(destination[written..]);
            written += unit.Length;
        }

        if (usePersianDigits)
        {
            ConvertToPersianDigits(destination[..written]);
        }

        return written;
    }

    /// <summary>
    /// In-place conversion of ASCII Latin digits to Persian digits (۰-۹).
    /// </summary>
    public static void ConvertToPersianDigits(Span<char> text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c >= '0' && c <= '9')
            {
                text[i] = (char)('\u06F0' + (c - '0'));
            }
        }
    }
}
