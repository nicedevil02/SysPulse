using SysPulse.Core.Layout;
using Xunit;

namespace SysPulse.Core.Tests;

public class DockedBarPlacementTests
{
    [Fact]
    public void Calculate_BottomTaskbar_Ltr_PlacesLeftOfTray()
    {
        var taskbar = new Rect(0, 1040, 1920, 1080);
        var tray = new Rect(1700, 1040, 1920, 1080);
        int barW = 120;
        int barH = 32;

        var result = DockedBarPlacement.Calculate(
            taskbar,
            TaskbarEdge.Bottom,
            tray,
            barW,
            barH,
            manualOffsetX: 0,
            manualOffsetY: 0,
            isRtl: false);

        Assert.True(result.IsVisible);
        Assert.Equal(1700 - 120 - 8, result.X); // 1572
        Assert.Equal(1040 + (40 - 32) / 2, result.Y); // 1044
    }

    [Fact]
    public void Calculate_BottomTaskbar_Rtl_PlacesRightOfTray()
    {
        var taskbar = new Rect(0, 1040, 1920, 1080);
        var tray = new Rect(0, 1040, 220, 1080); // Tray on left in RTL
        int barW = 120;
        int barH = 32;

        var result = DockedBarPlacement.Calculate(
            taskbar,
            TaskbarEdge.Bottom,
            tray,
            barW,
            barH,
            manualOffsetX: 0,
            manualOffsetY: 0,
            isRtl: true);

        Assert.True(result.IsVisible);
        Assert.Equal(220 + 8, result.X); // 228
    }

    [Fact]
    public void Calculate_MissingTrayNotifyWnd_UsesFallbackOffset()
    {
        var taskbar = new Rect(0, 1040, 1920, 1080);
        int barW = 100;
        int barH = 30;

        var result = DockedBarPlacement.Calculate(
            taskbar,
            TaskbarEdge.Bottom,
            null,
            barW,
            barH,
            manualOffsetX: 10,
            manualOffsetY: 0,
            isRtl: false);

        Assert.True(result.IsVisible);
        Assert.Equal(1920 - 100 - 20 + 10, result.X);
    }
}
