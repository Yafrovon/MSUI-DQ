using Arpg.Client.World;
using Fps.Core.Movement;
using Godot;

namespace Fps.Client.Player;

/// <summary>
/// The player body (FPS-LAW MOVE-01..07, ENG-02): a capsule that asks <see cref="QuakeMovement"/> for
/// this tick's velocity and lets Jolt sweep it against the WMO collision with wall sliding, floor
/// snapping and a manual stair step (Godot's CharacterBody3D has none). Look is applied to the camera
/// every rendered frame from raw mouse deltas (MOVE-05); the body itself never rotates, so physics
/// interpolation of its transform stays clean. Nothing here decides gameplay: the core does.
/// </summary>
public partial class PlayerBody : CharacterBody3D
{
    public const uint PlayerLayer = 1u << 3;
    /// <summary>DEC-106: the edge of a chapter. Nothing but the player touches it; shots and sight pass.</summary>
    public const uint ZoneEdgeLayer = 1u << 20;

    private MovementTuning _tuning = MovementTuning.Default;
    public void SetSpeedBoost(int percent) => _tuning = MovementTuning.Default.WithSpeedBoost(percent);
    private MovementState _state = MovementState.Rest;
    private Camera3D _camera = null!;
    private float _yaw, _pitch;
    private bool _jumpQueued;
    private int _stepUps;
    private float _kick;

    /// <summary>MOVE-06: a bounded camera kick (≤ 1.5°) that fully recovers within 150 ms and never
    /// accumulates; the aim ray between shots is exactly where the player left it.</summary>
    public void Kick(float degrees) => _kick = Mathf.Min(Mathf.DegToRad(1.5f), _kick + Mathf.DegToRad(degrees));

    /// <summary>An enemy push (MOVE-04: the only control-adjacent effect allowed): velocity added once, then
    /// Quake friction and the player's own input take over as usual.</summary>
    public void Push(Vector3 velocity) => _state = _state with { Velocity = _state.Velocity + FromGodot(velocity), OnGround = false };

    /// <summary>Radians per mouse count. Options expose it as degrees per count.</summary>
    public float Sensitivity { get; set; } = 0.0025f;
    public bool InvertY { get; set; }
    public bool InputEnabled { get; set; } = true;
    /// <summary>QA fixtures drive the body through here instead of the keyboard (FPS-LAW §12:
    /// injected application input, labelled as such). Jump is consumed once per set.</summary>
    public bool Scripted { get; set; }
    public ScriptedMove ScriptedInput { get; set; }
    public readonly record struct ScriptedMove(float Forward, float Strafe, bool Jump);
    public Camera3D Camera => _camera;
    public float Yaw => _yaw;
    public float Pitch => _pitch;
    public MovementState State => _state;
    public MovementTuning Tuning => _tuning;
    public int StepUpCount => _stepUps;
    /// <summary>Mouse counts since the last frame (for the view model's sway); cleared each frame.</summary>
    public Vector2 LookDelta { get; private set; }

    public override void _Ready()
    {
        CollisionLayer = PlayerLayer;
        CollisionMask = RegionScene.WorldLayer | RegionScene.TerrainLayer | ZoneEdgeLayer;
        FloorSnapLength = _tuning.StepHeight;
        FloorMaxAngle = Mathf.DegToRad(50f);
        FloorStopOnSlope = true;
        FloorConstantSpeed = true;
        MotionMode = MotionModeEnum.Grounded;

        var shape = new CollisionShape3D
        {
            Name = "Capsule",
            Shape = new CapsuleShape3D { Radius = _tuning.CapsuleRadius, Height = _tuning.CapsuleHeight },
            Position = new Vector3(0f, _tuning.CapsuleHeight * 0.5f, 0f),
        };
        AddChild(shape);

        _camera = new Camera3D
        {
            Name = "Eye",
            Fov = 74f,
            Near = 0.05f,
            Far = 3000f,
            Position = new Vector3(0f, _tuning.EyeHeight, 0f),
            Current = true,
            // The body is interpolated; the eye's rotation is per frame (MOVE-05), so the camera itself must not be,
            // or Godot warns every frame that the interpolated camera moved outside the physics step.
            PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off,
        };
        AddChild(_camera);
        ApplyLook();
    }

    /// <summary>Put the feet at <paramref name="feet"/> facing <paramref name="yaw"/>, at rest.</summary>
    public void Place(Vector3 feet, float yaw, float pitch = 0)
    {
        GlobalPosition = feet;
        Velocity = Vector3.Zero;
        _state = MovementState.Rest;
        _yaw = yaw;
        _pitch = pitch;
        _jumpQueued = false;
        ApplyLook();
        ResetPhysicsInterpolation();
    }

