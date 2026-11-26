using Updog.Core.Models;

namespace Updog.Core;

/// <summary>Pure helpers for merging freshly fetched transactions into a cached list.</summary>
public static class TransactionMerge
{
    /// <summary>CreatedAt of the oldest HELD transaction, or null when none are held.</summary>
    public static DateTimeOffset? OldestHeldCreatedAt(IEnumerable<TransactionResource> existing) =>
        existing
            .Where(t => t.Attributes.Status == TransactionStatuses.Held)
            .MinBy(t => t.Attributes.CreatedAt)
            ?.Attributes.CreatedAt;

    /// <summary>
    /// Partial refresh scans newest-first and stops after a fetched item that is already cached and SETTLED
    /// (HELD items are re-fetched as they may still change), or that is at/older than the oldest cached HELD item.
    /// </summary>
    public static bool ShouldStopPaging(
        TransactionResource fetched,
        IReadOnlySet<string> cachedIds,
        DateTimeOffset? oldestHeldCreatedAt)
    {
        bool hitStableCache = cachedIds.Contains(fetched.Id) && fetched.Attributes.Status == TransactionStatuses.Settled;
        bool pastOldestHeld = oldestHeldCreatedAt.HasValue && fetched.Attributes.CreatedAt <= oldestHeldCreatedAt.Value;
        return hitStableCache || pastOldestHeld;
    }

    /// <summary>Fetched (newest) items first, then existing items whose ids were not fetched.</summary>
    public static List<TransactionResource> MergeRefreshed(
        IReadOnlyCollection<TransactionResource> fetched,
        IEnumerable<TransactionResource> existing)
    {
        var fetchedIds = fetched.Select(t => t.Id).ToHashSet();
        return fetched.Concat(existing.Where(t => !fetchedIds.Contains(t.Id))).ToList();
    }

    /// <summary>Existing items first, then fetched (older, backfilled) items not already present.</summary>
    public static List<TransactionResource> MergeBackfilled(
        IReadOnlyCollection<TransactionResource> existing,
        IEnumerable<TransactionResource> fetched)
    {
        var existingIds = existing.Select(t => t.Id).ToHashSet();
        return existing.Concat(fetched.Where(t => !existingIds.Contains(t.Id))).ToList();
    }
}
