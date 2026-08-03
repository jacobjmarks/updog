using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

/// <summary>Captures the exact JSON text the API returned for a <typeparamref name="T"/> element into
/// <see cref="Resource.RawJson"/>, in addition to normal property mapping. Register one instance per
/// concrete resource type - a reflection-based <see cref="JsonConverterFactory"/> would not be safe under
/// the IL trimming this Blazor WebAssembly app publishes with.</summary>
public sealed class RawJsonCapturingConverter<T> : JsonConverter<T> where T : Resource
{
    // Options are typically long-lived singletons, so caching the "inner" options per instance avoids
    // rebuilding it (and its converter list) for every single resource element deserialized.
    private static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> InnerOptionsCache = [];

    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var rawJson = document.RootElement.GetRawText();

        var result = document.RootElement.Deserialize<T>(WithoutThisConverter(options));
        result?.RawJson = rawJson;
        return result;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, WithoutThisConverter(options));

    // Deserializing/serializing T with this converter removed avoids infinite recursion back into it.
    private static JsonSerializerOptions WithoutThisConverter(JsonSerializerOptions options) =>
        InnerOptionsCache.GetValue(options, o =>
        {
            var clone = new JsonSerializerOptions(o);
            foreach (var converter in clone.Converters.OfType<RawJsonCapturingConverter<T>>().ToList())
                clone.Converters.Remove(converter);
            return clone;
        });
}

