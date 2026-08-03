using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

public class Resource
{
    public string Id { get; set; } = null!;
    public string Type { get; set; } = null!;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    /// <summary>The exact JSON text the API returned for this resource, captured by
    /// <see cref="RawJsonCapturingConverter{T}"/> during deserialization. Ignored by (de)serialization
    /// itself so it can never be populated from - or collide with - an actual API field.</summary>
    [JsonIgnore]
    public string? RawJson { get; set; }
}
