using System.Text.Json;
using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class RawJsonCapturingConverterTests
{
    private const string GroceriesTransaction = """
        {
          "type": "transactions",
          "id": "txn-groceries",
          "attributes": {
            "status": "SETTLED",
            "rawText": "WOOLWORTHS 1234",
            "description": "Woolworths",
            "message": null,
            "isCategorizable": true,
            "holdInfo": null,
            "amount": { "currencyCode": "AUD", "value": "-45.20", "valueInBaseUnits": -4520 },
            "foreignAmount": null,
            "cardPurchaseMethod": { "method": "BANK_CARD_PRESENT", "cardNumberSuffix": "1234" },
            "createdAt": "2024-03-01T10:00:00+11:00",
            "settledAt": "2024-03-01T10:05:00+11:00",
            "transactionType": "Card Purchase",
            "note": null,
            "performingCustomer": { "displayName": "Jacob" }
          },
          "relationships": {
            "account": { "data": { "type": "accounts", "id": "acc-spending" } },
            "transferAccount": { "data": null },
            "category": { "data": { "type": "categories", "id": "groceries" } },
            "parentCategory": { "data": { "type": "categories", "id": "good-life" } },
            "tags": { "data": [] }
          },
          "links": { "self": "https://api.up.com.au/api/v1/transactions/txn-groceries" }
        }
        """;

    private const string SalaryTransaction = """
        {
          "type": "transactions",
          "id": "txn-salary",
          "attributes": {
            "status": "HELD",
            "description": "ACME PTY LTD SALARY",
            "amount": { "currencyCode": "AUD", "value": "3500.00", "valueInBaseUnits": 350000 },
            "createdAt": "2024-03-02T06:00:00+11:00",
            "transactionType": "Salary"
          },
          "relationships": {
            "account": { "data": { "type": "accounts", "id": "acc-spending" } }
          }
        }
        """;

    [Fact]
    public void Deserialize_MapsPropertiesAndCapturesExactRawJson()
    {
        var txn = JsonSerializer.Deserialize<TransactionResource>(GroceriesTransaction, UpBankApiClient.JsonOptions)!;

        Assert.Equal("txn-groceries", txn.Id);
        Assert.Equal("transactions", txn.Type);
        Assert.Equal(TransactionStatuses.Settled, txn.Attributes.Status);
        Assert.Equal("Woolworths", txn.Attributes.Description);
        Assert.Equal(-4520, txn.Attributes.Amount.ValueInBaseUnits);
        Assert.Equal("Jacob", txn.Attributes.PerformingCustomer?.DisplayName);
        Assert.Equal(TimeSpan.FromHours(11), txn.Attributes.CreatedAt.Offset);
        Assert.Equal("acc-spending", txn.Relationships?.Account?.Data?.Id);
        Assert.Null(txn.Relationships?.TransferAccount?.Data);
        Assert.Equal("groceries", txn.Relationships?.Category?.Data?.Id);
        Assert.Equal(GroceriesTransaction, txn.RawJson);
    }

    [Fact]
    public void Deserialize_CapturesSaverRelationshipSubtypeAndDeepLink()
    {
        const string saverAccount = """
            {
              "type": "accounts",
              "id": "acc-saver",
              "attributes": {
                "displayName": "Holiday",
                "accountType": "SAVER",
                "ownershipType": "INDIVIDUAL",
                "accountSubtype": "SAVE_UP_1000",
                "balance": { "currencyCode": "AUD", "value": "10.00", "valueInBaseUnits": 1000 },
                "createdAt": "2024-03-01T10:00:00+11:00"
              },
              "relationships": {
                "saver": { "data": { "type": "savers", "id": "saver-1" }, "links": { "related": "x" } },
                "transactions": { "links": { "related": "y" } }
              }
            }
            """;
        const string deepLink = "up://transaction/abc123";
        var transaction = GroceriesTransaction.Replace(
            "\"status\": \"SETTLED\",", $"\"status\": \"SETTLED\", \"deepLinkURL\": \"{deepLink}\",");

        var account = JsonSerializer.Deserialize<AccountResource>(saverAccount, UpBankApiClient.JsonOptions)!;
        var txn = JsonSerializer.Deserialize<TransactionResource>(transaction, UpBankApiClient.JsonOptions)!;

        Assert.Equal(SaverTypes.SaveUp1000, account.Attributes.AccountSubtype);
        Assert.Equal("saver-1", account.Relationships?.Saver?.Data?.Id);
        Assert.Equal(deepLink, txn.Attributes.DeepLinkUrl);
    }

    [Fact]
    public void Deserialize_PagedData_CapturesRawJsonPerElement()
    {
        var json = """{"data":[""" + GroceriesTransaction + "," + SalaryTransaction + """],"links":{"prev":null,"next":null}}""";

        var page = JsonSerializer.Deserialize<PagedResource<TransactionResource>>(json, UpBankApiClient.JsonOptions)!;

        var items = page.Data.ToList();
        Assert.Collection(items,
            first => Assert.Equal(GroceriesTransaction, first.RawJson),
            second => Assert.Equal(SalaryTransaction, second.RawJson));
    }

    [Fact]
    public void Serialize_OmitsRawJsonAndRoundTripsFields()
    {
        var original = JsonSerializer.Deserialize<TransactionResource>(SalaryTransaction, UpBankApiClient.JsonOptions)!;

        var written = JsonSerializer.Serialize(original, UpBankApiClient.JsonOptions);
        var reread = JsonSerializer.Deserialize<TransactionResource>(written, UpBankApiClient.JsonOptions)!;

        Assert.DoesNotContain("rawJson", written, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(original.Id, reread.Id);
        Assert.Equal(original.Attributes.Amount.ValueInBaseUnits, reread.Attributes.Amount.ValueInBaseUnits);
        Assert.Equal(written, reread.RawJson);
    }

    private const string SaverWithGoal = """
        {
          "type": "savers",
          "id": "saver-holiday",
          "attributes": {
            "saverType": "SAVER",
            "ownershipType": "JOINT",
            "balance": { "currencyCode": "AUD", "value": "250.00", "valueInBaseUnits": 25000 },
            "createdAt": "2024-03-01T10:00:00+11:00",
            "saverInfo": {
              "name": "Holiday",
              "goalAmount": { "currencyCode": "AUD", "value": "1000.00", "valueInBaseUnits": 100000 },
              "goalDate": "2027-06-30",
              "amountToReachGoal": { "currencyCode": "AUD", "value": "750.00", "valueInBaseUnits": 75000 },
              "iconType": ":palm_tree:",
              "locked": false,
              "roundUpsEnabled": true,
              "autoTransferEnabled": true,
              "autoTransferPaused": false
            },
            "maybuyInfo": null,
            "saveUpInfo": null,
            "essentialsInfo": null,
            "homeDepositInfo": null
          },
          "relationships": {
            "account": { "data": { "type": "accounts", "id": "acc-holiday" }, "links": { "related": "https://api.up.com.au/api/v1/accounts/acc-holiday" } }
          },
          "links": { "self": "https://api.up.com.au/api/v1/savers/saver-holiday" }
        }
        """;

    private const string MaybuySaver = """
        {
          "type": "savers",
          "id": "saver-bike",
          "attributes": {
            "saverType": "MAYBUY",
            "ownershipType": "INDIVIDUAL",
            "balance": { "currencyCode": "AUD", "value": "40.00", "valueInBaseUnits": 4000 },
            "createdAt": "2024-05-01T09:00:00+10:00",
            "saverInfo": {
              "name": "Bike",
              "goalAmount": null,
              "goalDate": null,
              "amountToReachGoal": null,
              "iconType": ":bike:",
              "locked": false,
              "roundUpsEnabled": false,
              "autoTransferEnabled": false,
              "autoTransferPaused": false
            },
            "maybuyInfo": {
              "url": "https://example.com/product",
              "price": { "currencyCode": "AUD", "value": "300.00", "valueInBaseUnits": 30000 },
              "installments": 6,
              "installmentFrequency": "MONTHLY",
              "installmentAmount": { "currencyCode": "AUD", "value": "50.00", "valueInBaseUnits": 5000 },
              "status": "ACTIVE",
              "createdAt": "2024-05-01T09:00:00+10:00",
              "savedAt": null,
              "boughtAt": null,
              "completedAt": null,
              "completedInstallments": 0,
              "remainingInstallments": 6,
              "remainingAmount": { "currencyCode": "AUD", "value": "300.00", "valueInBaseUnits": 30000 },
              "nextScheduledAt": "2024-06-01T09:00:00+10:00"
            },
            "saveUpInfo": null,
            "essentialsInfo": null,
            "homeDepositInfo": null
          },
          "relationships": {
            "account": { "data": { "type": "accounts", "id": "acc-bike" } }
          }
        }
        """;

    [Fact]
    public void Deserialize_SaverPage_MapsSaverAndMaybuyInfoAndCapturesRawJson()
    {
        var json = """{"data":[""" + SaverWithGoal + "," + MaybuySaver + """],"links":{"prev":null,"next":null}}""";

        var page = JsonSerializer.Deserialize<PagedResource<SaverResource>>(json, UpBankApiClient.JsonOptions)!;

        var saver = page.Data.ToList()[0];
        Assert.Equal(SaverTypes.Saver, saver.Attributes.SaverType);
        Assert.Equal(AccountOwnershipTypes.Joint, saver.Attributes.OwnershipType);
        Assert.Equal(25000, saver.Attributes.Balance.ValueInBaseUnits);
        Assert.Equal("Holiday", saver.Attributes.SaverInfo.Name);
        Assert.Equal(100000, saver.Attributes.SaverInfo.GoalAmount?.ValueInBaseUnits);
        Assert.Equal(new DateOnly(2027, 6, 30), saver.Attributes.SaverInfo.GoalDate);
        Assert.True(saver.Attributes.SaverInfo.RoundUpsEnabled);
        Assert.Null(saver.Attributes.MaybuyInfo);
        Assert.Equal("acc-holiday", saver.Relationships?.Account?.Data?.Id);
        Assert.Equal(SaverWithGoal, saver.RawJson);

        var maybuy = page.Data.ToList()[1];
        Assert.Equal(SaverTypes.MaybeBuy, maybuy.Attributes.SaverType);
        Assert.Null(maybuy.Attributes.SaverInfo.GoalDate);
        Assert.Null(maybuy.Attributes.SaverInfo.GoalAmount);
        Assert.Equal(MaybuyStatuses.Active, maybuy.Attributes.MaybuyInfo?.Status);
        Assert.Equal(InstallmentFrequencies.Monthly, maybuy.Attributes.MaybuyInfo?.InstallmentFrequency);
        Assert.Equal(30000, maybuy.Attributes.MaybuyInfo?.Price?.ValueInBaseUnits);
        Assert.Null(maybuy.Attributes.MaybuyInfo?.CompletedAt);
        Assert.Null(maybuy.Attributes.SaveUpInfo);
        Assert.Equal("acc-bike", maybuy.Relationships?.Account?.Data?.Id);
        Assert.Equal(MaybuySaver, maybuy.RawJson);
    }

    [Fact]
    public void Serialize_SaverRoundTripsGoalDate()
    {
        var original = JsonSerializer.Deserialize<SaverResource>(SaverWithGoal, UpBankApiClient.JsonOptions)!;

        var written = JsonSerializer.Serialize(original, UpBankApiClient.JsonOptions);
        var reread = JsonSerializer.Deserialize<SaverResource>(written, UpBankApiClient.JsonOptions)!;

        Assert.Equal(original.Attributes.SaverInfo.GoalDate, reread.Attributes.SaverInfo.GoalDate);
        Assert.Equal(original.Attributes.SaverInfo.GoalAmount?.ValueInBaseUnits, reread.Attributes.SaverInfo.GoalAmount?.ValueInBaseUnits);
    }
}
