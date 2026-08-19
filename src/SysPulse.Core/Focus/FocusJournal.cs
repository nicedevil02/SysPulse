using System.Text.Json;
using System.Text.Json.Serialization;

namespace SysPulse.Core.Focus;

public sealed record FocusJournalEntry
{
    [JsonPropertyName("ts")]
    public string Timestamp { get; init; } = string.Empty;

    [JsonPropertyName("pid")]
    public uint ProcessId { get; init; }

    [JsonPropertyName("image")]
    public string ImageName { get; init; } = string.Empty;

    [JsonPropertyName("createTime")]
    public long ProcessCreateTimeUtcTicks { get; init; }

    [JsonPropertyName("field")]
    public string Field { get; init; } = string.Empty;

    [JsonPropertyName("oldValue")]
    public string OldValue { get; init; } = string.Empty;

    [JsonPropertyName("newValue")]
    public string NewValue { get; init; } = string.Empty;
}

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(FocusJournalEntry))]
[JsonSerializable(typeof(List<FocusJournalEntry>))]
public partial class FocusJournalJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Transaction journal for reversible Focus Mode modifications.
/// </summary>
public static class FocusJournal
{
    /// <summary>
    /// Parses JSONL content into entries, skipping malformed lines safely.
    /// </summary>
    public static List<FocusJournalEntry> ParseJournal(string jsonlContent)
    {
        var entries = new List<FocusJournalEntry>();
        if (string.IsNullOrWhiteSpace(jsonlContent)) return entries;

        using var reader = new StringReader(jsonlContent);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            line = line.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            try
            {
                var entry = JsonSerializer.Deserialize(line, FocusJournalJsonContext.Default.FocusJournalEntry);
                if (entry != null)
                {
                    entries.Add(entry);
                }
            }
            catch (JsonException)
            {
                // Corrupted line - skip gracefully
            }
        }

        return entries;
    }

    /// <summary>
    /// Serializes a single journal entry to a JSON line.
    /// </summary>
    public static string SerializeEntry(FocusJournalEntry entry)
    {
        return JsonSerializer.Serialize(entry, FocusJournalJsonContext.Default.FocusJournalEntry);
    }

    /// <summary>
    /// Checks whether an entry is safe to rollback by verifying creation timestamp (preventing PID reuse hazard).
    /// </summary>
    public static bool CanReplayEntry(FocusJournalEntry entry, long currentProcessCreateTimeUtcTicks)
    {
        if (entry.ProcessId <= 4) return false;
        if (entry.ProcessCreateTimeUtcTicks <= 0) return false;

        // Creation times must match exactly (PID reuse protection)
        return entry.ProcessCreateTimeUtcTicks == currentProcessCreateTimeUtcTicks;
    }
}
