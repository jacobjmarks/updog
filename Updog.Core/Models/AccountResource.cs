using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

public sealed class AccountResource : Resource
{
    public AccountAttributes Attributes { get; set; } = null!;
    public AccountRelationships? Relationships { get; set; }
}

public sealed class AccountAttributes
{
    public string DisplayName { get; set; } = null!;
    public string AccountType { get; set; } = null!;
    public string OwnershipType { get; set; } = null!;
    /// <summary>Set on saver accounts only; see <see cref="SaverTypes"/>. Null otherwise.</summary>
    public string? AccountSubtype { get; set; }
    public MoneyObject Balance { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class AccountRelationships
{
    public AccountSaverRelationship? Saver { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class AccountSaverRelationship
{
    public Resource? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
