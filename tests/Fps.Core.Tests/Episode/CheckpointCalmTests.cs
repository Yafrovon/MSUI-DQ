using Fps.Core.Run;
using Xunit;

namespace Fps.Core.Tests.Episode;

/// <summary>ENC-08, DEC-099: a save waits for the fight around it.</summary>
public class CheckpointCalmTests
{
    [Theory]
    [InlineData(false, 3, 0, true, false)]   // asleep beside the player
    [InlineData(true, 10, 0, false, true)]   // around the corner
    [InlineData(true, 40, 0, true, true)]    // shooting from across the hall
    [InlineData(true, 30, 0, false, false)]  // lost behind walls
    [InlineData(true, 10, -9, false, false)] // awake on the floor below
    [InlineData(true, 80, 0, true, false)]
    public void OnlyAnEnemyThatCanReachThePlayerHoldsTheSave(bool awake, float distance, float height, bool sees, bool threatens) =>
        Assert.Equal(threatens, CheckpointCalm.Threatens(awake, distance, height, sees));

    [Fact]
    public void ItSettlesAfterAMomentAndStartsOverWhenTheFightReturns()
    {
        var calm = new CheckpointCalm();
        for (int i = 0; i < 44; i++) calm.Tick(false, 1 / 60f);
        Assert.False(calm.Settled);
        calm.Tick(false, 1 / 60f);
        Assert.True(calm.Settled);
        calm.Tick(true, 1 / 60f);
        Assert.False(calm.Settled);
    }
}
