namespace Updog.WebApp.Pages.Debug;

/// <summary>Shared JSON serializer options for the debug pages' raw-JSON detail views (non-generic to
/// avoid a separate static instance per closed generic type).</summary>
public static class DebugJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new() { WriteIndented = true };
}

/// <summary>
/// Defines a multi-select filter over a collection of <typeparamref name="T"/>, keyed by nullable string
/// values extracted via <see cref="ValueSelector"/>. A real <c>null</c> value is used as the sentinel for
/// "missing/no value", rendered to the user as "Unset" (with a "Not unset" counterpart option).
/// </summary>
public sealed class ResourceFilterDefinition<T>(string label, Func<T, IEnumerable<string?>> valueSelector, string? helpText = null)
{
    public string Label { get; } = label;
    public string? HelpText { get; } = helpText;
    public Func<T, IEnumerable<string?>> ValueSelector { get; } = valueSelector;
    public List<string?> Options { get; set; } = [];
    public HashSet<string?> Selected { get; } = [];
}

/// <summary>Helpers for building filter value sequences with a consistent <c>null</c> sentinel.</summary>
public static class FilterValues
{
    /// <summary>Selectable sentinel representing "value is present (not null)" - the inverse of the
    /// <c>null</c> "unset" sentinel. Not a value that can ever appear in real data.</summary>
    public const string NotUnset = "\0__NOT_UNSET__\0";

    /// <summary>Wraps a single optional string value, using <c>null</c> as the sentinel for missing/empty values.</summary>
    public static IEnumerable<string?> Single(string? value)
        => string.IsNullOrEmpty(value) ? [null] : [value];

    /// <summary>Wraps a collection of optional string values, using <c>null</c> as the sentinel when the
    /// collection is missing or contains no non-empty values.</summary>
    public static IEnumerable<string?> Many(IEnumerable<string?>? values)
    {
        var nonEmpty = values?.OfType<string>().Where(v => v.Length > 0).ToList();
        if (nonEmpty is { Count: > 0 })
            return nonEmpty;

        return [null];
    }
}

/// <summary>Shared logic for building filter options and applying selected filters to a resource collection.</summary>
public static class ResourceFilters
{
    public static void RefreshOptions<T>(IReadOnlyList<ResourceFilterDefinition<T>> filters, IReadOnlyList<T> items)
    {
        foreach (var filter in filters)
        {
            var values = items.SelectMany(filter.ValueSelector).Distinct().ToList();
            var hasUnset = values.Remove(null);
            var sorted = values.OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToList();

            filter.Options = hasUnset
                ? [null, FilterValues.NotUnset, .. sorted]
                : sorted;
        }
    }

    public static List<T> Apply<T>(IReadOnlyList<T> items, IReadOnlyList<ResourceFilterDefinition<T>> filters)
    {
        return items.Where(item => filters.All(filter =>
        {
            if (filter.Selected.Count == 0)
                return true;

            var values = filter.ValueSelector(item);
            if (filter.Selected.Contains(FilterValues.NotUnset) && values.Any(v => v != null))
                return true;

            return values.Any(filter.Selected.Contains);
        })).ToList();
    }
}
