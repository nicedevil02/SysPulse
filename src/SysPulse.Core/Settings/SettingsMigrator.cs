using System.Text.Json;

namespace SysPulse.Core.Settings;

/// <summary>
/// Handles schema validation, corrupt file recovery, and migration of user configuration.
/// </summary>
public static class SettingsMigrator
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>
    /// Deserializes settings safely. Returns default settings if JSON is invalid or corrupt.
    /// </summary>
    public static (AppSettings Settings, bool WasMigratedOrRecovered) LoadFromJson(string? jsonContent)
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return (new AppSettings(), false);
        }

        try
        {
            var settings = JsonSerializer.Deserialize(jsonContent, AppSettingsJsonContext.Default.AppSettings);
            if (settings == null)
            {
                return (new AppSettings(), true);
            }

            bool migrated = false;
            if (settings.SchemaVersion != CurrentSchemaVersion)
            {
                // Future migrations go here
                settings.SchemaVersion = CurrentSchemaVersion;
                migrated = true;
            }

            return (settings, migrated);
        }
        catch (JsonException)
        {
            // Corrupt file - return defaults and mark as recovered
            return (new AppSettings(), true);
        }
    }

    /// <summary>
    /// Serializes settings to JSON string while preserving unknown fields.
    /// </summary>
    public static string SerializeToJson(AppSettings settings)
    {
        settings.SchemaVersion = CurrentSchemaVersion;
        return JsonSerializer.Serialize(settings, AppSettingsJsonContext.Default.AppSettings);
    }
}
