using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

public sealed class TransactionResource : Resource
{
    public TransactionAttributes Attributes { get; set; } = null!;
    public TransactionRelationships? Relationships { get; set; }
}

public sealed class TransactionRelationships
{
    public TransactionCategoryRelationship? Category { get; set; }
    public TransactionTagsRelationship? Tags { get; set; }
    public TransactionAccountRelationship? Account { get; set; }
    public TransactionAccountRelationship? TransferAccount { get; set; }
    public TransactionParentCategoryRelationship? ParentCategory { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TransactionParentCategoryRelationship
{
    public CategoryResourceIdentifier? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TransactionCategoryRelationship
{
    public CategoryResourceIdentifier? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TransactionTagsRelationship
{
    public List<Resource> Data { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TransactionAccountRelationship
{
    public Resource? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class TransactionAttributes
{
    /// <summary>HELD, SETTLED</summary>
    public string Status { get; set; } = null!;
    public string? RawText { get; set; } = null!;
    public string Description { get; set; } = null!;
    public string? Message { get; set; } = null!;
    public MoneyObject Amount { get; set; } = null!;
    public MoneyObject? ForeignAmount { get; set; } = null!;
    public RoundUpObject? RoundUp { get; set; }
    public CardPurchaseMethodObject? CardPurchaseMethod { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SettledAt { get; set; }
    public string? TransactionType { get; set; }
    public NoteObject? Note { get; set; }
    public bool IsCategorizable { get; set; }
    public PerformingCustomerObject? PerformingCustomer { get; set; }
    /// <summary>App-only <c>up://transaction/...</c> link to this transaction in the Up app.</summary>
    [JsonPropertyName("deepLinkURL")]
    public string? DeepLinkUrl { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>A round-up applied to a purchase. Up takes it from the account balance together with the purchase but
/// does not list it as a transaction of its own.</summary>
public sealed class RoundUpObject
{
    /// <summary>Negative, like any outgoing amount.</summary>
    public MoneyObject Amount { get; set; } = null!;
    public MoneyObject? BoostPortion { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class PerformingCustomerObject
{
    public string DisplayName { get; set; } = null!;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class CardPurchaseMethodObject
{
    public string Method { get; set; } = null!;
    public string? CardNumberSuffix { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
