using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Community.PowerToys.Run.Plugin.CanIUse.Models;

public class AgentUsage
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("usage_global")]
    public Dictionary<string, decimal> UsageGlobal { get; set; } = new();

    [JsonPropertyName("versions")]
    public List<string?> Versions { get; set; } = new();
}
