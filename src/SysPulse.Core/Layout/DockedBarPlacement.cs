namespace SysPulse.Core.Layout;

public enum TaskbarEdge
{
    Left = 0,
    Top = 1,
    Right = 2,
    Bottom = 3
}

public readonly record struct Rect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public bool IsEmpty => Width <= 0 || Height <= 0;
}

public readonly record struct Point(int X, int Y);

public readonly record struct DockedBarPlacementResult(
    int X,
    int Y,
    int Width,
    int Height,
    bool IsVisible
);

/// <summary>
/// Pure layout calculation for the experimental DockedBar attached to the Windows Taskbar.
/// </summary>
public static class DockedBarPlacement
{
    /// <summary>
    /// Calculates the screen bounds for DockedBar based on taskbar geometry.
    /// </summary>
    public static DockedBarPlacementResult Calculate(
        Rect taskbarRect,
        TaskbarEdge edge,
        Rect? trayNotifyRect,
        int barWidth,
        int barHeight,
        int manualOffsetX = 0,
        int manualOffsetY = 0,
        bool isRtl = false)
    {
        if (taskbarRect.IsEmpty || barWidth <= 0 || barHeight <= 0)
        {
            return new DockedBarPlacementResult(0, 0, 0, 0, false);
        }

        int x;
        int y;

        switch (edge)
        {
            case TaskbarEdge.Bottom:
            case TaskbarEdge.Top:
                // Horizontal taskbar
                y = (edge == TaskbarEdge.Bottom)
                    ? taskbarRect.Top + (taskbarRect.Height - barHeight) / 2
                    : taskbarRect.Top + (taskbarRect.Height - barHeight) / 2;

                if (trayNotifyRect.HasValue && !trayNotifyRect.Value.IsEmpty)
                {
                    Rect tray = trayNotifyRect.Value;
                    if (isRtl)
                    {
                        // In RTL (or Persian locale), system tray is on the left
                        x = tray.Right + 8 + manualOffsetX;
                    }
                    else
                    {
                        // In LTR, system tray is on the right
                        x = tray.Left - barWidth - 8 + manualOffsetX;
                    }
                }
                else
                {
                    // Fallback when TrayNotifyWnd is not accessible (e.g. Windows 11 XAML taskbar)
                    x = isRtl
                        ? taskbarRect.Left + 20 + manualOffsetX
                        : taskbarRect.Right - barWidth - 20 + manualOffsetX;
                }
                break;

            case TaskbarEdge.Left:
            case TaskbarEdge.Right:
                // Vertical taskbar
                x = (edge == TaskbarEdge.Left)
                    ? taskbarRect.Left + (taskbarRect.Width - barWidth) / 2
                    : taskbarRect.Right - barWidth - (taskbarRect.Width - barWidth) / 2;

                if (trayNotifyRect.HasValue && !trayNotifyRect.Value.IsEmpty)
                {
                    Rect tray = trayNotifyRect.Value;
                    y = tray.Top - barHeight - 8 + manualOffsetY;
                }
                else
                {
                    y = taskbarRect.Bottom - barHeight - 20 + manualOffsetY;
                }
                break;

            default:
                x = taskbarRect.Right - barWidth - 20;
                y = taskbarRect.Top + 4;
                break;
        }

        y += manualOffsetY;

        return new DockedBarPlacementResult(x, y, barWidth, barHeight, true);
    }
}
