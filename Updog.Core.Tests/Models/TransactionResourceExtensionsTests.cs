using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Models;

public sealed class TransactionResourceExtensionsTests
{
    private const string HomeLoan = "home-loan";
    private const string Spending = "spending";

    [Fact]
    public void IsInternal_PaymentsFromHomeLoanAccount_AreInternal()
    {
        var txn = new TransactionBuilder().Account(HomeLoan).Type("Card Purchase").Build();

        Assert.True(txn.IsInternal(HomeLoan));
    }

    [Fact]
    public void IsInternal_TransferIntoHomeLoan_IsNotInternal()
    {
        var txn = new TransactionBuilder().Account(Spending).TransferAccount(HomeLoan).Type(TransactionTypes.Transfer).Build();

        Assert.False(txn.IsInternal(HomeLoan));
    }

    [Fact]
    public void IsInternal_TransferIntoHomeLoan_TakesPrecedenceOverTransferType()
    {
        var txn = new TransactionBuilder().Account(HomeLoan).TransferAccount(HomeLoan).Type(TransactionTypes.Transfer).Build();

        Assert.False(txn.IsInternal(HomeLoan));
    }

    [Theory]
    [InlineData(TransactionTypes.Interest)]
    [InlineData(TransactionTypes.Transfer)]
    [InlineData(TransactionTypes.ScheduledTransfer)]
    [InlineData(TransactionTypes.RoundUp)]
    public void IsInternal_InterestAndSaverMovementTypes_AreInternal(string type)
    {
        var txn = new TransactionBuilder().Account(Spending).TransferAccount("other-account").Type(type).Build();

        Assert.True(txn.IsInternal(HomeLoan));
    }

    [Fact]
    public void IsInternal_ScheduledTransferIntoHomeLoan_IsNotInternal()
    {
        var txn = new TransactionBuilder().Account(Spending).TransferAccount(HomeLoan).Type(TransactionTypes.ScheduledTransfer).Build();

        Assert.False(txn.IsInternal(HomeLoan));
    }

    [Fact]
    public void IsInternal_RoundUpWithoutTransferAccount_IsInternal()
    {
        // Real Up data: round-ups into savers (including closed ones) never carry a transferAccount.
        var txn = new TransactionBuilder().Account(Spending).Type(TransactionTypes.RoundUp).Build();

        Assert.True(txn.IsInternal(HomeLoan));
        Assert.True(txn.IsInternal(null));
    }

    [Fact]
    public void IsInternal_TransferWithoutTransferAccount_IsInternalWithOrWithoutHomeLoan()
    {
        // Real Up data: transfers to/from closed savers (e.g. "Cover from Savings") carry no transferAccount.
        var txn = new TransactionBuilder().Account(Spending).Type(TransactionTypes.Transfer).Build();

        Assert.True(txn.IsInternal(HomeLoan));
        Assert.True(txn.IsInternal(null));
    }

    [Fact]
    public void BalanceChangeCents_AddsTheRoundUpReadFromRealJson()
    {
        const string json = """
            {
              "type": "transactions", "id": "t",
              "attributes": {
                "status": "SETTLED", "description": "Amazon", "createdAt": "2023-09-21T14:20:30+10:00",
                "amount": { "currencyCode": "AUD", "value": "-29.69", "valueInBaseUnits": -2969 },
                "roundUp": { "amount": { "currencyCode": "AUD", "value": "-0.31", "valueInBaseUnits": -31 }, "boostPortion": null }
              }
            }
            """;

        var txn = System.Text.Json.JsonSerializer.Deserialize<TransactionResource>(json, UpBankApiClient.JsonOptions)!;

        Assert.Equal(-3000, txn.BalanceChangeCents());
        Assert.Equal(-1000, new TransactionBuilder().Cents(-1000).Build().BalanceChangeCents());
    }

    [Fact]
    public void IsInternal_OrdinaryCardPurchase_IsNotInternal()
    {
        var txn = new TransactionBuilder().Account(Spending).Type("Card Purchase").Build();

        Assert.False(txn.IsInternal(HomeLoan));
    }

    [Fact]
    public void IsInternal_TransactionWithoutRelationships_UsesTypeOnly()
    {
        var transfer = new TransactionBuilder().Type(TransactionTypes.Transfer).Build();
        transfer.Relationships = null;

        Assert.True(transfer.IsInternal(HomeLoan));
    }
}
