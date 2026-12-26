using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Weapons;

/// <summary>
/// A persistent ground field (FPS-LAW §4 Lob: Volley, Flamestrike, the Heavy's lava): damage per second
/// to everything inside the radius for its duration, applied in quarter-second ticks through the one
/// damage funnel. The kit's area phase is the visual; this node is only the timer and the query. The
/// player's own fields hurt the player at the mode's self-damage fraction (WEAP-07); an enemy's field
/// hurts the player fully and other enemies too (infighting, ENEMY-07) — the owner decides via the
/// delivery callback.
/// </summary>
public partial class DamageField : Node3D
{
    public readonly record struct FieldHit(Node3D node, Vector3 direction, float amount);

    private readonly float _radius, _seconds, _dps;
    private readonly Action<FieldHit> _deliver;
    private double _life;
    private double _tick;
    public uint TargetMask {get;init;}=Enemy.EnemyLayer|PlayerBody.PlayerLayer;

    /// <summary>The player's field from a Lob fire mode.</summary>
    public DamageField(FireMode mode, Action<float, Vector3>? damagePlayer, Action<float>? landed)
        : this(mode.FieldRadius, mode.FieldSeconds, mode.FieldDamagePerSecond, hit =>
        {
            if (hit.node is IHittable target && hit.node is not Fps.Client.Enemies.Enemy { ActivationHeld:true }) { target.Hit(new HitInfo(hit.amount, hit.node.GlobalPosition, Vector3.Up, hit.direction, ShotArchetype.Lob, mode)); landed?.Invoke(hit.amount); }
            else if (hit.node is PlayerBody && mode.SelfDamageFraction > 0f) damagePlayer?.Invoke(hit.amount * mode.SelfDamageFraction, hit.direction);
        })
    {
    }

    /// <summary>Any field: the owner delivers each quarter-second hit.</summary>
    public DamageField(float radius, float seconds, float damagePerSecond, Action<FieldHit> deliver)
    {
        _radius = radius;
        _seconds = seconds;
        _dps = damagePerSecond;
        _deliver = deliver;
    }

    public override void _PhysicsProcess(double delta)
    {
        _life += delta;
        _tick += delta;
        if (_life >= _seconds) { QueueFree(); return; }
        if (_tick < 0.25) return;
        _tick -= 0.25;
        float amount = _dps * 0.25f;
        var space = GetWorld3D().DirectSpaceState;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = _radius },
            Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * 0.5f),
            CollisionMask = TargetMask,
        };
        foreach (var result in space.IntersectShape(query, 32))
        {
            if (result["collider"].As<GodotObject>() is not Node3D node) continue;
            Vector3 to = node.GlobalPosition - GlobalPosition;
            _deliver(new FieldHit(node, to.LengthSquared() > 1e-4f ? to.Normalized() : Vector3.Up, amount));
        }
    }
}
