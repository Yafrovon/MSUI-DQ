using System.Numerics;
using Fps.Core;
using Fps.Core.Movement;
using Xunit;

namespace Fps.Core.Tests.Movement;

/// <summary>Fixtures for FPS-LAW MOVE-01 (speed), MOVE-02 (air control), MOVE-03 (jump/gravity).
/// These are the unit-test layer of the evidence policy; the Godot integration adds the sweep.</summary>
public class QuakeMovementTests
{
    private static readonly MovementTuning T = MovementTuning.Default;

    private static MovementState Run(MovementState s, MovementInput input, float seconds, bool onGround = true)
    {
        int ticks = (int)MathF.Round(seconds * Tick.Hz);
        for (int i = 0; i < ticks; i++)
        {
            s = QuakeMovement.Step(s with { OnGround = onGround }, input, Tick.Seconds, T);
        }
        return s;
    }

    [Fact]
    public void ForwardInputReachesGroundSpeedAndNeverExceedsIt()
    {
        var s = MovementState.Rest;
        var input = new MovementInput(1f, 0f, 0f, false);
        float max = 0f;
        for (int i = 0; i < 2 * Tick.Hz; i++)
        {
            s = QuakeMovement.Step(s, input, Tick.Seconds, T);
            max = MathF.Max(max, s.HorizontalSpeed);
        }
        Assert.InRange(s.HorizontalSpeed, T.GroundSpeed * 0.99f, T.GroundSpeed * 1.001f);
        Assert.True(max <= T.GroundSpeed * 1.001f, $"overshoot {max}");
    }

    [Fact]
    public void StrafeBackwardAndDiagonalAreAsFastAsForward()
    {
        float fwd = Run(MovementState.Rest, new MovementInput(1f, 0f, 0f, false), 2f).HorizontalSpeed;
        float strafe = Run(MovementState.Rest, new MovementInput(0f, 1f, 0f, false), 2f).HorizontalSpeed;
        float back = Run(MovementState.Rest, new MovementInput(-1f, 0f, 0f, false), 2f).HorizontalSpeed;
        float diag = Run(MovementState.Rest, new MovementInput(1f, 1f, 0f, false), 2f).HorizontalSpeed;
        Assert.InRange(strafe, fwd * 0.99f, fwd * 1.01f);
        Assert.InRange(back, fwd * 0.99f, fwd * 1.01f);
        Assert.InRange(diag, fwd * 0.99f, fwd * 1.01f);
    }

    [Fact]
    public void YawZeroFacesNegativeZAndTurningLeftFacesNegativeX()
    {
        var s0 = Run(MovementState.Rest, new MovementInput(1f, 0f, 0f, false), 1f);
        Assert.True(s0.Velocity.Z < -1f && MathF.Abs(s0.Velocity.X) < 1e-3f);
        var s1 = Run(MovementState.Rest, new MovementInput(1f, 0f, MathF.PI / 2f, false), 1f);
        Assert.True(s1.Velocity.X < -1f && MathF.Abs(s1.Velocity.Z) < 1e-3f);
    }

    [Fact]
    public void FrictionStopsWithinOneSecondAndDeadStops()
    {
        var s = new MovementState(new Vector3(0f, 0f, -T.GroundSpeed), true);
        int ticks = 0;
        while (s.HorizontalSpeed > 0f && ticks < 5 * Tick.Hz)
        {
            s = QuakeMovement.Step(s, MovementInput.None, Tick.Seconds, T);
            ticks++;
        }
        Assert.Equal(0f, s.HorizontalSpeed);
        Assert.True(ticks <= Tick.Hz * 1.2f, $"took {ticks} ticks");
    }

    [Fact]
    public void AirControlBendsVelocityWithoutFriction()
    {
        var launch = new MovementState(new Vector3(0f, 3f, -T.GroundSpeed), false);
        var s = Run(launch, new MovementInput(0f, 1f, 0f, false), 0.5f, onGround: false);
        Assert.True(s.Velocity.X > 0.3f, $"no lateral gain: {s.Velocity.X}");
        Assert.True(s.HorizontalSpeed >= T.GroundSpeed * 0.999f, $"air friction leaked: {s.HorizontalSpeed}");
        // The air cap keeps the added speed small: this is control, not a second run speed.
        Assert.True(s.Velocity.X < 1.5f, $"air accel too strong: {s.Velocity.X}");
    }

    [Fact]
    public void JumpApexIsAboutOnePointTwoFiveYards()
    {
        var s = QuakeMovement.Step(MovementState.Rest, new MovementInput(0f, 0f, 0f, true), Tick.Seconds, T);
        Assert.Equal(T.JumpVelocity, s.Velocity.Y);
        float y = 0f, apex = 0f;
        s = s with { OnGround = false };
        for (int i = 0; i < 2 * Tick.Hz; i++)
        {
            y += s.Velocity.Y * Tick.Seconds;
            apex = MathF.Max(apex, y);
            s = QuakeMovement.Step(s, MovementInput.None, Tick.Seconds, T);
            if (y < 0f) break;
        }
        Assert.InRange(apex, 1.25f * 0.9f, 1.25f * 1.1f);
    }

    [Fact]
    public void StepIsDeterministic()
    {
        var input = new MovementInput(0.7f, -0.3f, 0.4f, false);
        var a = Run(MovementState.Rest, input, 1.5f);
        var b = Run(MovementState.Rest, input, 1.5f);
        Assert.Equal(a, b);
    }
}
