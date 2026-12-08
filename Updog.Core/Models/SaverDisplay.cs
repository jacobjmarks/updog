using System.Globalization;

namespace Updog.Core.Models;

/// <summary>Progress toward a saver's goal. Money is in cents; <see cref="Fraction"/> (0..1) is for display only.</summary>
public sealed record GoalProgress(long BalanceCents, long GoalCents, long RemainingCents, double Fraction, DateOnly? GoalDate);

/// <summary>An attribute of a saver, shown as a small flag. The page maps each one to an icon.</summary>
public enum SaverFlag
{
    Locked,
    RoundUps,
    AutoTransfer,
    AutoTransferPaused,
    DynamicAutoTransfer,
    ManualAutoTransfer,
}

/// <summary>What an account row shows for its saver. <see cref="Fraction"/> is null when there is nothing to measure;
/// <see cref="GoalCents"/> is null unless the saver has a goal amount; <see cref="Emoji"/> is null when the saver's
/// icon is not a Unicode emoji. The remaining amount is not a detail: the progress bar and "of goal" figure show it.</summary>
public sealed record SaverSummary(string? Label, string? Emoji, double? Fraction, long? GoalCents, IReadOnlyList<string> Details, IReadOnlyList<SaverFlag> Flags);

/// <summary>Pure helpers for presenting savers. Joins savers to accounts and derives goal progress per product type.</summary>
public static class SaverDisplay
{
    private const string Separator = " · ";

    /// <summary>The product name for an <c>accountSubtype</c> or <c>saverType</c>. Unknown values are title-cased from
    /// their raw text; null or blank gives null.</summary>
    public static string? SubtypeLabel(string? subtype)
    {
        if (string.IsNullOrWhiteSpace(subtype))
            return null;

        return subtype switch
        {
            SaverTypes.Saver => "Saver",
            SaverTypes.MaybeBuy => "Maybuy",
            SaverTypes.SaveUp1000 => "Save Up 1000",
            SaverTypes.Essentials => "Essentials",
            SaverTypes.HomeDeposit => "Home Deposit",
            _ => Humanise(subtype),
        };
    }

    /// <summary>Maps each account id to its saver, joined on <c>account.relationships.saver.data.id == saver.id</c>.
    /// Accounts without a matching saver are absent.</summary>
    public static IReadOnlyDictionary<string, SaverResource> SaversByAccountId(
        IEnumerable<AccountResource> accounts,
        IEnumerable<SaverResource> savers)
    {
        var saversById = new Dictionary<string, SaverResource>();
        foreach (var saver in savers)
            saversById.TryAdd(saver.Id, saver);

        var result = new Dictionary<string, SaverResource>();
        foreach (var account in accounts)
        {
            var saverId = account.Relationships?.Saver?.Data?.Id;
            if (saverId is not null && saversById.TryGetValue(saverId, out var saver))
                result[account.Id] = saver;
        }

        return result;
    }

    /// <summary>The goal for savers that have one, or null when there is no positive goal or the product has no goal
    /// concept (Save Up 1000 and Essentials report a percentage or state instead; see <see cref="Summarize"/>).</summary>
    public static GoalProgress? GoalProgressOf(SaverResource saver)
    {
        var (savedCents, goalCents, remainingCents) = Amounts(saver);
        if (goalCents is not > 0 || savedCents is null)
            return null;

        var goal = goalCents.Value;
        var remaining = Math.Max(remainingCents ?? (goal - savedCents.Value), 0);
        var fraction = Math.Clamp((double)savedCents.Value / goal, 0, 1);

        return new GoalProgress(savedCents.Value, goal, remaining, fraction, saver.Attributes.SaverInfo.GoalDate);
    }

    public static SaverSummary Summarize(SaverResource saver)
    {
        var attributes = saver.Attributes;
        var info = attributes.SaverInfo;
        var details = new List<string>();
        var flags = new List<SaverFlag>();
        double? fraction = null;
        long? goalCents = null;

        if (GoalProgressOf(saver) is { } goal)
        {
            fraction = goal.Fraction;
            goalCents = goal.GoalCents;
            if (goal.GoalDate is { } goalDate)
                details.Add($"Goal by {DateText(goalDate)}");
        }

        // Essentials reports its own auto-transfer flags, so the generic auto-transfer flag is replaced by those.
        var essentials = attributes.SaverType == SaverTypes.Essentials && attributes.EssentialsInfo is not null;

        switch (attributes.SaverType)
        {
            case SaverTypes.MaybeBuy when attributes.MaybuyInfo is { } maybuy:
                AddMaybuy(maybuy, details);
                break;
            case SaverTypes.SaveUp1000 when attributes.SaveUpInfo is { } saveUp:
                fraction = saveUp.PercentageComplete is { } proportion ? Math.Clamp(proportion, 0, 1) : null;
                AddSaveUp(saveUp, details);
                break;
            case SaverTypes.Essentials when attributes.EssentialsInfo is { } essentialsInfo:
                AddEssentials(essentialsInfo, details, flags);
                break;
            case SaverTypes.HomeDeposit when attributes.HomeDepositInfo is { } home:
                if (home.ExternalSavings?.ValueInBaseUnits > 0)
                    details.Add("Includes linked savings");
                break;
        }

        if (info.Locked)
            flags.Add(SaverFlag.Locked);
        if (info.RoundUpsEnabled)
            flags.Add(SaverFlag.RoundUps);
        if (info.AutoTransferPaused)
            flags.Add(SaverFlag.AutoTransferPaused);
        else if (info.AutoTransferEnabled && !essentials)
            flags.Add(SaverFlag.AutoTransfer);

        return new SaverSummary(SubtypeLabel(attributes.SaverType), EmojiShortcodes.Resolve(info.IconType), fraction, goalCents, details, flags);
    }

