using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Models;

public sealed class TransactionDisplayTests
{
    private static TransactionResource WithAttributes(Action<TransactionAttributes> configure)
    {
        var transaction = new TransactionBuilder().Build();
        configure(transaction.Attributes);
        return transaction;
    }

    [Theory]
    [InlineData("Afterpay               afterpa", "Some Shop", "Afterpay afterpa")]
    [InlineData("SOME  SHOP", "Some Shop", null)]
    [InlineData("  ", "Some Shop", null)]
    [InlineData(null, "Some Shop", null)]
    public void DistinctRawText_CollapsesSpacesAndDropsRepeatsOfDescription(string? rawText, string description, string? expected)
    {
        var transaction = WithAttributes(a => { a.RawText = rawText; a.Description = description; });

        Assert.Equal(expected, transaction.DistinctRawText());
    }

    [Theory]
    [InlineData(-550, false)]
    [InlineData(550, true)]
    public void AmountText_MarksOnlyMoneyInWithPlus(int cents, bool credit)
    {
        var text = new TransactionBuilder().Cents(cents).Build().AmountText();

        Assert.Equal(credit, text.StartsWith('+'));
        Assert.DoesNotContain('-', text);
    }

    [Theory]
    [InlineData("netflix", "N")]
    [InlineData("  7-Eleven", "7")]
    [InlineData("-- ", "?")]
    [InlineData("", "?")]
    public void Initial_IsFirstLetterOrDigitUpperCased(string description, string expected)
    {
        var transaction = WithAttributes(a => a.Description = description);

        Assert.Equal(expected, transaction.Initial());
    }

    [Fact]
    public void GroupByDay_GroupsByLocalDayKeepingOrderAndSummingAmounts()
    {
        var day1 = new DateTimeOffset(2024, 3, 2, 12, 0, 0, TimeSpan.Zero).ToLocalTime();
        var day2 = day1.AddDays(-1);
        var transactions = new[]
        {
            new TransactionBuilder().Id("a").CreatedAt(day1).Cents(-500).Build(),
            new TransactionBuilder().Id("b").CreatedAt(day2).Cents(-100).Build(),
            new TransactionBuilder().Id("c").CreatedAt(day1.AddMinutes(-1)).Cents(200).Build(),
        };

        var groups = TransactionDisplay.GroupByDay(transactions);

        Assert.Equal(2, groups.Count);
        Assert.Equal(["a", "c"], groups[0].Transactions.Select(t => t.Id));
        Assert.Equal(-300, groups[0].TotalCents);
        Assert.Equal(["b"], groups[1].Transactions.Select(t => t.Id));
    }
}
