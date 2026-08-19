using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SysPulse.Core.Settings;

public enum TrayMode
{
    Split = 0,
    Combined = 1
}

public enum WidgetDisplayMode
{
    Compact = 0,
    Standard = 1,
    Graph = 2
}

public sealed class AppSettings
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("trayMode")]
    public TrayMode TrayMode { get; set; } = TrayMode.Split;

    [JsonPropertyName("warningThresholdPercent")]
    public double WarningThresholdPercent { get; set; } = 60.0;

    [JsonPropertyName("criticalThresholdPercent")]
    public double CriticalThresholdPercent { get; set; } = 85.0;

    [JsonPropertyName("samplingIntervalMs")]
    public uint SamplingIntervalMs { get; set; } = 1000;

    [JsonPropertyName("showWidget")]
    public bool ShowWidget { get; set; } = false;

    [JsonPropertyName("widgetMode")]
    public WidgetDisplayMode WidgetMode { get; set; } = WidgetDisplayMode.Standard;

    [JsonPropertyName("widgetX")]
    public int WidgetX { get; set; } = -1;

    [JsonPropertyName("widgetY")]
    public int WidgetY { get; set; } = -1;

    [JsonPropertyName("showDockedBar")]
    public bool ShowDockedBar { get; set; } = false;

    [JsonPropertyName("dockedBarManualOffsetX")]
    public int DockedBarManualOffsetX { get; set; } = 0;

    [JsonPropertyName("dockedBarManualOffsetY")]
    public int DockedBarManualOffsetY { get; set; } = 0;

    [JsonPropertyName("language")]
    public string Language { get; set; } = "en-US";

    [JsonPropertyName("usePersianDigits")]
    public bool UsePersianDigits { get; set; } = false;

    [JsonPropertyName("matchTaskManager")]
    public bool MatchTaskManager { get; set; } = false;

    [JsonPropertyName("startWithWindows")]
    public bool StartWithWindows { get; set; } = false;

    [JsonPropertyName("memoryTrimAcknowledged")]
    public bool MemoryTrimAcknowledged { get; set; } = false;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppSettings))]
public partial class AppSettingsJsonContext : JsonSerializerContext
{
}
