using System.Text.Json;
using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class MoneyObjectTests
{
    [Fact]
    public void Deserialize_ReadsDecimalValueAndCents()
    {
        const string json = """{"currencyCode":"AUD","value":"-45.20","valueInBaseUnits":-4520}""";

        var money = JsonSerializer.Deserialize<MoneyObject>(json, UpBankApiClient.JsonOptions)!;

        Assert.Equal("AUD", money.CurrencyCode);
        Assert.Equal("-45.20", money.Value);
        Assert.Equal(-4520, money.ValueInBaseUnits);
    }

    [Fact]
    public void Deserialize_ValueBeyondInt32_DoesNotOverflow()
    {
        const string json = """{"currencyCode":"AUD","value":"30000000.00","valueInBaseUnits":3000000000}""";

        var money = JsonSerializer.Deserialize<MoneyObject>(json, UpBankApiClient.JsonOptions)!;

        Assert.Equal(3_000_000_000L, money.ValueInBaseUnits);
    }

    [Fact]
    public void ToDisplayString_ValidValue_IncludesFormattedAmount()
    {
        var money = new MoneyObject { CurrencyCode = "AUD", Value = "12.34", ValueInBaseUnits = 1234 };

        Assert.Contains("12.34", money.ToDisplayString());
    }

    [Fact]
    public void ToDisplayString_UnparseableValue_FallsBackToCurrencyPlusRawValue()
    {
        var money = new MoneyObject { CurrencyCode = "AUD", Value = "not-a-number", ValueInBaseUnits = 0 };

        Assert.Equal("AUDnot-a-number", money.ToDisplayString());
    }
}
