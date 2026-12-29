using System.Numerics;

namespace Fps.Core.Movement;

/// <summary>
/// Tuning for the player body (FPS-LAW MOVE-01..03, SPEC §8.1). Every value is in yards and seconds.
/// The Quake anchors are converted at 1 unit = 1 inch (36 units per yard): 320 ups → 8.9 yd/s,
/// 800 ups² → 22.2 yd/s², 270 ups → 7.5 yd/s (apex ≈ 1.27 yd), 30 ups air cap → 0.83 yd/s,
/// 100 ups stopspeed → 2.8 yd/s, 18 units step → 0.5 yd. Targets round those (DEF-03).
/// </summary>
public sealed record MovementTuning
{
    // DEC-076 / MOVE-01: 20% faster base, composed with the saved shared boost.
    public float GroundSpeed { get; init; } = 10.8f;
    /// <summary>Quake sv_accelerate: per-second fraction of wish speed added while under speed.</summary>
    public float GroundAccel { get; init; } = 10f;
    /// <summary>Quake sv_friction.</summary>
    public float Friction { get; init; } = 4f;
    /// <summary>Quake sv_stopspeed: below this, friction acts as if at this speed, so stops are crisp.</summary>
    public float StopSpeed { get; init; } = 3.36f;
    /// <summary>Quake air accelerate uses the same rate but caps the wish speed it can add toward.</summary>
    public float AirAccel { get; init; } = 10f;
    public float AirWishCap { get; init; } = 0.996f;
    public float Gravity { get; init; } = 22f;
    /// <summary>Vertical velocity applied on jump. sqrt(2 · 22 · 1.25) ≈ 7.42 for a 1.25 yd apex.</summary>
    public float JumpVelocity { get; init; } = 7.42f;
    public float StepHeight { get; init; } = 0.5f;
    public float CapsuleRadius { get; init; } = 0.45f;
    /// <summary>DEC-040: BRD is built at WoW's scale, so the Quake body (1.56 yd, eye 1.28) read as a crawl; Nico asked
    /// for about a yard more. The capsule is 2.4 yd and the eye 2.2 yd; speed, jump and step are unchanged.</summary>
    public float CapsuleHeight { get; init; } = 2.4f;
    public float EyeHeight { get; init; } = 2.2f;

    /// <summary>MOVE-08, Quake SV_WaterMove: seven tenths of the ground speed, and a slow sink with no keys held (60 of 320 ups).</summary>
    public float SwimFactor { get; init; } = .7f;
    public float SinkFactor { get; init; } = .19f;
    /// <summary>Water over the feet at which the body swims instead of wading, and above which it can no longer climb out.</summary>
    public float SwimDepth { get; init; } = 1.35f;
    public float SurfaceDepth { get; init; } = 2.1f;
    /// <summary>Quake SV_CheckWaterJump: how high a ledge can be climbed from the surface. 3.2 yd is the parapet of Stormwind's canals,
    /// so any wall there is a way out, not only a dock.</summary>
    public float ClimbOutReach { get; init; } = 3.2f;
    /// <summary>The heave for a ledge: just enough to clear it.</summary>
    public float ClimbOut(float height) => MathF.Sqrt(2f * Gravity * (MathF.Min(height, ClimbOutReach) + .2f));

    public static readonly MovementTuning Default = new();

    // DEC-072: horizontal feel changes together, without changing jump height or clocks.
    public MovementTuning WithSpeedBoost(int percent)
    {
        float scale = 1f + NormalizeBoost(percent) / 100f;
        return this with { GroundSpeed = GroundSpeed * scale, StopSpeed = StopSpeed * scale, AirWishCap = AirWishCap * scale };
    }
    public static int NormalizeBoost(int percent) => Math.Clamp((int)MathF.Round(percent / 5f) * 5, 0, 50);
}

/// <summary>Per-tick input. Forward/Strafe are in [-1, 1]; yaw is the look heading in radians
/// about +Y (0 = facing -Z, positive turns left, Godot convention). Jump is edge-triggered by the
/// caller (Quake requires releasing the key between jumps; the caller passes true once per press).</summary>
public readonly record struct MovementInput(float Forward, float Strafe, float YawRadians, bool Jump)
{
    public static readonly MovementInput None = new(0f, 0f, 0f, false);
}

/// <summary>Velocity is in yards per second in the Y-up pack space. OnGround comes from the
/// engine's floor test after the previous move (Godot: CharacterBody3D.IsOnFloor()).</summary>
public readonly record struct MovementState(Vector3 Velocity, bool OnGround)
{
    public static readonly MovementState Rest = new(Vector3.Zero, true);
    public float HorizontalSpeed => MathF.Sqrt(Velocity.X * Velocity.X + Velocity.Z * Velocity.Z);
}

