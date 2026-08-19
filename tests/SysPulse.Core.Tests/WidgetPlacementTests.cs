using SysPulse.Core.Layout;
using Xunit;

namespace SysPulse.Core.Tests;

public class WidgetPlacementTests
{
    [Fact]
    public void ApplyEdgeSnap_WithinThreshold_SnapsToLeftAndTop()
    {
        var workArea = new Rect(0, 0, 1920, 1040);
        int w = 150;
        int h = 80;

        // Position near left edge (5px away, threshold is 12px)
        var pos = WidgetPlacement.ApplyEdgeSnap(5, 7, w, h, workArea, snapThreshold: 12);
        Assert.Equal(0, pos.X);
        Assert.Equal(0, pos.Y);
    }

    [Fact]
    public void ApplyEdgeSnap_BeyondThreshold_DoesNotSnap()
    {
        var workArea = new Rect(0, 0, 1920, 1040);
        int w = 150;
        int h = 80;

        // Position 25px away from left edge (> 12px)
        var pos = WidgetPlacement.ApplyEdgeSnap(25, 30, w, h, workArea, snapThreshold: 12);
        Assert.Equal(25, pos.X);
        Assert.Equal(30, pos.Y);
    }

    [Fact]
    public void ValidateOrReset_OutOfBounds_ResetsToDefault()
    {
        var workArea = new Rect(0, 0, 1920, 1040);
        int w = 150;
        int h = 80;

        // Negative coordinate far out of screen
        var pos = WidgetPlacement.ValidateOrReset(-500, -500, w, h, workArea, isMonitorAvailable: true);
        var expectedDefault = WidgetPlacement.GetDefaultPosition(workArea, w, h);

        Assert.Equal(expectedDefault.X, pos.X);
        Assert.Equal(expectedDefault.Y, pos.Y);
    }
}
