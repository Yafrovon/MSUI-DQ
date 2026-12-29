using Arpg.Client.World;
using Arpg.Core;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Core.Weapons;
using Fps.Core.Enemies;
using Godot;

namespace Fps.Client.Weapons;

/// <summary>What a shot did to something in the world (FPS-LAW WEAP-06: one damage funnel).</summary>
public readonly record struct HitInfo(float Damage, Vector3 Point, Vector3 Normal, Vector3 Direction, ShotArchetype Archetype, FireMode? Mode, int AttackerId = 0, bool HeadContact = false, bool Splash = false);

public interface IHittable
{
    void Hit(in HitInfo hit);
}

/// <summary>
/// The presentation and world side of the arsenal (FPS-LAW WEAP-05/06/11, MOVE-06): every tick the
/// engine-free <see cref="Arsenal"/> decides what fired; this node resolves it against Jolt (rays,
/// projectiles, sphere queries), applies damage through <see cref="IHittable.Hit"/>, and presents it
/// through the source spell kit's phases (cast at the muzzle, travel to the hit, impact at the hit),
/// a muzzle light and a bounded camera kick. Nothing here decides cadence, ammo or damage numbers.
/// </summary>
public partial class WeaponRig : Node3D
{
    public const uint HitMask = RegionScene.WorldLayer | RegionScene.TerrainLayer | Enemy.EnemyLayer;
    public const float HitscanRange = 200f;
    public const float TravelVisualSpeed = 120f;

    private readonly PlayerBody _body;
    private readonly PackSpellVisuals? _visuals;
    private readonly Node3D _fxRoot;
    private readonly Dictionary<int, SpellPresentationVariant> _variants = new();
    private readonly Random _spread = new(1);
    private OmniLight3D? _muzzleLight;
    private double _muzzleLightUntil;
    private float _muzzleEnergy = 6f;
    private bool _primaryPressed, _secondaryPressed, _tertiaryPressed;

    public Arsenal Arsenal { get; }
    public WeaponTable Table { get; }
    public bool Scripted { get; set; }
    public ArsenalInput ScriptedInput { get; set; }
    public int ShotsFired { get; private set; }
    /// <summary>The arsenal input applied this tick (the HUD's fire-mode row shows which button is down).</summary>
    public ArsenalInput LastInput { get; private set; }
    /// <summary>Presents a kit's cast phase on the view model (its own camera and world, so neither a wall nor the weapon
    /// clips it; Nico 2026-09-08, DEC-044). Returns false to fall back to the world-space muzzle.</summary>
    public Func<Node3D, bool>? CastPresenter { get; set; }
    public Action<int>? FireSound { get; set; }
    public Action<int>? ChannelSound { get; set; }
    /// <summary>DEC-101: a quieter layer under the shot, and the sound where it lands.</summary>
    public Action<int>? LayerSound { get; set; }
    public Action<int, Vector3>? ImpactSound { get; set; }
    private bool _impactSoundPlayed;
    public int HitsLanded { get; private set; }
    public int Impacts { get; private set; }
    public int ViewmodelCasts { get; private set; }
    public int ProjectilesLaunched { get; private set; }
    public float DamageDealt { get; private set; }
    public Action<float, Vector3>? DamagePlayer { get; set; }
    public Action<int>? HealPlayer { get; set; }
    /// <summary>A shot left the muzzle (ENEMY-08 wakes the room; the HUD may react).</summary>
    public event Action<ShotEvent>? Fired;
    /// <summary>A shot damaged something hittable (HUD-05 hit confirm).</summary>
    public event Action? HitLanded;

    private void ApplyHit(IHittable target, in HitInfo hit)
    {
        bool blocked = target is Enemy enemy && (enemy.ActivationHeld || enemy.Dead || enemy.Encounter?.Invulnerable == true);
        target.Hit(hit);
        if (blocked) return;
        Landed(hit.Damage);
        if (hit.Mode is { LifePerHit: > 0 } drain && target is Enemy)
        {
            // DEC-100. The Wraith Scythe takes a little life from everything it cuts.
            HealPlayer?.Invoke(drain.LifePerHit);
            SpellMotion.Impact(_fxRoot, hit.Point, new Color("4fe0a8"), .5f);
        }
    }

    private void Landed(float damage)
    {
        HitsLanded++;
        DamageDealt += damage;
        HitLanded?.Invoke();
    }

    public WeaponRig(PlayerBody body, WeaponTable table, PackSpellVisuals? visuals, Node3D fxRoot)
    {
        _body = body;
        Table = table;
        _visuals = visuals;
        _fxRoot = fxRoot;
        Arsenal = new Arsenal(table);
    }

