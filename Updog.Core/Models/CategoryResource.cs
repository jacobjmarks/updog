using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

public sealed class CategoryResource : Resource
{
    public CategoryAttributes Attributes { get; set; } = null!;
    public CategoryRelationships? Relationships { get; set; }
}

public sealed class CategoryAttributes
{
    public string Name { get; set; } = null!;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CategoryRelationships
{
    public CategoryParentRelationship? Parent { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CategoryParentRelationship
{
    public CategoryResourceIdentifier? Data { get; set; }
}

public sealed class CategoryResourceIdentifier
{
    public string Type { get; set; } = null!;
    public string Id { get; set; } = null!;
}

/// <summary>Response envelope for the non-paginated GET /categories endpoint.</summary>
public sealed class CategoriesResponse
{
    public List<CategoryResource> Data { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
