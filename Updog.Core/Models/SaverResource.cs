using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

/// <summary>An Up Saver (spec <c>SaverResource</c>). Its <see cref="SaverAttributes.Balance"/> equals the balance of
/// the linked account, see <see cref="SaverRelationships"/>.</summary>
public sealed class SaverResource : Resource
{
    public SaverAttributes Attributes { get; set; } = null!;
    public SaverRelationships? Relationships { get; set; }
}

public sealed class SaverAttributes
{
    /// <summary>See <see cref="SaverTypes"/>.</summary>
    public string SaverType { get; set; } = null!;
    /// <summary>See <see cref="AccountOwnershipTypes"/>.</summary>
    public string OwnershipType { get; set; } = null!;
    public MoneyObject Balance { get; set; } = null!;
    /// <summary>Start of this saver's lifecycle (see docs/up-api.md "Saver lifecycles").</summary>
    public DateTimeOffset CreatedAt { get; set; }
    public SaverInfoObject SaverInfo { get; set; } = null!;

    // Type-specific objects are null unless saverType matches. Their fields are unverified against real data,
    // so they are all nullable to keep one unexpected value from failing the whole list.
    public MaybuyInfoObject? MaybuyInfo { get; set; }
    public SaveUpInfoObject? SaveUpInfo { get; set; }
    public EssentialsInfoObject? EssentialsInfo { get; set; }
    public HomeDepositInfoObject? HomeDepositInfo { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>Fields shared by every saver type.</summary>
public sealed class SaverInfoObject
{
    public string Name { get; set; } = null!;
    /// <summary>Null when no goal is set.</summary>
    public MoneyObject? GoalAmount { get; set; }
    /// <summary>Null when no goal date is set.</summary>
    public DateOnly? GoalDate { get; set; }
    /// <summary>Null when no goal is set.</summary>
    public MoneyObject? AmountToReachGoal { get; set; }
    /// <summary>Stored icon token (sample: <c>:sunny:</c>).</summary>
    public string IconType { get; set; } = null!;
    public bool Locked { get; set; }
    public bool RoundUpsEnabled { get; set; }
    public bool AutoTransferEnabled { get; set; }
    public bool AutoTransferPaused { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class SaverRelationships
{
    /// <summary>The account this saver lives on. <c>Data.Id</c> is the account id (not the saver id).</summary>
    public SaverAccountRelationship? Account { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public sealed class SaverAccountRelationship
{
    public Resource? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>Present when <c>saverType</c> is <see cref="SaverTypes.MaybeBuy"/>.</summary>
public sealed class MaybuyInfoObject
{
    public string? Url { get; set; }
    public MoneyObject? Price { get; set; }
    public int? Installments { get; set; }
    /// <summary>See <see cref="InstallmentFrequencies"/>.</summary>
    public string? InstallmentFrequency { get; set; }
    public MoneyObject? InstallmentAmount { get; set; }
    /// <summary>See <see cref="MaybuyStatuses"/>.</summary>
    public string? Status { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? SavedAt { get; set; }
    public DateTimeOffset? BoughtAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int? CompletedInstallments { get; set; }
    public int? RemainingInstallments { get; set; }
    public MoneyObject? RemainingAmount { get; set; }
    public DateTimeOffset? NextScheduledAt { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>Present when <c>saverType</c> is <see cref="SaverTypes.SaveUp1000"/>.</summary>
public sealed class SaveUpInfoObject
{
    public DateTimeOffset? StartedAt { get; set; }
    public int? Level { get; set; }
    public int? Streak { get; set; }
    public bool? SaveToStart { get; set; }
    public bool? Complete { get; set; }
    public DateTimeOffset? PausedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? LeftAt { get; set; }
    public DateTimeOffset? FirstSaveMadeAt { get; set; }
    public MoneyObject? TotalSaved { get; set; }
    /// <summary>Proportion of challenge amounts completed. Scale not stated in the spec [unverified].</summary>
    public double? PercentageComplete { get; set; }
    public DateTimeOffset? EstimatedCompletionAt { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>Present when <c>saverType</c> is <see cref="SaverTypes.Essentials"/>.</summary>
public sealed class EssentialsInfoObject
{
    /// <summary>See <see cref="EssentialsSaverStates"/>.</summary>
    public string? State { get; set; }
    public DateTimeOffset? StateUpdatedAt { get; set; }
    public MoneyObject? MinimumSavingsAmount { get; set; }
    public MoneyObject? NextMinimumSavingsAmount { get; set; }
    public bool? DynamicAutoTransfersEnabled { get; set; }
    public bool? ManualAutoTransfersEnabled { get; set; }
    /// <summary>See <see cref="AutomatedSavingsMethods"/>.</summary>
    public string? AutomatedSavingsMethod { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

/// <summary>Present when <c>saverType</c> is <see cref="SaverTypes.HomeDeposit"/>.</summary>
public sealed class HomeDepositInfoObject
{
    public MoneyObject? PropertyPrice { get; set; }
    public int? DepositPercentage { get; set; }
    public MoneyObject? DepositAmount { get; set; }
    public bool? IncludeStampDutyInCosts { get; set; }
    /// <summary>Combined balance of linked external savings.</summary>
    public MoneyObject? ExternalSavings { get; set; }
    /// <summary>Saver balance plus <see cref="ExternalSavings"/>.</summary>
    public MoneyObject? TotalSavings { get; set; }
    public MoneyObject? RemainingGoalAmount { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}
