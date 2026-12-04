using Xunit;

namespace OniSmartPriorities.Tests;

public sealed class SleepSpeedupPolicyTests
{
    private static SleepSpeedupPolicy Seen()
    {
        var policy = new SleepSpeedupPolicy();
        policy.Evaluate(true, false, false, 1);
        return policy;
    }

    [Fact]
    public void BoostsToMaximumWhenEveryoneSleeps()
    {
        var action = Seen().Evaluate(true, true, false, 1);
        Assert.Equal(SleepSpeedupActionKind.Boost, action.Kind);
        Assert.Equal(2, action.Speed);
    }

    [Fact]
    public void DoesNothingWhenDisabled()
    {
        Assert.Equal(SleepSpeedupActionKind.None, Seen().Evaluate(false, true, false, 1).Kind);
    }

    [Fact]
    public void DoesNothingWhenSomeoneIsAwake()
    {
        Assert.Equal(SleepSpeedupActionKind.None, Seen().Evaluate(true, false, false, 1).Kind);
    }

    [Fact]
    public void DoesNotBoostWhilePaused()
    {
        Assert.Equal(SleepSpeedupActionKind.None, Seen().Evaluate(true, true, true, 1).Kind);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RestoresPreviousSpeedWhenSomeoneWakes(int previous)
    {
        var policy = Seen();
        policy.Evaluate(true, true, false, previous);
        var action = policy.Evaluate(true, false, false, 2);
        Assert.Equal(SleepSpeedupActionKind.Restore, action.Kind);
        Assert.Equal(previous, action.Speed);
        Assert.False(policy.IsBoosted);
    }

    [Fact]
    public void RestoresWhenDisabledMidSleep()
    {
        var policy = Seen();
        policy.Evaluate(true, true, false, 1);
        Assert.Equal(SleepSpeedupActionKind.Restore, policy.Evaluate(false, true, false, 2).Kind);
    }

    [Fact]
    public void RespectsManualSpeedChangeUntilEveryoneWakes()
    {
        var policy = Seen();
        policy.Evaluate(true, true, false, 1);
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, true, false, 1).Kind);
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, true, false, 1).Kind);
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, false, false, 1).Kind);
        Assert.Equal(SleepSpeedupActionKind.Boost, policy.Evaluate(true, true, false, 1).Kind);
    }

    [Fact]
    public void DoesNotRestoreWhenPlayerAlreadyChoseMaximum()
    {
        var policy = Seen();
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, true, false, 2).Kind);
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, false, false, 2).Kind);
    }

    [Fact]
    public void AdoptsMaximumSpeedAfterLoadingSaveAtNight()
    {
        var policy = new SleepSpeedupPolicy();
        Assert.Equal(SleepSpeedupActionKind.None, policy.Evaluate(true, true, false, 2).Kind);
        var action = policy.Evaluate(true, false, false, 2);
        Assert.Equal(SleepSpeedupActionKind.Restore, action.Kind);
        Assert.Equal(1, action.Speed);
    }
}