    public override void _Ready()
    {
        _muzzleLight = new OmniLight3D { Name = "MuzzleLight", LightColor = new Color(1f, 0.85f, 0.6f), LightEnergy = 0f, OmniRange = 9f, ShadowEnabled = false, Position = new Vector3(0.3f, -0.2f, -0.8f) };
        _body.Camera.AddChild(_muzzleLight);
    }

    public override void _Process(double delta)
    {
        if (_muzzleLight is null) return;
        _muzzleLight.LightEnergy = Time.GetTicksMsec() / 1000.0 < _muzzleLightUntil ? _muzzleEnergy : 0f;
    }

    public override void _PhysicsProcess(double delta)
    {
        ArsenalInput input;
        if (Scripted) input = ScriptedInput;
        else if (_body.InputEnabled && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            int select = 0;
            for (int slot = 1; slot <= 9; slot++)
                if (Input.IsPhysicalKeyPressed((Key)((int)Key.Key1 + slot - 1))) select = slot;
            input = new ArsenalInput(
                _primaryPressed || Input.IsMouseButtonPressed(MouseButton.Left),
                _secondaryPressed || Input.IsMouseButtonPressed(MouseButton.Right),
                _tertiaryPressed || Input.IsMouseButtonPressed(MouseButton.Middle),
                select,
                _wheel);
            _wheel = 0;
        }
        else input = ArsenalInput.None;

        _primaryPressed = _secondaryPressed = _tertiaryPressed = false;

        LastInput = input;
        foreach (ShotEvent e in Arsenal.Tick(input, (float)delta)) Resolve(e);
    }

