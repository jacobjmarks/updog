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
}
