using Arpg.Client.World;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Enemies;

/// <summary>
/// An enemy's simulated projectile (FPS-LAW ENEMY-03, WEAP-06, ENEMY-07): Bolt and Rocket fly straight,
/// Lob falls under the player's gravity; every tick the segment to the next position is raycast so it
/// cannot tunnel. DEC-074: it passes allied enemies and hits only the player or world,
/// applies player-only splash with line of sight and linear falloff, and may leave a field. The kit's
/// travel model rides as a child; impact and area phases play where it lands.
/// </summary>
public partial class EnemyProjectile : Node3D
{
    public const float LobGravity = 22f;
    public const float MaxLifeSeconds = 8f;

    private readonly Enemy _owner;
    private readonly EnemyAttack _attack;
    private Vector3 _velocity;
    private double _life;
    private readonly PhysicsRayQueryParameters3D _query;

    public EnemyAttack Attack => _attack;
    public Vector3 FlightVelocity => _velocity;
    private SpectralHound? _hound;
    private float _travelled;
    private bool _touched, _cleared;
    public void Carry(SpectralHound hound) { _hound = hound; AddChild(hound); }

    public EnemyProjectile(Enemy owner, EnemyAttack attack, Vector3 start, Vector3 velocity)
    {
        _owner = owner;
        _attack = attack;
        _velocity = velocity;
        Position = start;
        _query=PhysicsRayQueryParameters3D.Create(start,start,RegionScene.WorldLayer|RegionScene.TerrainLayer|PlayerBody.PlayerLayer);
        _query.Exclude=new Godot.Collections.Array<Rid>{owner.GetRid()};
        if (velocity.LengthSquared() > 1e-4f) LookAtFromPosition(start, start + velocity, Vector3.Up);
    }

    public override void _PhysicsProcess(double delta)
    {
        _life += delta;
        // A corpse still owns its shots. A caster taken away by a reset does not (DEC-093: the Ring can reset mid-flight).
        if (_life > MaxLifeSeconds || !GodotObject.IsInstanceValid(_owner)) { QueueFree(); return; }
        float dt = (float)delta;
        if (_attack.Shot == ShotArchetype.Lob) _velocity.Y -= LobGravity * dt;
        Vector3 from = GlobalPosition;
        Vector3 to = from + _velocity * dt;
        if (_attack.ProjectileRadius > 0f) { Run(from, to); return; }
        var space = GetWorld3D().DirectSpaceState;
        _query.From=from;_query.To=to;
        using var hit = space.IntersectRay(_query);
        if (hit.Count > 0)
        {
            Land((Vector3)hit["position"], (Vector3)hit["normal"], hit["collider"].As<GodotObject>());
            QueueFree();
            return;
        }
        GlobalPosition = to;
        if (_attack.Shot==ShotArchetype.Lob && _velocity.LengthSquared() > 1e-4f) LookAt(to + _velocity, Vector3.Up);
    }

    public override void _ExitTree()=>_query.Dispose();

    /// <summary>DEC-095. A runner is a body: it follows the floor, passes through the player once, ends at a wall, a drop or
    /// its range. A jump clears a GroundOnly runner (ENEMY-03).</summary>
    private void Run(Vector3 from, Vector3 to)
    {
        var space = GetWorld3D().DirectSpaceState;
        const uint solid = RegionScene.WorldLayer | RegionScene.TerrainLayer;
        Vector3 shoulder = Vector3.Up * (_attack.GroundHugging ? .8f : 0f);
        using var ahead = PhysicsRayQueryParameters3D.Create(from + shoulder, to + shoulder + _velocity.Normalized() * .45f, solid);
        bool stopped = space.IntersectRay(ahead).Count > 0;
        if (!stopped && _attack.GroundHugging)
        {
            using var down = PhysicsRayQueryParameters3D.Create(to + Vector3.Up * .8f, to + Vector3.Down * 1.6f, solid);
            var floor = space.IntersectRay(down);
            if (floor.Count == 0) stopped = true; else to.Y = ((Vector3)floor["position"]).Y;
        }
        _travelled += from.DistanceTo(to);
        if (stopped || _travelled > _attack.Range)
        {
            if (_hound is not null) _hound.Dissolve(GetParent<Node3D>(), .35f);
            SpellMotion.Impact(GetParent<Node3D>(), from + Vector3.Up * .5f, new Color(_attack.AccentColor), .55f);
            QueueFree();
            return;
        }
        if (!_touched && GodotObject.IsInstanceValid(_owner) && _owner.Target is { } player)
        {
            Vector3 feet = player.GlobalPosition;
            Vector2 a = new(from.X, from.Z), b = new(to.X, to.Z), p = new(feet.X, feet.Z);
            float along = Mathf.Clamp((p - a).Dot(b - a) / Math.Max(1e-5f, (b - a).LengthSquared()), 0f, 1f);
            bool over = a.Lerp(b, along).DistanceTo(p) <= _attack.ProjectileRadius + .4f && feet.Y - to.Y is > -1.4f and < 2f;
            if (over && _attack.AffectsGroundState(player.IsOnFloor()))
            {
                _touched = true;
                if (_attack.GroundOnly) _owner.RecordGroundWave(true);
                _owner.Deliver(_attack, player, (_velocity with { Y = 0 }).Normalized(), feet + Vector3.Up * .6f);
                _owner.PresentImpact(_attack.SpellId, feet + Vector3.Up * .8f, -_velocity.Normalized(), directPlayer: true);
            }
            else if (over) _cleared = true;
            else if (_cleared) { _touched = true; _owner.RecordGroundWave(false); }
        }
        GlobalPosition = to;
    }

