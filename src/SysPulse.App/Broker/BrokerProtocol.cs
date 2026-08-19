using System.Text.Json.Serialization;

namespace SysPulse.App.Broker;

public sealed class BrokerRequest
{
    [JsonPropertyName("command")]
    public string Command { get; set; } = string.Empty;

    [JsonPropertyName("pid")]
    public uint ProcessId { get; set; }

    [JsonPropertyName("createTime")]
    public long ProcessCreateTimeUtcTicks { get; set; }

    [JsonPropertyName("priorityClass")]
    public uint PriorityClass { get; set; }

    [JsonPropertyName("powerSchemeGuid")]
    public string? PowerSchemeGuid { get; set; }

    [JsonPropertyName("pids")]
    public List<uint>? ProcessIds { get; set; }
}

public sealed class BrokerResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("data")]
    public string? Data { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(BrokerRequest))]
[JsonSerializable(typeof(BrokerResponse))]
public partial class BrokerJsonContext : JsonSerializerContext
{
}