/// <summary>
/// The Quake (1996) ground/air movement model as a pure function of state, input and dt.
/// Ground: friction toward stopspeed, then acceleration toward the wish direction, capped so the
/// horizontal speed never exceeds GroundSpeed along the wish direction. Air: no friction; acceleration
/// toward the wish direction but only up to AirWishCap of projected speed, which is what produces
/// air control and (if the player wants it) strafe-jumping (MOVE-02). Gravity every tick when
/// airborne; jump sets the vertical velocity from the ground (MOVE-03).
/// The caller then sweeps the body with this velocity against collision (Godot MoveAndSlide with
/// step-up), and feeds back OnGround. Nothing here ever removes control from the player (MOVE-04).
/// </summary>
public static class QuakeMovement
{
    public static MovementState Step(in MovementState state, in MovementInput input, float dt, MovementTuning t)
    {
        Vector3 vel = state.Velocity;
        (Vector3 wishDir, float wishSpeed) = Wish(input, t);

        if (state.OnGround)
        {
            vel = ApplyFriction(vel, dt, t);
            vel = Accelerate(vel, wishDir, wishSpeed, t.GroundAccel, dt);
            if (input.Jump)
            {
                vel.Y = t.JumpVelocity;
            }
            else
            {
                // Keep a small downward bias so the engine's floor test stays engaged on slopes.
                vel.Y = MathF.Min(vel.Y, 0f);
            }
        }
        else
        {
            vel = AirAccelerate(vel, wishDir, wishSpeed, t, dt);
            vel.Y -= t.Gravity * dt;
        }

        return new MovementState(vel, state.OnGround);
    }

    /// <summary>MOVE-08: one tick under water. The wish follows the eye up and down, friction works on all three axes and there is
    /// no gravity, only a slow sink when nothing is pressed. <paramref name="rise"/> is Space held.</summary>
    public static MovementState Swim(in MovementState state, in MovementInput input, float pitchRadians, bool rise, float dt, MovementTuning t)
    {
        float top = t.GroundSpeed * t.SwimFactor;
        float sin = MathF.Sin(input.YawRadians), cos = MathF.Cos(input.YawRadians), flat = MathF.Cos(pitchRadians);
        Vector3 wish = new Vector3(-sin * flat, MathF.Sin(pitchRadians), -cos * flat) * Math.Clamp(input.Forward, -1f, 1f) + new Vector3(cos, 0f, -sin) * Math.Clamp(input.Strafe, -1f, 1f);
        if (rise) wish += Vector3.UnitY;
        float length = wish.Length(), speed = top;
        if (length < 1e-4f) { wish = -Vector3.UnitY; speed = t.GroundSpeed * t.SinkFactor; } else wish /= length;
        Vector3 vel = state.Velocity;
        float now = vel.Length();
        if (now > 0f) vel *= MathF.Max(0f, now - dt * MathF.Max(now, t.StopSpeed) * t.Friction) / now;
        float add = speed - Vector3.Dot(vel, wish);
        if (add > 0f) vel += wish * MathF.Min(t.GroundAccel * speed * dt, add);
        return new MovementState(vel, false);
    }

    /// <summary>Wish direction in the XZ plane from the look yaw and the move axes; wish speed is
    /// GroundSpeed whenever there is any input (no walk toggle, MOVE-01), and diagonal input is
    /// normalised so strafing forward is not faster than running forward.</summary>
    public static (Vector3 dir, float speed) Wish(in MovementInput input, MovementTuning t)
    {
        float f = Math.Clamp(input.Forward, -1f, 1f);
        float s = Math.Clamp(input.Strafe, -1f, 1f);
        if (f == 0f && s == 0f) return (Vector3.Zero, 0f);
        float sin = MathF.Sin(input.YawRadians), cos = MathF.Cos(input.YawRadians);
        var forward = new Vector3(-sin, 0f, -cos);
        var right = new Vector3(cos, 0f, -sin);
        Vector3 wish = forward * f + right * s;
        float len = wish.Length();
        if (len < 1e-6f) return (Vector3.Zero, 0f);
        return (wish / len, t.GroundSpeed);
    }

    public static Vector3 ApplyFriction(Vector3 vel, float dt, MovementTuning t)
    {
        float speed = MathF.Sqrt(vel.X * vel.X + vel.Z * vel.Z);
        if (speed < 0.03f) return new Vector3(0f, vel.Y, 0f); // Quake: below 1 ups, stop dead.
        float control = speed < t.StopSpeed ? t.StopSpeed : speed;
        float newSpeed = MathF.Max(0f, speed - dt * control * t.Friction);
        float k = newSpeed / speed;
        return new Vector3(vel.X * k, vel.Y, vel.Z * k);
    }

    public static Vector3 Accelerate(Vector3 vel, Vector3 wishDir, float wishSpeed, float accel, float dt)
    {
        if (wishSpeed <= 0f) return vel;
        float current = vel.X * wishDir.X + vel.Z * wishDir.Z;
        float add = wishSpeed - current;
        if (add <= 0f) return vel;
        float accelSpeed = MathF.Min(accel * dt * wishSpeed, add);
        return vel + wishDir * accelSpeed;
    }

    public static Vector3 AirAccelerate(Vector3 vel, Vector3 wishDir, float wishSpeed, MovementTuning t, float dt)
    {
        if (wishSpeed <= 0f) return vel;
        float wishCapped = MathF.Min(wishSpeed, t.AirWishCap);
        float current = vel.X * wishDir.X + vel.Z * wishDir.Z;
        float add = wishCapped - current;
        if (add <= 0f) return vel;
        float accelSpeed = MathF.Min(t.AirAccel * wishSpeed * dt, add);
        return vel + wishDir * accelSpeed;
    }
}
