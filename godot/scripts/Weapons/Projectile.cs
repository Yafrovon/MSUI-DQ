using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Weapons;

/// <summary>
/// A simulated projectile (FPS-LAW WEAP-06: continuous collision). Bolt/Rocket fly straight, Lob
/// falls under the player's gravity, Pierce passes through up to PierceCount hittables. Each physics
/// tick the segment from the last position to the next is raycast, so nothing tunnels through a thin
/// wall or a Bloodhound. The travel effect rides as a child; the rig resolves the hit.
/// </summary>
public partial class Projectile : Node3D
{
    public const float LobGravity = 22f;
    public const float MaxLifeSeconds = 6f;

    private readonly WeaponRig _rig;
    private readonly HashSet<ulong> _pierced = new();
    private Vector3 _velocity;
    private double _life;

    public FireMode Mode { get; }
    public ShotArchetype Archetype { get; }
    public Vector3 Direction => _velocity.LengthSquared() > 0f ? _velocity.Normalized() : -GlobalBasis.Z;

    public Projectile(WeaponRig rig, FireMode mode, ShotArchetype archetype, Vector3 start, Vector3 direction)
    {
        _rig = rig;
        Mode = mode;
        Archetype = archetype;
        float speed = mode.ProjectileSpeed > 0f ? mode.ProjectileSpeed : archetype switch { ShotArchetype.Rocket => 24f, ShotArchetype.Lob => 20f, ShotArchetype.Pierce => 90f, _ => 40f };
        _velocity = direction.Normalized() * speed;
        Position = start;
        LookAtFromPosition(start, start + direction, Vector3.Up);
    }

    // DEC-101. The source fire trail fills the eye while the missile is still at the barrel. It lights up three yards out.
    private Node3D? _trail;
    private Vector3 _left;
    public void HoldTrail(Node3D trail) { _trail = trail; _left = GlobalPosition; trail.Visible = false; trail.ProcessMode = ProcessModeEnum.Disabled; }

    public override void _PhysicsProcess(double delta)
    {
        if (_trail is not null && GlobalPosition.DistanceSquaredTo(_left) > 9f)
        {
            _trail.ProcessMode = ProcessModeEnum.Inherit;
            _trail.Visible = true;
            foreach (var smoke in Arpg.Client.World.PackGltf.FindNodes<CpuParticles3D>(_trail)) if (smoke.ProcessMode != ProcessModeEnum.Disabled) smoke.Restart();
            _trail.ResetPhysicsInterpolation();
            _trail = null;
        }
        _life += delta;
        if (_life > MaxLifeSeconds) { QueueFree(); return; }
        float dt = (float)delta;
        if (Archetype == ShotArchetype.Lob) _velocity.Y -= LobGravity * dt;

        Vector3 from = GlobalPosition;
        Vector3 to = from + _velocity * dt;
        var space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(from, to, WeaponRig.HitMask);
        query.CollideWithAreas=Mode.Physical && Archetype is ShotArchetype.Bolt or ShotArchetype.Pierce or ShotArchetype.Rocket; // DEC-101: a gun's shell finds a head too
        if(query.CollideWithAreas)query.CollisionMask|=EnemyHeadArea.HeadLayer;
        query.HitFromInside = _life <= 0.05; // a muzzle inside an enemy's capsule still hits it (WEAP-06)
        var exclude = new Godot.Collections.Array<Rid>();
        foreach (var rid in _piercedRids) exclude.Add(rid);
        query.Exclude = exclude;
        var hit = space.IntersectRay(query);
        if (hit.Count > 0)
        {
            Vector3 point = (Vector3)hit["position"];
            Vector3 normal = (Vector3)hit["normal"];
            var collider = hit["collider"].As<GodotObject>();
            _rig.ProjectileHit(this, point, normal, collider);
            if (Archetype == ShotArchetype.Pierce && collider is IHittable && collider is CollisionObject3D body)
            {
                Enemy? owner=collider as Enemy ?? (collider as EnemyHeadArea)?.Target;
                _pierced.Add(owner?.GetInstanceId()??body.GetInstanceId());
                _piercedRids.Add(owner?.GetRid()??body.GetRid());
                if(owner?.HeadRid is {} head)_piercedRids.Add(head);
                if(_pierced.Count>=Math.Max(1,Mode.PierceCount)){QueueFree();return;}
                GlobalPosition = point + Direction * 0.2f;
                return;
            }
            QueueFree();
            return;
        }
        GlobalPosition = to;
        if (_velocity.LengthSquared() > 1e-4f) LookAt(to + _velocity, Vector3.Up);
    }

    private readonly List<Rid> _piercedRids = new();
}
