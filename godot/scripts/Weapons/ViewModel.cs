using Arpg.Client.World;
using Godot;

namespace Fps.Client.Weapons;

/// <summary>
/// The first-person weapon (FPS-LAW WEAP-09, WEAP-11, MOVE-06): the held item's real model, oversized,
/// rendered by a second camera in its own world at its own FOV so it never intersects walls and keeps
/// its silhouette at any main FOV. Sway follows mouse motion with lag, bob follows ground speed and
/// settles within 300 ms of stopping, a shot kicks the model back and it settles, a switch raises the
/// new weapon from below in 150 ms. None of this moves the aim ray: the camera kick lives on the body.
/// Arms come later; until then the fallback clause of WEAP-09 applies.
///
/// Sizing: a SubViewportContainer under a CanvasLayer does not push its rect into the SubViewport at
/// add time (the container's rect is still empty in _Ready, so the viewport was left at 2×2 — bug 1 of
/// the 2026-09-08 handoff). The size is therefore taken from the window explicitly, here and whenever
/// the window resizes, and the container is given the same explicit size.
///
/// Model axes: the baked item GLBs lie along local +X with the business end (muzzle, staff head, bow
/// tip) at +X (verified with the M2 pickup capture: (0,0,90) stands them upright, head up). A +Y
/// rotation of ~95° points +X down the camera's −Z with a slight inward yaw toward the reticle.
/// </summary>
public partial class ViewModel : SubViewportContainer
{
    private SubViewport _viewport = null!;
    private Camera3D _camera = null!;
    private Node3D _pivot = null!;
    private Node3D? _flame;
    private Node3D? _model;
    private Vector3 _restOffset = new(0.36f, -0.30f, -0.62f);
    private Vector3 _swayOffset;
    private ImmediateMesh? _string;
    private Node3D? _quarrel;
    private Vector3 _limbA, _limbB;
    private float _releaseAge = 1f;
    private float _swayYaw, _swayPitch;
    private float _bobPhase;
    private float _bobAmount;
    private float _kick, _swing;
    private bool _heavySwing;
    /// <summary>A fixture holds one moment of a swing (0 start, 1 end) so the arc can be judged frame by frame.</summary>
    public float? HeldSwing { get; set; }
    private float _raise;
    private string? _weaponId;
    private string _family = "";
    /// <summary>The weapon's business end in pivot space (the +X extent of the model's bounds through its pose), where the cast phase plays (DEC-044).</summary>
    private Vector3 _muzzleLocal = new(0f, 0f, -0.3f);

