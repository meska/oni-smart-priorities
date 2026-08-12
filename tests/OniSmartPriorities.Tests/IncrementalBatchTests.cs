using OniSmartPriorities;
using Xunit;

namespace OniSmartPriorities.Tests;

public sealed class IncrementalBatchTests
{
    [Fact]
    public void TakeDrainsOnlyRequestedItemsInOrder()
    {
        var batch = new IncrementalBatch<int>();
        batch.Replace(new[] { 1, 2, 3, 4, 5 });

        Assert.Equal(new[] { 1, 2 }, batch.Take(2));
        Assert.Equal(3, batch.Count);
        Assert.Equal(new[] { 3, 4, 5 }, batch.Take(10));
        Assert.Equal(0, batch.Count);
    }

    [Fact]
    public void ReplaceDiscardsStalePendingItems()
    {
        var batch = new IncrementalBatch<string>();
        batch.Replace(new[] { "old-1", "old-2" });

        batch.Replace(new[] { "new" });

        Assert.Equal(new[] { "new" }, batch.Take(1));
    }

    [Fact]
    public void TakeRejectsNonPositiveLimit()
    {
        var batch = new IncrementalBatch<int>();

        Assert.Throws<ArgumentOutOfRangeException>(() => batch.Take(0));
    }
}