    private void Land(Vector3 point, Vector3 normal, GodotObject? collider)
    {
        if(collider is not PlayerBody && _attack.Accent=="orb" && _attack.SplashRadius>0)
        {var accent=new FpsSpellAccent{Energy=3};GetParent().AddChild(accent);accent.GlobalPosition=point;accent.OrbImpact(_attack.SplashRadius,new Color(_attack.AccentColor));}
        Vector3 dir = _velocity.LengthSquared() > 1e-4f ? _velocity.Normalized() : -GlobalBasis.Z;
        if (collider is PlayerBody direct) _owner.Deliver(_attack, direct, dir, point);
        if (_attack.SplashRadius > 0f && _attack.SplashDamage > 0f)
        {
            var space = GetWorld3D().DirectSpaceState;
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = new SphereShape3D { Radius = _attack.SplashRadius }, Transform = new Transform3D(Basis.Identity, point),
                CollisionMask = PlayerBody.PlayerLayer, Exclude = new Godot.Collections.Array<Rid> { _owner.GetRid() },
            };
            foreach (var result in space.IntersectShape(query, 32))
            {
                if (result["collider"].As<GodotObject>() is not Node3D node || ReferenceEquals(node, collider)) continue;
                Vector3 to = node.GlobalPosition + Vector3.Up * 0.5f - point;
                float falloff = Mathf.Clamp(1f - to.Length() / _attack.SplashRadius, 0f, 1f);
                if (falloff <= 0f) continue;
                var los = PhysicsRayQueryParameters3D.Create(point + normal * 0.1f, node.GlobalPosition + Vector3.Up * 0.5f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                if (space.IntersectRay(los).Count > 0) continue;
                _owner.Deliver(_attack, node, to.Normalized(), node.GlobalPosition, _attack.SplashDamage * falloff);
            }
        }
        if (collider is not PlayerBody && _attack.SpellId > 0)
            SpellMotion.Impact(GetParent<Node3D>(),point + normal*.08f,new Color(_attack.AccentColor),
                _attack.SplashRadius > 2 ? 1.1f : .46f);
        if (collider is not PlayerBody && _attack.SplashRadius > 0)
            Conjuration.Hit(GetParent<Node3D>(),_attack.Signature,new Color(_attack.AccentColor),point,normal,
                Math.Clamp(_attack.SplashRadius*.38f,.48f,1.45f));
        _owner.PresentImpact(_attack.SpellId, point, normal, preferArea: _attack.Shot == ShotArchetype.Lob, directPlayer: collider is PlayerBody);
        if (_attack.FieldSeconds > 0f && _attack.FieldRadius > 0f && _attack.FieldDamagePerSecond > 0f)
        {
            var field = new DamageField(_attack.FieldRadius, _attack.FieldSeconds, _attack.FieldDamagePerSecond, hit => _owner.Deliver(_attack, hit.node, hit.direction, hit.node.GlobalPosition, hit.amount)) { Name = "EnemyField", TargetMask=PlayerBody.PlayerLayer };
            GetParent().AddChild(field);
            field.GlobalPosition = point;
            Node3D? area = _owner.InstantiateArea(_attack.SpellId);
            if (area is not null) field.AddChild(area);
            SpellMotion.Ground(field,new Color(_attack.AccentColor),_attack.FieldRadius,_attack.FieldSeconds,false);
            var rim = new FpsSpellAccent { Energy = 2 };
            field.AddChild(rim);
            rim.Position = Vector3.Up * .12f;
            rim.GroundFront(360, new Color(_attack.AccentColor), true);
            rim.Scale = new Vector3(_attack.FieldRadius, 1, _attack.FieldRadius);
        }
    }
}
