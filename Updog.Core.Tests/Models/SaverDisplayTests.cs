using System.Globalization;
using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class SaverDisplayTests
{
    private static MoneyObject Money(long cents) => new()
    {
        CurrencyCode = "AUD",
        Value = (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture),
        ValueInBaseUnits = cents,
    };

    private static SaverResource Saver(string id, string saverType, long balanceCents, SaverInfoObject? info = null) => new()
    {
        Id = id,
        Type = "savers",
        Attributes = new SaverAttributes
        {
            SaverType = saverType,
            OwnershipType = AccountOwnershipTypes.Individual,
            Balance = Money(balanceCents),
            CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            SaverInfo = info ?? new SaverInfoObject { Name = "Invented", IconType = ":star:" },
        },
    };

    private static AccountResource Account(string id, string? saverId) => new()
    {
        Id = id,
        Type = "accounts",
        Attributes = new AccountAttributes { DisplayName = id, AccountType = AccountTypes.Saver },
        Relationships = saverId is null ? null : new AccountRelationships
        {
            Saver = new AccountSaverRelationship { Data = new Resource { Id = saverId, Type = "savers" } },
        },
    };

    [Theory]
    [InlineData(SaverTypes.Saver, "Saver")]
    [InlineData(SaverTypes.MaybeBuy, "Maybuy")]
    [InlineData(SaverTypes.SaveUp1000, "Save Up 1000")]
    [InlineData(SaverTypes.Essentials, "Essentials")]
    [InlineData(SaverTypes.HomeDeposit, "Home Deposit")]
    [InlineData("SOME_NEW_TYPE", "Some new type")]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    public void SubtypeLabel_FriendlyNamesWithFallback(string? subtype, string? expected)
    {
        Assert.Equal(expected, SaverDisplay.SubtypeLabel(subtype));
    }

    [Fact]
    public void GoalProgressOf_SaverWithGoal_ReportsSavedGoalRemainingAndDate()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 40_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
            AmountToReachGoal = Money(60_000),
            GoalDate = new DateOnly(2027, 6, 30),
        });

        var progress = SaverDisplay.GoalProgressOf(saver);

        Assert.NotNull(progress);
        Assert.Equal(40_000, progress.BalanceCents);
        Assert.Equal(100_000, progress.GoalCents);
        Assert.Equal(60_000, progress.RemainingCents);
        Assert.Equal(0.4, progress.Fraction, 6);
        Assert.Equal(new DateOnly(2027, 6, 30), progress.GoalDate);
    }

    [Fact]
    public void GoalProgressOf_BalanceOverGoal_ClampsFractionAndRemainingToZero()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 120_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
            AmountToReachGoal = Money(0),
        });

        var progress = SaverDisplay.GoalProgressOf(saver);

        Assert.Equal(1.0, progress!.Fraction);
        Assert.Equal(0, progress.RemainingCents);
    }

    [Fact]
    public void GoalProgressOf_NoAmountToReachGoal_DerivesRemainingFromBalance()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 25_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
        });

        Assert.Equal(75_000, SaverDisplay.GoalProgressOf(saver)!.RemainingCents);
    }

    [Fact]
    public void GoalProgressOf_NoGoal_ReturnsNull()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 25_000);

        Assert.Null(SaverDisplay.GoalProgressOf(saver));
    }

    [Fact]
    public void GoalProgressOf_Maybuy_SavedIsPriceLessRemainingAmount()
    {
        var saver = Saver("sav-1", SaverTypes.MaybeBuy, 25_000);
        saver.Attributes.MaybuyInfo = new MaybuyInfoObject { Price = Money(50_000), RemainingAmount = Money(20_000) };

        var progress = SaverDisplay.GoalProgressOf(saver);

        Assert.Equal(30_000, progress!.BalanceCents);
        Assert.Equal(20_000, progress.RemainingCents);
        Assert.Equal(0.6, progress.Fraction, 6);
    }

    [Fact]
    public void GoalProgressOf_HomeDeposit_UsesTotalSavingsAndDepositAmount()
    {
        var saver = Saver("sav-1", SaverTypes.HomeDeposit, 50_000);
        saver.Attributes.HomeDepositInfo = new HomeDepositInfoObject
        {
            DepositAmount = Money(200_000),
            ExternalSavings = Money(30_000),
            TotalSavings = Money(80_000),
            RemainingGoalAmount = Money(120_000),
        };

        var progress = SaverDisplay.GoalProgressOf(saver);

        Assert.Equal(80_000, progress!.BalanceCents);
        Assert.Equal(200_000, progress.GoalCents);
        Assert.Equal(120_000, progress.RemainingCents);
        Assert.Equal(0.4, progress.Fraction, 6);
    }

    [Fact]
    public void GoalProgressOf_SaveUpAndEssentials_HaveNoGoalProgress()
    {
        var saveUp = Saver("sav-1", SaverTypes.SaveUp1000, 10_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
        });
        var essentials = Saver("sav-2", SaverTypes.Essentials, 10_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
        });

        Assert.Null(SaverDisplay.GoalProgressOf(saveUp));
        Assert.Null(SaverDisplay.GoalProgressOf(essentials));
    }

    [Fact]
    public void Summarize_SaverWithGoal_ListsGoalDate()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 40_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
            AmountToReachGoal = Money(60_000),
            GoalDate = new DateOnly(2027, 6, 30),
        });

        var summary = SaverDisplay.Summarize(saver);

        Assert.Equal("Saver", summary.Label);
        Assert.Equal(0.4, summary.Fraction!.Value, 6);
        Assert.Equal(100_000, summary.GoalCents);
        Assert.Equal(["Goal by 30 Jun 2027"], summary.Details);
        Assert.Empty(summary.Flags);
    }

    [Fact]
    public void Summarize_GoalReached_IsFullBarWithNoDetail()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 100_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            GoalAmount = Money(100_000),
            AmountToReachGoal = Money(0),
        });

        var summary = SaverDisplay.Summarize(saver);

        Assert.Equal(1.0, summary.Fraction);
        Assert.Empty(summary.Details);
    }

    [Fact]
    public void Summarize_ResolvesIconShortcodeToEmoji()
    {
        var known = Saver("sav-1", SaverTypes.Saver, 0, new SaverInfoObject { Name = "Invented", IconType = ":ice_cube:" });
        var custom = Saver("sav-2", SaverTypes.MaybeBuy, 0, new SaverInfoObject { Name = "Invented", IconType = ":maybuy:" });

        Assert.Equal("\U0001F9CA", SaverDisplay.Summarize(known).Emoji);
        Assert.Null(SaverDisplay.Summarize(custom).Emoji);
    }

    [Fact]
    public void Summarize_PlainSaverWithoutGoal_HasNoProgress()
    {
        var summary = SaverDisplay.Summarize(Saver("sav-1", SaverTypes.Saver, 5_000));

        Assert.Null(summary.Fraction);
        Assert.Null(summary.GoalCents);
        Assert.Empty(summary.Details);
    }

    [Fact]
    public void Summarize_FlagsBecomeFlags()
    {
        var saver = Saver("sav-1", SaverTypes.Saver, 5_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            Locked = true,
            RoundUpsEnabled = true,
            AutoTransferEnabled = true,
            AutoTransferPaused = true,
        });

        Assert.Equal([SaverFlag.Locked, SaverFlag.RoundUps, SaverFlag.AutoTransferPaused], SaverDisplay.Summarize(saver).Flags);
    }

    [Fact]
    public void Summarize_Essentials_ShowsStateAndOwnAutoTransferFlags()
    {
        var saver = Saver("sav-1", SaverTypes.Essentials, 5_000, new SaverInfoObject
        {
            Name = "Invented",
            IconType = ":star:",
            AutoTransferEnabled = true,
        });
        saver.Attributes.EssentialsInfo = new EssentialsInfoObject
        {
            State = EssentialsSaverStates.Active,
            MinimumSavingsAmount = Money(12_000),
            DynamicAutoTransfersEnabled = true,
            ManualAutoTransfersEnabled = false,
        };

        var summary = SaverDisplay.Summarize(saver);

        Assert.Equal(["Active", $"{MoneyDisplay.Cents(12_000)} needed for bills"], summary.Details);
        Assert.Equal([SaverFlag.DynamicAutoTransfer], summary.Flags);
    }

    [Fact]
    public void Summarize_EssentialsWithZeroMinimum_OmitsNeededForBills()
    {
        var saver = Saver("sav-1", SaverTypes.Essentials, 0);
        saver.Attributes.EssentialsInfo = new EssentialsInfoObject
        {
            State = EssentialsSaverStates.Activating,
            MinimumSavingsAmount = Money(0),
        };

        Assert.Equal(["Activating"], SaverDisplay.Summarize(saver).Details);
    }


    [Fact]
    public void Summarize_SaveUp_UsesPercentageAndStreak()
    {
        var saver = Saver("sav-1", SaverTypes.SaveUp1000, 10_000);
        saver.Attributes.SaveUpInfo = new SaveUpInfoObject
        {
            Level = 2,
            Streak = 3,
            PercentageComplete = 0.25,
            TotalSaved = Money(10_000),
        };

        var summary = SaverDisplay.Summarize(saver);

        Assert.Equal(0.25, summary.Fraction!.Value, 6);
        Assert.Contains("Level 2 · streak 3", summary.Details);
    }

    [Fact]
    public void SaversByAccountId_JoinsOnSaverRelationship_NotOnEqualIds()
    {
        // Account "sav-2" is linked to saver "sav-1", so equal-looking ids must not pair up.
        var accounts = new[]
        {
            Account("sav-2", "sav-1"),
            Account("acc-unlinked", null),
            Account("acc-orphan", "sav-missing"),
        };
        var savers = new[] { Saver("sav-1", SaverTypes.Saver, 1_000), Saver("sav-2", SaverTypes.Saver, 2_000) };

        var map = SaverDisplay.SaversByAccountId(accounts, savers);

        Assert.Equal("sav-1", map["sav-2"].Id);
        Assert.Single(map);
    }
}
