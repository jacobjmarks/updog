using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Updog.Core.Models;

public sealed class MoneyObject
{
    public string CurrencyCode { get; set; } = null!;
    public string Value { get; set; } = null!;
    public long ValueInBaseUnits { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }
}

public static class MoneyObjectExtensions
{
    // Scanning every culture is slow, and long transaction lists format many amounts.
    private static readonly ConcurrentDictionary<string, CultureInfo?> CultureByCurrency = new();

    private static CultureInfo? FindCulture(string currencyCode) =>
        CultureByCurrency.GetOrAdd(currencyCode, code => Array.Find(CultureInfo.GetCultures(CultureTypes.AllCultures), c =>
        {
            if (c.IsNeutralCulture)
                return false;

            try
            {
                return new RegionInfo(c.Name).ISOCurrencySymbol == code;
            }
            catch
            {
                return false;
            }
        }));

    public static string ToDisplayString(this MoneyObject @this)
    {
        var cultureInfo = FindCulture(@this.CurrencyCode);

        if (decimal.TryParse(@this.Value, NumberStyles.Currency, cultureInfo, out var decimalValue))
            return decimalValue.ToString("C", cultureInfo);
        else
            return $"{@this.CurrencyCode}{@this.Value}";
    }
}
