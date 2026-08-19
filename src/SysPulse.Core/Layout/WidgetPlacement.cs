namespace SysPulse.Core.Layout;

/// <summary>
/// Geometry calculations and snap-to-edge logic for the floating desktop widget.
/// </summary>
public static class WidgetPlacement
{
    public const int DefaultSnapThresholdPx = 12;

    /// <summary>
    /// Applies 12-pixel edge snapping against work area boundaries.
    /// </summary>
    public static Point ApplyEdgeSnap(
        int currentX,
        int currentY,
        int widgetWidth,
        int widgetHeight,
        Rect workArea,
        int snapThreshold = DefaultSnapThresholdPx)
    {
        int x = currentX;
        int y = currentY;

        // Snap to Left
        if (Math.Abs(x - workArea.Left) <= snapThreshold)
        {
            x = workArea.Left;
        }
        // Snap to Right
        else if (Math.Abs((x + widgetWidth) - workArea.Right) <= snapThreshold)
        {
            x = workArea.Right - widgetWidth;
        }

        // Snap to Top
        if (Math.Abs(y - workArea.Top) <= snapThreshold)
        {
            y = workArea.Top;
        }
        // Snap to Bottom
        else if (Math.Abs((y + widgetHeight) - workArea.Bottom) <= snapThreshold)
        {
            y = workArea.Bottom - widgetHeight;
        }

        return new Point(x, y);
    }

    /// <summary>
    /// Validates widget position against available monitor work areas.
    /// If invalid or off-screen, returns top-right reset position.
    /// </summary>
    public static Point ValidateOrReset(
        int savedX,
        int savedY,
        int widgetWidth,
        int widgetHeight,
        Rect primaryWorkArea,
        bool isMonitorAvailable = true)
    {
        if (!isMonitorAvailable || primaryWorkArea.IsEmpty)
        {
            return GetDefaultPosition(primaryWorkArea, widgetWidth, widgetHeight);
        }

        // Check if rectangle has reasonable intersection with work area
        bool isInside = savedX >= primaryWorkArea.Left - 50 &&
                        savedX + widgetWidth <= primaryWorkArea.Right + 50 &&
                        savedY >= primaryWorkArea.Top - 50 &&
                        savedY + widgetHeight <= primaryWorkArea.Bottom + 50;

        if (!isInside)
        {
            return GetDefaultPosition(primaryWorkArea, widgetWidth, widgetHeight);
        }

        return new Point(savedX, savedY);
    }

    public static Point GetDefaultPosition(Rect workArea, int widgetWidth, int widgetHeight)
    {
        int x = workArea.Right - widgetWidth - 24;
        int y = workArea.Top + 24;
        return new Point(Math.Max(workArea.Left, x), Math.Max(workArea.Top, y));
    }
}