    public string? WeaponId => _weaponId;
    public float SwayAmount { get; set; } = 0.0035f;
    public float BobAmplitude { get; set; } = 0.035f;
    /// <summary>The render size actually given to the second camera (fixtures assert it is the window).</summary>
    public Vector2I RenderSize => _viewport.Size;
    public int MeshCount => _model is null ? 0 : PackGltf.FindNodes<MeshInstance3D>(_model).Count();
    public float Kick01 => _kick;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Stretch = false; // the size is pushed explicitly (ApplySize); stretch would refuse manual sizing
        _viewport = new SubViewport
        {
            TransparentBg = true,
            OwnWorld3D = true,
            World3D = new World3D(),
            HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = Viewport.Msaa.Msaa2X,
        };
        AddChild(_viewport);
        ApplySize();
        GetTree().Root.SizeChanged += ApplySize;
        _camera = new Camera3D { Fov = 60f, Near = 0.01f, Far = 10f };
        _viewport.AddChild(_camera);
        _camera.MakeCurrent(); // a camera made current before it is inside its viewport is not registered
        _pivot = new Node3D { Name = "Pivot", Position = _restOffset };
        _camera.AddChild(_pivot);
        var env = new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0, 0, 0, 0),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.9f, 0.85f, 0.8f), AmbientLightEnergy = 1.0f,
            },
        };
        _viewport.AddChild(env);
        var key = new DirectionalLight3D { LightEnergy = 1.1f, LightColor = new Color(1f, 0.93f, 0.85f), ShadowEnabled = false };
        key.RotationDegrees = new Vector3(-35f, 40f, 0f);
        _viewport.AddChild(key);
    }

    public override void _ExitTree()
    {
        if (IsInsideTree()) GetTree().Root.SizeChanged -= ApplySize;
    }

    private void ApplySize()
    {
        Vector2 size = GetViewport().GetVisibleRect().Size;
        Position = Vector2.Zero;
        Size = size;
        _viewport.Size = new Vector2I(Mathf.Max(2, (int)size.X), Mathf.Max(2, (int)size.Y));
    }

    /// <summary>Swap the held model. Family decides the pose: bows stand, guns and wands point forward, staves lean.
    /// Offsets are in camera space at the 60° view FOV: +X right, +Y up, −Z forward (WEAP-09: lower-right, oversized).</summary>
    public void SetWeapon(string weaponId, string family, Node3D? model, float scale, Color? glow = null)
    {
        _model?.QueueFree();
        _flame?.QueueFree();
        _flame = null;
        _string = null;
        _quarrel = null;
        _releaseAge = 1;
        _model = model;
        _weaponId = weaponId;
        _family = family;
        _swing = _kick = 0;
        (Basis basis, Vector3 offset) = Pose(family);
        _restOffset = offset;
        _raise = 1f; // WEAP-03: 150 ms raise from below
        if (model is null) return;
        _pivot.AddChild(model);
        model.Transform = new Transform3D(basis.Scaled(Vector3.One * scale), Vector3.Zero);
        Aabb bounds = new();
        bool any = false;
        var limbPoints = new List<Vector3>();
        foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(model))
        {
            Transform3D local = Transform3D.Identity;
            for (Node3D? n = mesh; n is not null && n != model; n = n.GetParent() as Node3D) local = n.Transform * local;
            Aabb box = local * mesh.GetAabb();
            if (family is "bow" or "crossbow" && mesh.Mesh != null)
            {
                // Blackcrow has a separate narrow quarrel mesh. Keep the stock visible during recovery.
                if (family == "crossbow" && box.Size.Z < .1f && mesh != model) _quarrel = mesh;
                for (int i=0; i<mesh.Mesh.GetSurfaceCount(); i++)
                {
                    using var arrays = mesh.Mesh.SurfaceGetArrays(i);
                    foreach (Vector3 point in arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                        limbPoints.Add(local * point);
                }
            }
            bounds = any ? bounds.Merge(box) : box;
            any = true;
        }
        // The baked item GLBs lie along +X with the business end at +X (see the class note); the bow's tip is its top.
        Vector3 tip = any ? new Vector3(bounds.End.X, family == "bow" ? bounds.GetCenter().Y : bounds.GetCenter().Y, bounds.GetCenter().Z) : new Vector3(0.6f, 0f, 0f);
        _muzzleLocal = model.Transform * tip;
        if (glow is { } tint)
        {
            // DEC-100. The source torch and Flame Wrath burn. The wake's strands trail along +Z, so turn +Z up.
            _flame = new Node3D { Name = "Flame", Position = model.Transform * (tip - Vector3.Right * bounds.Size.X * .07f), Rotation = new Vector3(-Mathf.Pi / 2f, 0f, 0f) };
            _pivot.AddChild(_flame);
            SpellMotion.Wake(_flame, tint, .11f);
        }
        if (limbPoints.Count > 0)
        {
            // WEAP-09/11. Endpoints follow the actual limb tips of the seeded source item.
            float Axis(Vector3 v) => family == "bow" ? v.X : v.Z;
            _limbA = limbPoints.MinBy(Axis);
            _limbB = limbPoints.MaxBy(Axis);
            _string = new ImmediateMesh();
            model.AddChild(new MeshInstance3D { Mesh = _string, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("bd9d6f"), Roughness = .75f,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled } });
            UpdateString(0);
        }
        GD.Print($"[viewmodel] {weaponId} ({family}) viewport {_viewport.Size} meshes {MeshCount} camera current {_camera.Current}");
    }

    /// <summary>Per-family rest pose (model basis, pivot offset in camera space). Tuned on the M2 view-model
    /// captures at 16:9 and 21:9 (_work/viewmodel-qa) against Nico's Quake reference: the weapon is anchored at
    /// the bottom-right edge and its business end converges on the reticle.</summary>
    public static (Basis basis, Vector3 offset) Pose(string family)
    {
        if (family == "bow")
        {
            // DEC-097. Measured on the source models: limb tips at local Y +.28, grip near 0, so the string side is +Y and
            // the back is −Y. Stand it up (+X → +Y), then turn it until the string is on the archer's side and the back
            // points into the scene. 90° would be dead ahead; a little past it aims in at the reticle and shows the profile.
            Basis upright = new(Vector3.Back, Mathf.DegToRad(90f));
            Basis cant = new(Vector3.Up, Mathf.DegToRad(108f));
            Basis lean = new(Vector3.Back, Mathf.DegToRad(14f));
            return (lean * cant * upright, new Vector3(0.48f, -0.53f, -1.07f)); // dropped so the grip sits off the bottom edge
        }
        (Vector3 rotation, Vector3 offset) = EulerPose(family);
        return (Basis.FromEuler(new Vector3(Mathf.DegToRad(rotation.X), Mathf.DegToRad(rotation.Y), Mathf.DegToRad(rotation.Z))), offset);
    }

    private static (Vector3 rotation, Vector3 offset) EulerPose(string family) => family switch
    {
        // Nico, 2026-09-08 (overrides the first tuning): lower, starting further right, angled in toward
        // the centre, and smaller — the first pass was "very big to visual detriment" (DEC-031).
        // A bow stands from the lower-right corner leaning toward the centre, canted so its profile reads.
        // A staff leans in from the lower-right: head toward the reticle, butt off the corner.
        "staff" => (new Vector3(4f, 101f, 19f), new Vector3(0.43f, -0.49f, -0.68f)),
        // A wand is short: a little closer so it still reads.
        "wand" => (new Vector3(2f, 102f, 12f), new Vector3(0.42f, -0.40f, -0.52f)),
        "crossbow" => (new Vector3(-3, 99, 5), new Vector3(.35f, -.39f, -.72f)),
        "sword" => (new Vector3(0, 99, 51), new Vector3(.46f, -.43f, -.68f)),
        "axe" => (new Vector3(0, 104, 43), new Vector3(.52f, -.54f, -.79f)),
        // Guns: from the lower-right corner, barrel into the scene converging on the reticle (Nico: "angle forward more").
        _ => (new Vector3(-1f, 97f, 2f), new Vector3(0.40f, -0.42f, -0.58f)),
    };

    /// <summary>World-scale multiplier per family (DEC-031: 1.0–1.2×, down from DEC-015's 1.4–1.8×).</summary>
    public static float ScaleFor(string family) => family switch { "wand" => 1.24f, "axe" => .82f, "sword" => 1f, "crossbow" => 1f, "bow" => 0.85f, "gun" => 1.1f, _ => 1.2f };

    private void UpdateString(float dt)
    {
        if (_string == null) return;
        bool bow = _family == "bow";
        float cycle = bow ? .16f : .54f;
        if (_releaseAge > cycle && dt > 0) return;
        _releaseAge += dt;
        float t = Mathf.Min(1,_releaseAge/cycle);
        if (_quarrel != null) _quarrel.Visible = t > .74f;
        float draw = Mathf.SmoothStep(.14f,1,t);
        var center = (_limbA+_limbB)*.5f;
        var notch = center + (bow ? Vector3.Up*.31f : Vector3.Left*.53f) * draw;
        notch += (bow ? Vector3.Back : Vector3.Up)*(.008f*Mathf.Sin(t*37)*(1-t));
        var width = (bow ? Vector3.Back : Vector3.Up)*.0024f;
        _string.ClearSurfaces();
        _string.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        _string.SurfaceSetNormal(bow ? Vector3.Up : Vector3.Left);
        foreach (var point in new[] { _limbA, notch, _limbB })
        {
            _string.SurfaceAddVertex(point-width);
            _string.SurfaceAddVertex(point+width);
        }
        _string.SurfaceEnd();
    }

    /// <summary>DEC-097. The great axe cuts right to left: a short cock over the right shoulder, one level sweep with the
    /// edge leading, out past the left of the view, and back up from its own corner. It never plays the cut in reverse.</summary>
    private void AxeSwing(float u)
    {
        const float cocked = .11f, through = .5f, gone = .62f;
        // Offsets from the rest pose: position (camera space), then pitch, yaw and roll.
        Vector3 cockAt = new(.10f, _heavySwing ? .30f : .18f, .10f), cockTurn = new(-.10f, -.62f, -.30f);
        Vector3 endAt = new(-1.02f, _heavySwing ? -.12f : .17f, -.02f), endTurn = new(_heavySwing ? -.72f : -.46f, 1.62f, .30f);
        Vector3 at, turn;
        if (u < cocked)
        {
            float k = Mathf.SmoothStep(0f, 1f, u / cocked);
            at = cockAt * k; turn = cockTurn * k;
        }
        else if (u < gone)
        {
            float k = Mathf.Clamp((u - cocked) / (through - cocked), 0f, 1.25f);
            float cut = k * k * (3f - 2f * Math.Min(1f, k)); // fast through the middle
            at = cockAt.Lerp(endAt, cut);
            at.Z -= .30f * Mathf.Sin(Mathf.Pi * Math.Min(1f, k)); // the arms reach out at the centre of the arc
            at.Y += .10f * Mathf.Sin(Mathf.Pi * Math.Min(1f, k));
            turn = cockTurn.Lerp(endTurn, cut);
        }
        else
        {
            float k = Mathf.SmoothStep(0f, 1f, (u - gone) / (1f - gone));
            at = new Vector3(.12f, -.85f, .05f) * (1f - k); turn = new Vector3(.25f, -.15f, 0f) * (1f - k);
        }
        _pivot.Position += at;
        _pivot.Rotation += turn;
    }

    public void Kick(float strength, bool secondary = false)
    {
        _kick = Mathf.Min(1f, _kick + strength);
        _releaseAge = 0;
        if (_family is "sword" or "axe") { _swing = 1; _heavySwing = secondary; }
    }

    public void EmitGunSmoke(Texture2D texture)
    {
        if(_model is null || _family!="gun")return;
        var smoke=new GunSmoke(texture);
        _camera.AddChild(smoke);
        smoke.Position=_pivot.Transform*_muzzleLocal; // Detach from later recoil/switching.
    }

    /// <summary>Play a kit's cast phase at the weapon's business end inside the view-model world (DEC-044: it can neither clip a
    /// wall nor hide behind the weapon, which is what happened while it lived on the eye camera). Returns false when no model is held.</summary>
    public bool PresentCast(Node3D fx, double seconds = 0.35)
    {
        if (_model is null || !IsInsideTree()) return false;
        fx.Scale = Vector3.One * 0.3f;
        _pivot.AddChild(fx);
        fx.Position = _muzzleLocal;
        var timer = GetTree().CreateTimer(seconds);
        timer.Timeout += () => { if (GodotObject.IsInstanceValid(fx)) fx.QueueFree(); };
        return true;
    }

    /// <summary>Per frame: mouse delta in counts, ground speed in yd/s, whether on the floor.</summary>
    public void Update(Vector2 lookDelta, float groundSpeed, bool onGround, double delta)
    {
        float dt = (float)delta;
        UpdateString(dt);
        // Sway: lag behind the look with a short spring (WEAP-11: visible, settles fast).
        float targetYaw = Mathf.Clamp(-lookDelta.X * SwayAmount, -0.12f, 0.12f);
        float targetPitch = Mathf.Clamp(-lookDelta.Y * SwayAmount, -0.10f, 0.10f);
        _swayYaw = Mathf.Lerp(_swayYaw, targetYaw, 1f - MathF.Exp(-dt / 0.06f));
        _swayPitch = Mathf.Lerp(_swayPitch, targetPitch, 1f - MathF.Exp(-dt / 0.06f));
        // Bob: Quake-style figure-eight from ground speed, fading within 300 ms of stopping.
        float targetBob = onGround ? Mathf.Clamp(groundSpeed / 9f, 0f, 1f) : 0f;
        _bobAmount = Mathf.Lerp(_bobAmount, targetBob, 1f - MathF.Exp(-dt / 0.1f));
        _bobPhase += dt * 10.5f * Mathf.Max(0.2f, _bobAmount);
        Vector3 bob = new(MathF.Sin(_bobPhase) * BobAmplitude * _bobAmount, MathF.Abs(MathF.Cos(_bobPhase)) * BobAmplitude * 0.8f * _bobAmount, 0f);
        // Kick: back and up, exponential settle (WEAP-11). Staves and bows kick less in translation, more in pitch.
        _kick *= MathF.Exp(-dt / 0.07f);
        if (_kick < 0.002f) _kick = 0f;
        float kickBack = _family is "staff" or "bow" ? 0.10f : 0.16f;
        Vector3 kick = new(0f, _kick * 0.06f, _kick * kickBack);
        // Raise: from below, 150 ms.
        _raise = Mathf.MoveToward(_raise, 0f, dt / 0.15f);
        Vector3 raise = new(0f, -_raise * 0.5f, 0f);

        _pivot.Position = _restOffset + bob + kick + raise + _swayOffset;
        float tilt = _family switch { "bow" => -.18f, "staff" => .14f, "wand" => -.1f, _ => 0 };
        _pivot.Rotation = new Vector3(_swayPitch + _kick * .25f, _swayYaw,
            MathF.Sin(_bobPhase) * .01f * _bobAmount + tilt * _kick);
        if (HeldSwing is { } held) _swing = Mathf.Clamp(1f - held, .0001f, 1f);
        if (_swing > 0 && _family == "axe")
        {
            if (HeldSwing is null) _swing = Math.Max(0, _swing - dt / (_heavySwing ? .74f : .61f));
            AxeSwing(1f - _swing);
        }
        else if (_swing > 0)
        {
            _swing = Math.Max(0, _swing - dt / .36f);
            float arc = Mathf.Sin(Mathf.Pi * (1 - _swing)) * Mathf.Sqrt(_swing) * 1.34f;
            bool thrust = _heavySwing && _family == "sword";
            _pivot.Position += new Vector3(thrust ? -.25f : -.75f, .07f, thrust ? -.55f : -.16f) * arc;
            _pivot.Rotation += new Vector3(thrust ? -.7f : -.3f, thrust ? 0 : .56f, thrust ? 0 : .66f) * arc;
        }
    }
}
