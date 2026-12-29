using System.Numerics;
using Fps.Core.Movement;
using Xunit;

namespace Fps.Core.Tests;

/// <summary>MOVE-08 (DEC-107): Quake's water.</summary>
public class SwimTests
{
    private static readonly MovementTuning T = MovementTuning.Default;
    private static MovementState Run(MovementInput input, float pitch, bool rise, float seconds, Vector3 start = default)
    {
        var s = new MovementState(start, false);
        for (int i = 0; i < seconds * 60; i++) s = QuakeMovement.Swim(s, input, pitch, rise, 1 / 60f, T);
        return s;
    }

    [Fact] public void YouSwimWhereYouLook()
    {
        var level = Run(new(1, 0, 0, false), 0, false, 2).Velocity;
        Assert.InRange(level.Length(), T.GroundSpeed * .55f, T.GroundSpeed * T.SwimFactor + .01f);
        Assert.True(level.Z < 0 && MathF.Abs(level.Y) < .01f);
        var down = Run(new(1, 0, 0, false), -1.2f, false, 2).Velocity;
        Assert.True(down.Y < -T.GroundSpeed * .4f, $"{down}");
        Assert.True(Run(new(1, 0, 0, false), 1.2f, false, 2).Velocity.Y > T.GroundSpeed * .4f);
    }
    [Fact] public void SpaceRisesAndNothingSinksSlowly()
    {
        Assert.True(Run(MovementInput.None, 0, true, 1).Velocity.Y > T.GroundSpeed * .5f);
        Assert.InRange(Run(MovementInput.None, 0, false, 2).Velocity.Y, -T.GroundSpeed * T.SinkFactor - .01f, -.5f);
    }
    [Fact] public void WaterStopsAFall() => Assert.True(Run(MovementInput.None, 0, false, 1, new Vector3(0, -30, 0)).Velocity.Y > -3.5f);
    [Fact] public void TheHeaveIsAsHighAsTheLedgeAndNoHigher()
    {
        foreach (float h in new[] { .8f, 1.6f, 3.2f }) { float v = T.ClimbOut(h); Assert.InRange(v * v / (2 * T.Gravity), h + .1f, h + .3f); }
        Assert.Equal(T.ClimbOut(T.ClimbOutReach), T.ClimbOut(9));
    }
}