    private int _wheel;
    private double _beamVisualAt, _beamCastAt;
    // Keep a quick press/release between physics ticks (DEC-066); menus never latch fire.
    public override void _Input(InputEvent e)
    {
        if (Scripted || !_body.InputEnabled || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (e is InputEventMouseButton { Pressed: true } b)
        {
            if (b.ButtonIndex == MouseButton.Left) _primaryPressed = true;
            if (b.ButtonIndex == MouseButton.Right) _secondaryPressed = true;
            if (b.ButtonIndex == MouseButton.Middle) _tertiaryPressed = true;
        }
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.WheelUp) _wheel = -1;
            else if (button.ButtonIndex == MouseButton.WheelDown) _wheel = 1;
        }
    }

    // ── resolving a shot ────────────────────────────────────────────────────

    private void Resolve(in ShotEvent e)
    {
        if (e.Empty) return; // WEAP-04: the click; the HUD shows the empty count (no invented sound)
        FireMode mode = e.Definition;
        ShotArchetype archetype = mode.Archetype == ShotArchetype.Charge ? mode.Releases ?? ShotArchetype.Bolt : mode.Archetype;
        Camera3D cam = _body.Camera;
        Vector3 eye = cam.GlobalPosition;
        Vector3 dir = -cam.GlobalBasis.Z;
        Vector3 muzzle = eye + cam.GlobalBasis * new Vector3(0.3f, -0.2f, -0.8f);
        if (archetype == ShotArchetype.Beam)
        {
            ResolveBeam(e,eye,dir,muzzle);
            return;
        }
        ShotsFired++;
        _impactSoundPlayed = false;
        Fired?.Invoke(e);

        if (mode.LayerSoundKitId > 0) LayerSound?.Invoke(mode.LayerSoundKitId);
        PresentCast(mode, muzzle);
        if (Bullet(mode)) MagicBullet.Muzzle(_fxRoot, mode.Look, Tone(mode), muzzle, dir);
        _muzzleEnergy = 6f * mode.VisualScale * mode.VisualScale;
        _muzzleLightUntil = Time.GetTicksMsec() / 1000.0 + 0.06;
        _body.Kick(e.WeaponId == "starter-blunderbuss" && e.Mode == ModeSlot.Primary ? .7f : archetype switch { ShotArchetype.Pellets => 1.5f, ShotArchetype.Rocket => 1.2f, ShotArchetype.Pierce => 1.0f, ShotArchetype.Burst => 0.8f, _ => 0.4f });

        switch (archetype)
        {
            case ShotArchetype.Pierce when mode.ChainYards > 0:
                Seek(eye, dir, muzzle, mode);
                break;
            case ShotArchetype.Pierce when mode.InstantHit:
                InstantPierce(eye, dir, muzzle, mode);
                break;
            case ShotArchetype.Hitscan:
                Hitscan(eye, dir, muzzle, mode, mode.Damage);
                break;
            case ShotArchetype.Pellets:
                if (mode.CenterPellets && CenteredPellets(eye, dir, muzzle, mode)) break;
                for (int i = 0; i < mode.PelletCount; i++)
                    Hitscan(eye, Cone(dir, mode.SpreadDegrees), muzzle, mode, mode.Damage, present: i < 3 || mode.Look == ShotLook.Scatter);
                break;
            case ShotArchetype.Burst:
                Burst(eye, mode);
                break;
            default:
                int count = Math.Max(1, mode.ReleaseCount);
                for (int i = 0; i < count; i++)
                {
                    Vector3 d = count == 1 ? dir : Cone(dir, 3f);
                    Vector3 start = muzzle + cam.GlobalBasis.X * (count == 1 ? 0f : (i - (count - 1) * 0.5f) * 0.15f);
                    LaunchProjectile(start, d, mode, archetype);
                }
                break;
        }
    }

    // DEC-083: a centered shotgun blast resolves once, before wound animation moves the head.
    // No extra damage is added: all six pellets' budget goes to the crosshair target.
    private bool CenteredPellets(Vector3 eye, Vector3 dir, Vector3 muzzle, FireMode mode)
    {
        var query = PhysicsRayQueryParameters3D.Create(eye, eye + dir * HitscanRange, HitMask);
        query.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
        query.CollideWithAreas = mode.Physical;
        if (query.CollideWithAreas) query.CollisionMask |= EnemyHeadArea.HeadLayer;
        query.HitFromInside = true;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || hit["collider"].As<GodotObject>() is not IHittable target) return false;
        Vector3 point = (Vector3)hit["position"], normal = (Vector3)hit["normal"];
        ApplyHit(target, new HitInfo(mode.DirectDamage, point, normal, dir, ShotArchetype.Hitscan, mode));
        // Keep the source shotgun's multiple streaks, muzzle smoke and full blood spray.
        for (int i = 0; i < Math.Min(3,mode.PelletCount); i++)
        {
            bool impact = i == 0;
            Vector3 start = muzzle + _body.Camera.GlobalBasis.X * ((i-1)*.025f);
            Travel(mode.KitSpellId,start,point,TravelVisualSpeed,
                () => { if (impact) Impact(mode.KitSpellId,point,normal,scale:mode.VisualScale,seconds:mode.VisualSeconds); },mode.VisualScale);
        }
        return true;
    }

    private void Hitscan(Vector3 eye, Vector3 dir, Vector3 muzzle, FireMode mode, float damage, bool present = true)
    {
        var space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(eye, eye + dir * HitscanRange, HitMask);
        query.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
        query.CollideWithAreas=mode.Physical;
        if(query.CollideWithAreas)query.CollisionMask|=EnemyHeadArea.HeadLayer;
        query.HitFromInside = true; // an enemy pressed against the body is still hit
        var hit = space.IntersectRay(query);
        Vector3 end = hit.Count > 0 ? (Vector3)hit["position"] : eye + dir * HitscanRange;
        Vector3 normal = hit.Count > 0 ? (Vector3)hit["normal"] : -dir;
        if (hit.Count > 0 && hit["collider"].As<GodotObject>() is IHittable target)
        {
            ApplyHit(target, new HitInfo(damage, end, normal, dir, ShotArchetype.Hitscan, mode));
        }
        if (!present) return;
        bool didHit = hit.Count > 0;
        bool impactSound = !_impactSoundPlayed;
        if (didHit) _impactSoundPlayed = true;
        if (Bullet(mode))
        {
            // DEC-101. Every pellet is a small burning round of its own.
            MagicBullet.Dart(_fxRoot, mode.Look, Tone(mode), muzzle, end, RoundSpeed, 0, () => { if (didHit) Land(mode, end, normal, .6f, impactSound); });
            return;
        }
        // Damage is instant; the kit's travel model streaks to the point and the impact plays there.
        Travel(mode.KitSpellId, muzzle, end, TravelVisualSpeed,
            () => { if (didHit) Impact(mode.KitSpellId, end, normal, scale: mode.VisualScale, seconds: mode.VisualSeconds, sound: impactSound); }, mode.VisualScale);
    }

    // DEC-082: use the crosshair ray for gameplay; the offset muzzle only draws the tracer.
    private void InstantPierce(Vector3 eye, Vector3 dir, Vector3 muzzle, FireMode mode)
    {
        var query = PhysicsRayQueryParameters3D.Create(eye, eye + dir * HitscanRange, HitMask);
        var excluded = new Godot.Collections.Array<Rid> { _body.GetRid() };
        query.CollideWithAreas = mode.Physical;
        if (query.CollideWithAreas) query.CollisionMask |= EnemyHeadArea.HeadLayer;
        query.HitFromInside = true;
        var space = GetWorld3D().DirectSpaceState;
        Vector3 end = query.To;
        for (int i = 0; i < Math.Max(1, mode.PierceCount); i++)
        {
            query.Exclude = excluded;
            var hit = space.IntersectRay(query);
            if (hit.Count == 0) { end = query.To; break; }
            end = (Vector3)hit["position"];
            Vector3 normal = (Vector3)hit["normal"];
            var collider = hit["collider"].As<GodotObject>();
            bool canPierce = collider is IHittable && collider is CollisionObject3D;
            if (collider is IHittable target)
            {
                // Capture both RIDs before damage can disable the dead enemy's head shape.
                Enemy? owner = collider as Enemy ?? (collider as EnemyHeadArea)?.Target;
                if (collider is CollisionObject3D body) excluded.Add(owner?.GetRid() ?? body.GetRid());
                if (owner?.HeadRid is {} head) excluded.Add(head);
                ApplyHit(target, new HitInfo(mode.Damage, end, normal, dir, ShotArchetype.Pierce, mode));
                if (Bullet(mode)) MagicBullet.Punch(_fxRoot, mode.Look, Tone(mode), end, dir, muzzle.DistanceTo(end) / RoundSpeed);
            }
            if (mode.Physical && !mode.Gun)
                SpellMotion.Impact(_fxRoot,end,Tone(mode),.73f);
            Impact(mode.KitSpellId, end, normal, scale: mode.VisualScale, seconds: mode.VisualSeconds, sound: i == 0);
            if (i == 0 && mode.ImpactSoundKitId > 0) ImpactSound?.Invoke(mode.ImpactSoundKitId, end);
            if (!canPierce) { if (Bullet(mode)) MagicBullet.Burst(_fxRoot, mode.Look, Tone(mode), end, normal, 1); break; } // World geometry always stops the shot.
        }
        if (Bullet(mode)) { MagicBullet.Dart(_fxRoot, mode.Look, Tone(mode), muzzle, end, RoundSpeed); return; }
        Travel(mode.KitSpellId, muzzle, end, TravelVisualSpeed, () => { }, mode.VisualScale);
    }

    /// <summary>DEC-101. The calibrated round: it strikes what the crosshair is on, then bends to the nearest enemy it can see
    /// from there, and on, never to the same one twice.</summary>
    private void Seek(Vector3 eye, Vector3 dir, Vector3 muzzle, FireMode mode)
    {
        var space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(eye, eye + dir * HitscanRange, HitMask | EnemyHeadArea.HeadLayer);
        query.Exclude = new Godot.Collections.Array<Rid> { _body.GetRid() };
        query.CollideWithAreas = query.HitFromInside = true;
        var hit = space.IntersectRay(query);
        Vector3 from = muzzle, at = hit.Count > 0 ? (Vector3)hit["position"] : query.To, normal = hit.Count > 0 ? (Vector3)hit["normal"] : -dir;
        GodotObject? collider = hit.Count > 0 ? hit["collider"].As<GodotObject>() : null;
        Enemy? struck = collider as Enemy ?? (collider as EnemyHeadArea)?.Target;
        var done = new HashSet<Enemy>();
        float delay = 0;
        for (int i = 0; i < Math.Max(1, mode.PierceCount); i++)
        {
            Vector3 line = (at - from).Normalized();
            float leg = from.DistanceTo(at) / RoundSpeed;
            Vector3 landing = at, face = normal;
            bool first = i == 0, met = hit.Count > 0;
            MagicBullet.Dart(_fxRoot, mode.Look, Tone(mode), from, at, RoundSpeed, delay, () => { if (met) Land(mode, landing, face, 1.1f, first); });
            delay += leg + .035f;
            if (struck is null)
            {
                if (collider is IHittable other) ApplyHit(other, new HitInfo(mode.Damage, at, normal, line, ShotArchetype.Pierce, mode));
                return;
            }
            done.Add(struck);
            // Only the aimed hit can find a head. The bends go for the body.
            if (first) ApplyHit((IHittable)collider!, new HitInfo(mode.Damage, at, normal, line, ShotArchetype.Pierce, mode));
            else ApplyHit(struck, new HitInfo(mode.Damage, at, normal, line, ShotArchetype.Burst, mode));
            from = struck.GlobalPosition + Vector3.Up * struck.Row.EyeHeight * .7f;
            Enemy? next = null;
            float nearest = mode.ChainYards;
            var near = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = mode.ChainYards }, Transform = new Transform3D(Basis.Identity, from), CollisionMask = Enemy.EnemyLayer };
            foreach (var other in space.IntersectShape(near, 48).Select(r => r["collider"].As<GodotObject>()).OfType<Enemy>())
            {
                if (other.Dead || other.ActivationHeld || done.Contains(other)) continue;
                Vector3 body = other.GlobalPosition + Vector3.Up * other.Row.EyeHeight * .7f;
                float distance = body.DistanceTo(from);
                if (distance >= nearest) continue;
                using var sight = PhysicsRayQueryParameters3D.Create(from, body, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                if (space.IntersectRay(sight).Count > 0) continue;
                nearest = distance; next = other;
            }
            if (next is null) return;
            struck = next;
            at = next.GlobalPosition + Vector3.Up * next.Row.EyeHeight * .7f;
            normal = (from - at).Normalized();
        }
    }

    private void Land(FireMode mode, Vector3 point, Vector3 normal, float radius, bool sound)
    {
        MagicBullet.Burst(_fxRoot, mode.Look, Tone(mode), point, normal, radius);
        if (sound && mode.ImpactSoundKitId > 0) ImpactSound?.Invoke(mode.ImpactSoundKitId, point);
    }

    private void ResolveBeam(in ShotEvent e, Vector3 eye, Vector3 dir, Vector3 muzzle)
    {
        var mode=e.Definition;
        ChannelSound?.Invoke(mode.FireSoundKitId);
        var query=PhysicsRayQueryParameters3D.Create(eye,eye+dir*28f,HitMask);
        query.Exclude=new Godot.Collections.Array<Rid>{_body.GetRid()};query.HitFromInside=true;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
        Vector3 end=hit.Count>0?(Vector3)hit["position"]:eye+dir*28f;
        Vector3 normal=hit.Count>0?(Vector3)hit["normal"]:-dir;
        if(hit.Count>0 && hit["collider"].As<GodotObject>() is IHittable target)
        {
            float damage=mode.Damage*e.DurationSeconds;
            ApplyHit(target, new HitInfo(damage,end,normal,dir,ShotArchetype.Beam,mode));
        }
        double now=Time.GetTicksMsec()/1000.0;
        _muzzleEnergy=6f;
        _muzzleLightUntil=now+.06;
        if(now>=_beamVisualAt)
        {
            _beamVisualAt=now+.1;
            var beam=new FpsSpellAccent();_fxRoot.AddChild(beam);beam.Lightning(muzzle,end,mode.Tint is null ? new Color(.55f,.75f,1f) : Tone(mode),3);
        }
        if(now>=_beamCastAt)
        {
            _beamCastAt=now+.3;ShotsFired++;Fired?.Invoke(e);PresentCast(mode,muzzle);
            if(hit.Count>0) Conjuration.Hit(_fxRoot,SpellForm.Storm,mode.Tint is null ? SpellMotion.Element(403) : Tone(mode),end,normal,.51f);
            Impact(mode.KitSpellId,end,normal);
        }
    }

    private void Burst(Vector3 center, FireMode mode)
    {
        var space = GetWorld3D().DirectSpaceState;
        var shape = new SphereShape3D { Radius = mode.SplashRadius > 0f ? mode.SplashRadius : 6f };
        var query = new PhysicsShapeQueryParameters3D { Shape = shape, Transform = new Transform3D(Basis.Identity, center), CollisionMask = Enemy.EnemyLayer };
        // WEAP-06. A sweep can touch multiple bodies but never both the head and torso.
        bool melee = mode.SpreadDegrees > 0;
        int remaining = melee ? mode.PierceCount : int.MaxValue;
        var forward = -_body.Camera.GlobalBasis.Z;
        // DEC-101. The cut itself is seen, hit or miss, in the blade's own colour and as wide as it reaches.
        if (melee) MagicBullet.Cut(_body.Camera, Tone(mode), mode.SpreadDegrees, mode.SplashRadius, mode.SpreadDegrees >= 300 ? .46f : .3f, mode.Slot == ModeSlot.Secondary);
        bool landed = false;
        foreach (var enemy in space.IntersectShape(query, 64)
                     .Select(result => result["collider"].As<GodotObject>()).OfType<Enemy>()
                     .Where(e => !e.Dead && !e.ActivationHeld).Distinct()
                     .OrderBy(e => e.GlobalPosition.DistanceSquaredTo(center)))
        {
            Vector3 point = enemy.GlobalPosition + Vector3.Up * enemy.Row.EyeHeight * .8f;
            Vector3 direction = (point - center).Normalized();
            var flat = (direction with { Y = 0 }).Normalized();
            if (melee && (forward with { Y = 0 }).Normalized().Dot(flat) < Mathf.Cos(Mathf.DegToRad(mode.SpreadDegrees * .5f))) continue;
            var ray = PhysicsRayQueryParameters3D.Create(center, point, RegionScene.WorldLayer | RegionScene.TerrainLayer);
            if (space.IntersectRay(ray).Count > 0) continue;
            ApplyHit(enemy, new HitInfo(mode.Damage, point, -direction, direction, ShotArchetype.Burst, mode));
            if (melee)
            {
                Conjuration.Hit(_fxRoot,SpellForm.Knives,Tone(mode),point,-direction,.54f);
                SpellMotion.Impact(_fxRoot,point,Tone(mode),.54f);
                Impact(mode.KitSpellId, point, -direction, scale: .68f, seconds: .45f);
                if (!landed && mode.ImpactSoundKitId > 0) ImpactSound?.Invoke(mode.ImpactSoundKitId, point);
                landed = true;
            }
            if (--remaining == 0) break;
        }
        if (melee) return;
        if(mode.KitSpellId==122)
            Conjuration.Hit(_fxRoot,SpellForm.Glacier,Tone(mode),_body.GlobalPosition,Vector3.Up,mode.SplashRadius*.47f,fromFeet:true);
        // Frost Nova's source area is authored in the cast phase; it belongs at the feet.
        Node3D? burst = !mode.ShowCastVisual ? Instantiate(mode.KitSpellId,"cast",sound:false) : null;
        if (burst is not null)
        {
            _fxRoot.AddChild(burst);burst.GlobalPosition=_body.GlobalPosition+Vector3.Up*.12f;
            Impacts++;Expire(burst,mode.VisualSeconds);
        }
        else Impact(mode.KitSpellId, _body.GlobalPosition, Vector3.Up, preferArea: true);
        if (mode.ImpactSoundKitId > 0) ImpactSound?.Invoke(mode.ImpactSoundKitId, _body.GlobalPosition);
    }

    /// <summary>MSUIClient SpellMissileLaw (PRES-05): a missile model's authored +X points down the flight path. Our projectiles
    /// and tracers look down −Z, so the travel visual turns a quarter about up; without it the Arcane Missile's streak card lay
    /// sideways as a yard-wide sheet across the path (the other "half clipping" of 2026-09-08, DEC-044).</summary>
    public static void OrientMissile(Node3D travel) => travel.Basis = new Basis(Vector3.Up, Mathf.Pi / 2f);

    private const float RoundSpeed = 190f;
    /// <summary>The colour of everything drawn over the kit (DEC-101).</summary>
    private static Color Tone(FireMode mode) => mode.Tint is { } own ? new Color(own) : SpellMotion.Element(mode.KitSpellId);
    private static bool Bullet(FireMode mode) => mode.Look is not (ShotLook.None or ShotLook.Gale);

    private static SpellForm WeaponForm(int kit) => kit switch
    {
        116 or 122 => SpellForm.Glacier,
        13748 => SpellForm.Orrery,
        133 or 11366 => SpellForm.Kiln,
        2948 => SpellForm.Pinion,
        _ => SpellForm.None
    };

    private void LaunchProjectile(Vector3 start, Vector3 dir, FireMode mode, ShotArchetype archetype)
    {
        ProjectilesLaunched++;
        var projectile = new Projectile(this, mode, archetype, start, dir);
        _fxRoot.AddChild(projectile);
        MagicBullet.Ride(projectile, mode.Look, Tone(mode));
        if (Bullet(mode)) return; // the round is its own trail and body
        Conjuration.Fly(projectile,WeaponForm(mode.KitSpellId),Tone(mode),
            mode.ReleaseCount>1&&!mode.Physical?.5f:mode.SplashRadius>2?.62f:.41f,mode.SplashRadius<=2||mode.ReleaseCount>1,own:true);
        SpellMotion.Wake(projectile, Tone(mode),
            mode.ReleaseCount > 1 && !mode.Physical ? .5f : archetype == ShotArchetype.Rocket ? 1.05f : mode.Physical ? .35f : .68f);
        Node3D? travel = Instantiate(mode.KitSpellId, "travel");
        if (travel is not null)
        {
            // DEC-084: remove the authored snowflake card layer, keep frost/energy trails small.
            foreach(var particles in PackGltf.FindNodes<CpuParticles3D>(travel).ToArray())
            {
                if(mode.HiddenTravelEmitter is {} hidden && particles.Name=="Emitter_"+hidden)
                {particles.Visible=false;particles.ProcessMode=ProcessModeEnum.Disabled;continue;} // Source motion still owns its bindings.
                if(particles.Mesh is QuadMesh quad && mode.TravelParticleScale!=1)
                {var copy=(QuadMesh)quad.Duplicate();copy.Size*=mode.TravelParticleScale;particles.Mesh=copy;}
            }
            OrientMissile(travel); projectile.AddChild(travel);
            projectile.HoldTrail(travel);
        }
        if (mode.Accent == "arcane-orb")
        {
            // DEC-088. A player launch starts much closer than a hostile orb.
            // Leave room for the source stars and the gold orbit around the core.
            var accent=new FpsSpellAccent { Scale=Vector3.One*.53f, Energy=.64f };
            projectile.AddChild(accent);
            accent.Orb(Vector3.Zero,Vector3.Zero,mode.Tint is null ? new Color("5d43cf") : Tone(mode),2);
        }
    }

    /// <summary>Called by projectiles when they land. Splash is a sphere query with line of sight and
    /// linear falloff; the player takes the self-damage fraction (WEAP-07).</summary>
    public void ProjectileHit(Projectile projectile, Vector3 point, Vector3 normal, GodotObject? collider)
    {
        FireMode mode = projectile.Mode;
        if (Bullet(mode)) MagicBullet.Burst(_fxRoot, mode.Look, Tone(mode), point, normal, Math.Max(1.2f, mode.SplashRadius));
        if (mode.ImpactSoundKitId > 0) ImpactSound?.Invoke(mode.ImpactSoundKitId, point);
        if (!Bullet(mode))
        {
        Conjuration.Hit(_fxRoot,WeaponForm(mode.KitSpellId),Tone(mode),
            point,normal,mode.SplashRadius>2?1.12f:.39f);
        SpellMotion.Impact(_fxRoot, point + normal * .08f, Tone(mode),
            mode.SplashRadius > 2 ? 1.45f : mode.Physical ? .39f : .8f);
        }
        if(mode.Accent == "arcane-orb")
        {
            var accent=new FpsSpellAccent();_fxRoot.AddChild(accent);accent.GlobalPosition=point;accent.OrbImpact(mode.SplashRadius,mode.Tint is null ? new Color("6050dd") : Tone(mode));
        }
        if (collider is IHittable direct)
        {
            ApplyHit(direct, new HitInfo(mode.Damage, point, normal, projectile.Direction, projectile.Archetype, mode));
        }
        if (mode.SplashRadius > 0f && mode.SplashDamage > 0f)
        {
            var space = GetWorld3D().DirectSpaceState;
            var shape = new SphereShape3D { Radius = mode.SplashRadius };
            var query = new PhysicsShapeQueryParameters3D { Shape = shape, Transform = new Transform3D(Basis.Identity, point), CollisionMask = Enemy.EnemyLayer | PlayerBody.PlayerLayer };
            foreach (var result in space.IntersectShape(query, 32))
            {
                var obj = result["collider"].As<GodotObject>();
                if (obj is not Node3D node || ReferenceEquals(obj, collider) || ReferenceEquals(obj, (collider as EnemyHeadArea)?.Target)) continue;
                Vector3 to = node.GlobalPosition + Vector3.Up * 0.5f - point;
                float distance = to.Length();
                float falloff = Mathf.Clamp(1f - distance / mode.SplashRadius, 0f, 1f);
                if (falloff <= 0f) continue;
                var los = PhysicsRayQueryParameters3D.Create(point + normal * 0.1f, node.GlobalPosition + Vector3.Up * 0.5f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                if (space.IntersectRay(los).Count > 0) continue;
                float amount = mode.SplashDamage * falloff;
                if (obj is IHittable splashed) { ApplyHit(splashed, new HitInfo(amount, node.GlobalPosition, -to.Normalized(), to.Normalized(), projectile.Archetype, mode, Splash: true)); }
                else if (obj is PlayerBody && mode.SelfDamageFraction > 0f) DamagePlayer?.Invoke(amount * mode.SelfDamageFraction, to.Normalized());
            }
        }
        Impact(mode.KitSpellId, point, normal, preferArea: mode.Archetype == ShotArchetype.Lob);
        if (mode.Archetype is ShotArchetype.Lob or ShotArchetype.Rocket && mode.FieldSeconds > 0f && mode.FieldRadius > 0f)
        {
            if (mode.Archetype == ShotArchetype.Rocket)
            {
                // A fireball bursts on a chest or a wall; its fire belongs on the floor below.
                using var down = PhysicsRayQueryParameters3D.Create(point + normal * .3f, point + normal * .3f + Vector3.Down * 5f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                var floor = GetWorld3D().DirectSpaceState.IntersectRay(down);
                if (floor.Count == 0) return;
                point = (Vector3)floor["position"] + Vector3.Up * .05f;
            }
            var field = new DamageField(mode, DamagePlayer, Landed) { Name = "Field" };
            _fxRoot.AddChild(field);
            field.GlobalPosition = point;
            SpellMotion.Ground(field, Tone(mode),mode.FieldRadius,mode.FieldSeconds,false);
            Node3D? area = Instantiate(mode.KitSpellId, "area", sound: false);
            if (area is not null) { field.AddChild(area); }
        }
    }

    // ── presentation through the kit ─────────────────────────────────────────

    private SpellPresentationVariant Variant(int kit)
    {
        if (!_variants.TryGetValue(kit, out var v)) _variants[kit] = v = new SpellPresentationVariant { SourceSpellId = kit };
        return v;
    }

    /// <summary>DEC-107: one of everything these shots can show, silent, for the loading screen to put out of sight. The first
    /// shot of a weapon then has nothing left to compile.</summary>
    public IEnumerable<Node3D> Samples(IEnumerable<FireMode> modes)
    {
        foreach (int kit in modes.Select(m => m.KitSpellId).Distinct())
            foreach (string phase in new[] { "cast", "travel", "impact", "area" })
                if (_visuals?.HasVisual(Variant(kit), phase) == true && _visuals.Instantiate(Variant(kit), phase, playSound: false) is { } fx) yield return fx;
    }

    private Node3D? Instantiate(int kit, string phase, bool sound = true)
    {
        if (_visuals is null) return null;
        var variant = Variant(kit);
        if (!_visuals.HasVisual(variant, phase) && phase != "impact") return null;
        return _visuals.Instantiate(variant, phase, playSound: sound);
    }

    private void PresentCast(FireMode mode, Vector3 muzzle)
    {
        // Sound-only casts are valid. Play the trigger cue before looking for a mesh.
        if (mode.Archetype != ShotArchetype.Beam) FireSound?.Invoke(mode.FireSoundKitId);
        if (!mode.ShowCastVisual) return;
        Node3D? cast = Instantiate(mode.KitSpellId, "cast", sound: false);
        if (cast is null) return;
        if (mode.VisualScale != 1f)
        {
            var wrapper = new Node3D();
            wrapper.AddChild(cast);
            cast.Scale *= mode.VisualScale;
            cast = wrapper;
        }
        if (CastPresenter is not null && CastPresenter(cast))
        {
            ViewmodelCasts++;
            return;
        }
        cast.Scale = Vector3.One * 0.35f;
        _body.Camera.AddChild(cast);
        cast.Position = new Vector3(0.3f, -0.2f, -0.8f);
        Expire(cast, 0.35);
    }

    private void Impact(int kit, Vector3 point, Vector3 normal, bool preferArea = false, float scale = 1f, float seconds = 1.2f, bool sound = true)
    {
        Node3D? fx = preferArea ? Instantiate(kit, "area", sound) ?? Instantiate(kit, "impact", sound) : Instantiate(kit, "impact", sound);
        if (fx is null) return;
        fx.Scale *= scale;
        _fxRoot.AddChild(fx);
        fx.GlobalPosition = point + normal * 0.05f;
        Impacts++;
        Expire(fx, seconds);
    }

    /// <summary>The hitscan tracer: the kit's missile model streaks from the muzzle to the hit point. The missile's flight
    /// ribbon is dropped here (DEC-044): at tracer speed it spanned the whole path as a yard-wide sheet that cut into the floor
    /// ("the spells are half clipping when we shoot"); a real projectile (Bolt/Rocket/Lob) keeps its ribbon at its own speed.</summary>
    private void Travel(int kit, Vector3 from, Vector3 to, float speed, Action onArrive, float scale = 1f)
    {
        Node3D? fx = Instantiate(kit, "travel", sound: false);
        if (fx is null) { onArrive(); return; } // Physical hitscan has no flying visual or arrival delay.
        var mover = new TravelMover(from, to, speed, onArrive);
        _fxRoot.AddChild(mover);
        foreach (SpellRibbon ribbon in PackGltf.FindNodes<SpellRibbon>(fx).ToList()) ribbon.QueueFree();
        OrientMissile(fx);
        fx.Scale *= scale;
        mover.AddChild(fx);
    }

    private void Expire(Node node, double seconds)
    {
        var timer = GetTree().CreateTimer(seconds);
        timer.Timeout += () => { if (GodotObject.IsInstanceValid(node)) node.QueueFree(); };
    }

    private Vector3 Cone(Vector3 dir, float degrees)
    {
        float half = Mathf.DegToRad(degrees) * 0.5f;
        var basis = Basis.LookingAt(dir, Mathf.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up);
        float a = (float)(_spread.NextDouble() * Math.PI * 2);
        float r = (float)Math.Sqrt(_spread.NextDouble()) * half;
        Vector3 local = new Vector3(Mathf.Sin(r) * Mathf.Cos(a), Mathf.Sin(r) * Mathf.Sin(a), -Mathf.Cos(r));
        return (basis * local).Normalized();
    }

}

/// <summary>Moves a travel effect from A to B at a fixed speed, then fires the callback and frees.</summary>
public partial class TravelMover : Node3D
{
    private readonly Vector3 _to;
    private readonly float _speed;
    private readonly Action _onArrive;

    public TravelMover(Vector3 from, Vector3 to, float speed, Action onArrive)
    {
        Position = from;
        _to = to;
        _speed = speed;
        _onArrive = onArrive;
        if (to != from) LookAtFromPosition(from, to, Vector3.Up);
    }

    public override void _Process(double delta)
    {
        Vector3 step = _to - Position;
        float maxStep = _speed * (float)delta;
        if (step.Length() <= maxStep)
        {
            Position = _to;
            _onArrive();
            QueueFree();
            return;
        }
        Position += step.Normalized() * maxStep;
    }
}
