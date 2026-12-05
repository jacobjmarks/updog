using System.Globalization;
using Updog.Core.Models;

namespace Updog.Core.Tests.TestData;

/// <summary>Terse fluent builder for <see cref="TransactionResource"/> test fixtures.</summary>
public sealed class TransactionBuilder
{
    private string _id = "txn-1";
    private string _status = TransactionStatuses.Settled;
    private string _description = "Test transaction";
    private int _cents;
    private int _roundUpCents;
    private DateTimeOffset _createdAt = new(2024, 1, 15, 9, 0, 0, TimeSpan.FromHours(11));
    private DateTimeOffset? _settledAt;
    private string? _type;
    private string? _accountId;
    private string? _transferAccountId;
    private string? _categoryId;
    private string? _parentCategoryId;
    private string[] _tagIds = [];

    public TransactionBuilder Id(string id) { _id = id; return this; }
    public TransactionBuilder Status(string status) { _status = status; return this; }
    public TransactionBuilder Description(string description) { _description = description; return this; }
    public TransactionBuilder Cents(int cents) { _cents = cents; return this; }
    /// <summary>Round-up amount in cents (negative, as Up reports it).</summary>
    public TransactionBuilder RoundUp(int cents) { _roundUpCents = cents; return this; }
    public TransactionBuilder CreatedAt(DateTimeOffset createdAt) { _createdAt = createdAt; return this; }
    public TransactionBuilder SettledAt(DateTimeOffset? settledAt) { _settledAt = settledAt; return this; }
    public TransactionBuilder Type(string? type) { _type = type; return this; }
    public TransactionBuilder Account(string? accountId) { _accountId = accountId; return this; }
    public TransactionBuilder TransferAccount(string? accountId) { _transferAccountId = accountId; return this; }
    public TransactionBuilder Category(string? categoryId) { _categoryId = categoryId; return this; }
    public TransactionBuilder ParentCategory(string? categoryId) { _parentCategoryId = categoryId; return this; }

    public TransactionBuilder Tags(params string[] tagIds) { _tagIds = tagIds; return this; }

    public TransactionResource Build() => new()
    {
        Id = _id,
        Type = "transactions",
        Attributes = new TransactionAttributes
        {
            Status = _status,
            Description = _description,
            Amount = new MoneyObject
            {
                CurrencyCode = "AUD",
                Value = (_cents / 100m).ToString("0.00", CultureInfo.InvariantCulture),
                ValueInBaseUnits = _cents,
            },
            CreatedAt = _createdAt,
            RoundUp = _roundUpCents == 0 ? null : new RoundUpObject
            {
                Amount = new MoneyObject
                {
                    CurrencyCode = "AUD",
                    Value = (_roundUpCents / 100m).ToString("0.00", CultureInfo.InvariantCulture),
                    ValueInBaseUnits = _roundUpCents,
                },
            },
            SettledAt = _settledAt,
            TransactionType = _type,
        },
        Relationships = new TransactionRelationships
        {
            Account = AccountRelationship(_accountId),
            TransferAccount = AccountRelationship(_transferAccountId),
            Category = _categoryId is null ? null : new TransactionCategoryRelationship
            {
                Data = new CategoryResourceIdentifier { Type = "categories", Id = _categoryId },
            },
            Tags = _tagIds.Length == 0 ? null : new TransactionTagsRelationship
            {
                Data = [.. _tagIds.Select(id => new Resource { Type = "tags", Id = id })],
            },
            ParentCategory = _parentCategoryId is null ? null : new TransactionParentCategoryRelationship
            {
                Data = new CategoryResourceIdentifier { Type = "categories", Id = _parentCategoryId },
            },
        },
    };

    private static TransactionAccountRelationship? AccountRelationship(string? accountId) =>
        accountId is null ? null : new TransactionAccountRelationship
        {
            Data = new Resource { Id = accountId, Type = "accounts" },
        };
}