    public static string FlagLabel(SaverFlag flag) => flag switch
    {
        SaverFlag.Locked => "Locked",
        SaverFlag.RoundUps => "Round-ups",
        SaverFlag.AutoTransfer => "Auto-transfer",
        SaverFlag.AutoTransferPaused => "Auto-transfer paused",
        SaverFlag.DynamicAutoTransfer => "Dynamic auto-transfer",
        SaverFlag.ManualAutoTransfer => "Manual auto-transfer",
        _ => flag.ToString(),
    };

    /// <summary>Saved, goal and remaining amounts in cents, from the type-specific object when it has them.</summary>
    private static (long? Saved, long? Goal, long? Remaining) Amounts(SaverResource saver)
    {
        var attributes = saver.Attributes;
        var info = attributes.SaverInfo;
        var balance = attributes.Balance.ValueInBaseUnits;

        switch (attributes.SaverType)
        {
            case SaverTypes.HomeDeposit when attributes.HomeDepositInfo is { } home:
                return (home.TotalSavings?.ValueInBaseUnits ?? balance,
                    home.DepositAmount?.ValueInBaseUnits,
                    home.RemainingGoalAmount?.ValueInBaseUnits);

            // remainingAmount is what is left to reach the product price (spec), so saved = price - remaining.
            case SaverTypes.MaybeBuy when attributes.MaybuyInfo is { Price: { } price, RemainingAmount: { } left }:
                return (price.ValueInBaseUnits - left.ValueInBaseUnits, price.ValueInBaseUnits, left.ValueInBaseUnits);

            // Challenges and bill savers have no goal amount: their progress comes from saveUpInfo or not at all.
            case SaverTypes.SaveUp1000:
                return (attributes.SaveUpInfo?.TotalSaved?.ValueInBaseUnits ?? balance, null, null);

            case SaverTypes.Essentials:
                return (balance, null, null);

            default:
                return (balance, info.GoalAmount?.ValueInBaseUnits, info.AmountToReachGoal?.ValueInBaseUnits);
        }
    }

    private static void AddMaybuy(MaybuyInfoObject maybuy, List<string> details)
    {
        if (maybuy.Status is not null)
            details.Add(MaybuyStatusText(maybuy.Status));

        if (maybuy.Installments is { } total && maybuy.CompletedInstallments is { } done)
            details.Add($"{done} of {TextDisplay.Count(total, "installment")} paid");

        if (maybuy.NextScheduledAt is { } next)
            details.Add($"Next installment {DateText(DateOnly.FromDateTime(next.LocalDateTime))}");
    }

    private static void AddSaveUp(SaveUpInfoObject saveUp, List<string> details)
    {
        if (saveUp.TotalSaved is { } saved)
            details.Add($"{MoneyDisplay.Cents(saved.ValueInBaseUnits)} saved");

        if (saveUp.Level is { } level && saveUp.Streak is { } streak)
            details.Add($"Level {level}{Separator}streak {streak}");

        if (saveUp.Complete == true)
            details.Add("Complete");
    }

    private static void AddEssentials(EssentialsInfoObject essentials, List<string> details, List<SaverFlag> flags)
    {
        if (essentials.State is not null)
            details.Add(EssentialsStateText(essentials.State));

        if (essentials.MinimumSavingsAmount is { ValueInBaseUnits: > 0 } minimum)
            details.Add($"{MoneyDisplay.Cents(minimum.ValueInBaseUnits)} needed for bills");

        if (essentials.DynamicAutoTransfersEnabled == true)
            flags.Add(SaverFlag.DynamicAutoTransfer);
        if (essentials.ManualAutoTransfersEnabled == true)
            flags.Add(SaverFlag.ManualAutoTransfer);
    }

    private static string MaybuyStatusText(string status) => status switch
    {
        MaybuyStatuses.Active => "Saving",
        MaybuyStatuses.Paused => "Paused",
        MaybuyStatuses.Saved => "Goal saved",
        MaybuyStatuses.Bought => "Bought",
        MaybuyStatuses.NotBought => "Not bought",
        MaybuyStatuses.Deleted => "Deleted",
        _ => Humanise(status),
    };

    private static string EssentialsStateText(string state) => state switch
    {
        EssentialsSaverStates.Activating => "Activating",
        EssentialsSaverStates.Active => "Active",
        EssentialsSaverStates.PendingClosure => "Pending closure",
        _ => Humanise(state),
    };

    private static string DateText(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>"NOT_BOUGHT" → "Not bought".</summary>
    private static string Humanise(string raw)
    {
        var words = raw.Replace('_', ' ').Trim().ToLowerInvariant();
        return words.Length == 0 ? raw : char.ToUpperInvariant(words[0]) + words[1..];
    }
}
