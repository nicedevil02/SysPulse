using SysPulse.Core.Settings;
using Xunit;

namespace SysPulse.Core.Tests;

public class SettingsMigratorTests
{
    [Fact]
    public void LoadFromJson_CorruptJson_RecoversWithDefaults()
    {
        string corruptJson = "{ invalid json content !!!";

        var (settings, wasRecovered) = SettingsMigrator.LoadFromJson(corruptJson);

        Assert.True(wasRecovered);
        Assert.NotNull(settings);
        Assert.Equal(60.0, settings.WarningThresholdPercent);
        Assert.Equal(85.0, settings.CriticalThresholdPercent);
    }

    [Fact]
    public void LoadFromJson_ValidJson_PreservesValuesAndUnknownKeys()
    {
        string validJson = """
            {
              "schemaVersion": 1,
              "trayMode": 1,
              "warningThresholdPercent": 50.0,
              "criticalThresholdPercent": 90.0,
              "customFutureOption": "preserve_this_value"
            }
            """;

        var (settings, wasRecovered) = SettingsMigrator.LoadFromJson(validJson);

        Assert.False(wasRecovered);
        Assert.Equal(TrayMode.Combined, settings.TrayMode);
        Assert.Equal(50.0, settings.WarningThresholdPercent);
        Assert.Equal(90.0, settings.CriticalThresholdPercent);

        Assert.NotNull(settings.ExtensionData);
        Assert.True(settings.ExtensionData.ContainsKey("customFutureOption"));
    }
}