    /// <summary>Point the eye at a world position (fixtures only; a player aims with the mouse).</summary>
    public void AimAt(Vector3 worldPoint)
    {
        Vector3 to = worldPoint - _camera.GlobalPosition;
        float flat = new Vector2(to.X, to.Z).Length();
        if (flat < 1e-4f && MathF.Abs(to.Y) < 1e-4f) return;
        _yaw = MathF.Atan2(-to.X, -to.Z);
        _pitch = Mathf.Clamp(MathF.Atan2(to.Y, flat), Mathf.DegToRad(-89f), Mathf.DegToRad(89f));
        ApplyLook();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!InputEnabled) return;
        switch (e)
        {
            case InputEventMouseMotion motion when Input.MouseMode == Input.MouseModeEnum.Captured:
                LookDelta += motion.Relative;
                _yaw -= motion.Relative.X * Sensitivity;
                _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * Sensitivity * (InvertY?-1:1), Mathf.DegToRad(-89f), Mathf.DegToRad(89f));
                ApplyLook();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space }:
                _jumpQueued = true; // MOVE-03: one press, one jump; Quake needs a release between jumps
                break;
        }
    }

    public override void _Process(double delta)
    {
        // Exponential recovery with a 30 ms time constant: below 1 % of the kick after 140 ms.
        if (_kick > 0f) _kick = _kick * MathF.Exp(-(float)delta / 0.03f);
        if (_kick < 1e-4f) _kick = 0f;
        ApplyLook();
        ConsumedLookDelta = LookDelta;
        LookDelta = Vector2.Zero;
    }

    /// <summary>The look delta of the frame just applied (read by the view model after the body's process).</summary>
    public Vector2 ConsumedLookDelta { get; private set; }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        float forward = 0f, strafe = 0f;
        if (Scripted)
        {
            forward = ScriptedInput.Forward;
            strafe = ScriptedInput.Strafe;
            if (ScriptedInput.Jump) { _jumpQueued = true; ScriptedInput = ScriptedInput with { Jump = false }; }
        }
        else if (InputEnabled && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (Input.IsPhysicalKeyPressed(Key.W)) forward += 1f;
            if (Input.IsPhysicalKeyPressed(Key.S)) forward -= 1f;
            if (Input.IsPhysicalKeyPressed(Key.D)) strafe += 1f;
            if (Input.IsPhysicalKeyPressed(Key.A)) strafe -= 1f;
        }
        if (SwimTick(forward, strafe, dt)) return;
        bool onGround = IsOnFloor();
        bool jump = _jumpQueued && onGround;
        _jumpQueued = false;

        var input = new MovementInput(forward, strafe, _yaw, jump);
        _state = QuakeMovement.Step(_state with { OnGround = onGround }, input, dt, _tuning);
        Velocity = ToGodot(_state.Velocity);

        if (onGround && !jump) TryStepUp(dt);
        MoveAndSlide();

        // Feed the swept result back so wall slides and floor contact are what the core sees next tick.
        _state = new MovementState(FromGodot(Velocity), IsOnFloor());
    }

    /// <summary>MOVE-08: the water surface over a pair of feet, or null on dry ground. Unset in Blackrock Depths.</summary>
    public Func<Vector3, float?>? Water { get; set; }
    public bool Swimming { get; private set; }
    /// <summary>The eye is under the surface.</summary>
    public bool Submerged { get; private set; }

    private bool SwimTick(float forward, float strafe, float dt)
    {
        float depth = Water?.Invoke(GlobalPosition) is { } surface ? surface - GlobalPosition.Y : 0f;
        Submerged = depth > _tuning.EyeHeight;
        bool was = Swimming; Swimming = depth > _tuning.SwimDepth;
        if (!Swimming) return false;
        bool rise = Scripted ? _jumpQueued : InputEnabled && Input.MouseMode == Input.MouseModeEnum.Captured && Input.IsPhysicalKeyPressed(Key.Space);
        _jumpQueued = false;
        if (!was) _state = _state with { Velocity = _state.Velocity * .6f }; // the plunge takes the edge off a fall
        _state = QuakeMovement.Swim(_state, new MovementInput(forward, strafe, _yaw, false), _pitch, rise, dt, _tuning);
        if (depth < _tuning.SurfaceDepth && (forward > 0f || rise) && LedgeAhead() is { } height)
        {
            Vector3 over = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw)) * 3f;
            _state = _state with { Velocity = new(over.X, _tuning.ClimbOut(height), over.Z) };
        }
        // Rising alone stops at the surface: the head comes out, the body does not fly.
        else if (depth < _tuning.SwimDepth + .15f && _state.Velocity.Y > 0f) _state = _state with { Velocity = _state.Velocity with { Y = 0f } };
        Velocity = ToGodot(_state.Velocity);
        MoveAndSlide();
        _state = new MovementState(FromGodot(Velocity), false);
        return true;
    }

    /// <summary>What stands around the body, for the swimming fixture: sixteen headings, and how far up it is free.</summary>
    public string Around()
    {
        var hit = new KinematicCollision3D(); string text = "";
        for (int i = 0; i < 16; i++) { Vector3 d = Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 16) * .7f; text += TestMove(GlobalTransform, d, hit) ? $"{i}:{hit.GetNormal().Y:F1} " : $"{i}:free "; }
        float up = 0; while (up < 4 && !TestMove(GlobalTransform, Vector3.Up * (up + .2f))) up += .2f;
        return text + $"up {up:F1}, heading {Mathf.PosMod(_yaw / Mathf.Tau * 16, 16):F1}, ledge {LedgeAhead():F1}";
    }

    /// <summary>Quake SV_CheckWaterJump: something solid in front that cannot be walked up, and room to stand above it. How far up.</summary>
    private float? LedgeAhead()
    {
        Vector3 ahead = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw)) * .7f;
        var hit = new KinematicCollision3D();
        if (!TestMove(GlobalTransform, ahead, hit)) return null;
        // A beach is walked, not leapt; but the round foot of the body can also catch on a low rim, and then it needs a small hop.
        if (hit.GetNormal().Y > .64f) return new Vector2(Velocity.X, Velocity.Z).Length() < 1f ? .8f : null;
        // A parapet is often a step with a second one behind it: clear a yard and a half if that can be done at all.
        float? near = null;
        for (float up = .8f; up <= _tuning.ClimbOutReach + .01f; up += .4f)
        {
            if (TestMove(GlobalTransform, Vector3.Up * up)) break;
            Transform3D raised = GlobalTransform.Translated(Vector3.Up * up);
            if (TestMove(raised, ahead)) continue;
            near ??= up;
            if (!TestMove(raised, ahead * 2.2f)) return up;
        }
        return near;
    }

    /// <summary>
    /// Stair step (MOVE-03: 0.5 yd without a jump). If this tick's horizontal motion is blocked, test the
    /// same motion from StepHeight higher; if that is free and there is walkable floor within StepHeight
    /// below the raised end point, lift the body by the riser height and let MoveAndSlide carry it over.
    /// </summary>
    private void TryStepUp(float dt)
    {
        var horizontal = new Vector3(Velocity.X, 0f, Velocity.Z);
        if (horizontal.LengthSquared() < 1e-4f) return;
        Vector3 motion = horizontal * dt;
        // Only a real riser counts: the ground-level sweep must stop early against something wall-like.
        var ground = new PhysicsTestMotionParameters3D { From = GlobalTransform, Motion = motion };
        var groundResult = new PhysicsTestMotionResult3D();
        if (!PhysicsServer3D.BodyTestMotion(GetRid(), ground, groundResult)) return;           // free
        if (groundResult.GetTravel().Length() >= motion.Length() * 0.5f) return;               // a bump or slope: sliding handles it
        if (groundResult.GetCollisionNormal().Y > 0.7f) return;                                 // walkable floor, not a riser

        Vector3 lift = Vector3.Up * _tuning.StepHeight;
        if (TestMove(GlobalTransform, lift)) return;                                            // ceiling above
        Transform3D raised = GlobalTransform.Translated(lift);
        var forward = new PhysicsTestMotionParameters3D { From = raised, Motion = motion };
        var forwardResult = new PhysicsTestMotionResult3D();
        bool blockedRaised = PhysicsServer3D.BodyTestMotion(GetRid(), forward, forwardResult);
        if (blockedRaised && forwardResult.GetTravel().Length() < motion.Length() * 0.9f) return; // still blocked: a wall

        var down = new PhysicsTestMotionParameters3D { From = raised.Translated(motion), Motion = Vector3.Down * (_tuning.StepHeight + 0.05f) };
        var downResult = new PhysicsTestMotionResult3D();
        if (!PhysicsServer3D.BodyTestMotion(GetRid(), down, downResult)) return;                // no floor within a step: a ledge, not a stair
        if (downResult.GetCollisionNormal().AngleTo(Vector3.Up) > FloorMaxAngle) return;
        float rise = _tuning.StepHeight + 0.05f - downResult.GetTravel().Length();
        if (rise <= 0.03f) return;
        GlobalPosition += Vector3.Up * (rise + 0.01f);
        _stepUps++;
    }

    private void ApplyLook()
    {
        if (_camera is null) return;
        Basis yawBasis = Basis.Identity.Rotated(Vector3.Up, _yaw);
        _camera.Basis = yawBasis.Rotated(yawBasis.X, Mathf.Clamp(_pitch + _kick, Mathf.DegToRad(-89f), Mathf.DegToRad(89f)));
    }

    private static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    private static System.Numerics.Vector3 FromGodot(Vector3 v) => new(v.X, v.Y, v.Z);
}
