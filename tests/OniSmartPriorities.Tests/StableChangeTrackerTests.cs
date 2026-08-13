using OniSmartPriorities;
using Xunit;

namespace OniSmartPriorities.Tests;

public sealed class StableChangeTrackerTests
{
    [Fact]
    public void ReportsValueOnlyAfterRequiredConsecutiveObservations()
    {
        var tracker = new StableChangeTracker<string, int>();

        Assert.False(tracker.Observe("worker/group", 4, 2));
        Assert.True(tracker.Observe("worker/group", 4, 2));
    }

    [Fact]
    public void ChangedValueRestartsObservationCount()
    {
        var tracker = new StableChangeTracker<string, int>();

        Assert.False(tracker.Observe("worker/group", 4, 2));
        Assert.False(tracker.Observe("worker/group", 3, 2));
        Assert.True(tracker.Observe("worker/group", 3, 2));
    }

    [Fact]
    public void ForgetExceptRemovesTargetsThatNoLongerNeedAChange()
    {
        var tracker = new StableChangeTracker<string, int>();
        tracker.Observe("stale", 4, 2);
        tracker.Observe("retained", 5, 2);

        tracker.ForgetExcept(new HashSet<string> { "retained" });

        Assert.False(tracker.Observe("stale", 4, 2));
        Assert.True(tracker.Observe("retained", 5, 2));
    }
}
