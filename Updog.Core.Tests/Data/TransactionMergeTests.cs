using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Data;

public sealed class TransactionMergeTests
{
    private static readonly DateTimeOffset Day1 = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static TransactionResource Txn(string id, string status = TransactionStatuses.Settled, int days = 0) =>
        new TransactionBuilder().Id(id).Status(status).CreatedAt(Day1.AddDays(days)).Build();

    private static string[] Ids(IEnumerable<TransactionResource> txns) => txns.Select(t => t.Id).ToArray();

    private static HashSet<string> IdSet(params string[] ids) => [.. ids];

    [Fact]
    public void OldestHeldCreatedAt_NoHeld_ReturnsNull()
    {
        Assert.Null(TransactionMerge.OldestHeldCreatedAt([Txn("a", days: 1)]));
        Assert.Null(TransactionMerge.OldestHeldCreatedAt([]));
    }

    [Fact]
    public void OldestHeldCreatedAt_IgnoresSettledAndPicksOldestHeld()
    {
        var existing = new[]
        {
            Txn("settled-old", TransactionStatuses.Settled, days: 0),
            Txn("held-new", TransactionStatuses.Held, days: 9),
            Txn("held-old", TransactionStatuses.Held, days: 5),
        };

        Assert.Equal(Day1.AddDays(5), TransactionMerge.OldestHeldCreatedAt(existing));
    }

    [Fact]
    public void ShouldStopPaging_EmptyCache_NeverStops()
    {
        Assert.False(TransactionMerge.ShouldStopPaging(Txn("a"), IdSet(), null));
    }

    [Fact]
    public void ShouldStopPaging_CachedAndSettled_Stops()
    {
        Assert.True(TransactionMerge.ShouldStopPaging(Txn("a"), IdSet("a"), null));
    }

    [Fact]
    public void ShouldStopPaging_CachedButHeld_DoesNotStop()
    {
        Assert.False(TransactionMerge.ShouldStopPaging(Txn("a", TransactionStatuses.Held), IdSet("a"), null));
    }

    [Fact]
    public void ShouldStopPaging_SettledButNotCached_DoesNotStop()
    {
        Assert.False(TransactionMerge.ShouldStopPaging(Txn("new"), IdSet("a"), null));
    }

    [Fact]
    public void ShouldStopPaging_HeldTransactionTransitionedToSettled_Stops()
    {
        // Cached as HELD earlier; now returned as SETTLED, so it is a stable cache hit.
        Assert.True(TransactionMerge.ShouldStopPaging(Txn("a", TransactionStatuses.Settled), IdSet("a"), Day1.AddDays(3)));
    }

    [Theory]
    [InlineData(4, false)] // newer than oldest held
    [InlineData(3, true)]  // equal: boundary stops
    [InlineData(2, true)]  // older
    public void ShouldStopPaging_AgainstOldestHeld(int days, bool expected)
    {
        var fetched = Txn("uncached", TransactionStatuses.Held, days);

        Assert.Equal(expected, TransactionMerge.ShouldStopPaging(fetched, IdSet(), Day1.AddDays(3)));
    }

    [Fact]
    public void MergeRefreshed_EmptyCache_ReturnsFetched()
    {
        var merged = TransactionMerge.MergeRefreshed([Txn("a"), Txn("b")], []);

        Assert.Equal(["a", "b"], Ids(merged));
    }

    [Fact]
    public void MergeRefreshed_NothingFetched_ReturnsExisting()
    {
        var merged = TransactionMerge.MergeRefreshed([], [Txn("a"), Txn("b")]);

        Assert.Equal(["a", "b"], Ids(merged));
    }

    [Fact]
    public void MergeRefreshed_PutsFetchedFirstAndDropsDuplicateExisting()
    {
        var fetched = new[] { Txn("n1"), Txn("b", TransactionStatuses.Settled) };
        var existing = new[] { Txn("a"), Txn("b", TransactionStatuses.Held), Txn("c") };

        var merged = TransactionMerge.MergeRefreshed(fetched, existing);

        Assert.Equal(["n1", "b", "a", "c"], Ids(merged));
    }

    [Fact]
    public void MergeRefreshed_HeldToSettled_FetchedVersionReplacesCached()
    {
        var fetched = new[] { Txn("b", TransactionStatuses.Settled) };
        var existing = new[] { Txn("b", TransactionStatuses.Held) };

        var merged = TransactionMerge.MergeRefreshed(fetched, existing);

        var only = Assert.Single(merged);
        Assert.Same(fetched[0], only);
    }

    [Fact]
    public void MergeBackfilled_EmptyCache_ReturnsFetched()
    {
        var merged = TransactionMerge.MergeBackfilled([], [Txn("a"), Txn("b")]);

        Assert.Equal(["a", "b"], Ids(merged));
    }

    [Fact]
    public void MergeBackfilled_PutsExistingFirstAndSkipsDuplicates()
    {
        var existing = new[] { Txn("a"), Txn("b") };
        var fetched = new[] { Txn("b", days: -1), Txn("c", days: -2) };

        var merged = TransactionMerge.MergeBackfilled(existing, fetched);

        Assert.Equal(["a", "b", "c"], Ids(merged));
        Assert.Same(existing[1], merged[1]);
    }

    [Fact]
    public void MergeBackfilled_NothingFetched_ReturnsCopyOfExisting()
    {
        var existing = new[] { Txn("a") };

        var merged = TransactionMerge.MergeBackfilled(existing, []);

        Assert.Equal(["a"], Ids(merged));
        Assert.NotSame(existing, merged);
    }
}
