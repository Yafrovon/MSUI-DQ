using Arpg.Client.World;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Godot;

namespace Fps.Client.Enemies;

/// <summary>DEC-094 / ENEMY-03. A strike that marks the floor first. The ring is the hit radius and the strike lands when
/// the ring has closed: leave it, or put a wall between. A dead caster's marks go out.</summary>
public partial class EnemyMark : Node3D
{
    private const float AfterSeconds = .5f;
    private readonly Enemy _owner;
    private readonly EnemyAttack _attack;
    private readonly PlayerBody _player;
    private float _age;
    private bool _struck;
    public EnemyAttack Attack => _attack;
    public bool Struck => _struck;

    public EnemyMark(Enemy owner, EnemyAttack attack, PlayerBody player) { _owner = owner; _attack = attack; _player = player; Name = "EnemyMark"; }

    public override void _Ready()
    {
        var tint = new Color(_attack.AccentColor);
        SpellMotion.Ground(this, tint, _attack.MarkRadius, _attack.MarkSeconds, true);
        Conjuration.Mark(this, _attack.Signature, tint, _attack.MarkRadius, _attack.MarkSeconds, AfterSeconds);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_struck && (!GodotObject.IsInstanceValid(_owner) || _owner.Dead)) { QueueFree(); return; }
        _age += (float)delta;
        if (_struck) { if (_age >= _attack.MarkSeconds + AfterSeconds) QueueFree(); return; }
        if (_age < _attack.MarkSeconds) return;
        _struck = true;
        SpellMotion.Impact(GetParent<Node3D>(), GlobalPosition + Vector3.Up * .1f, new Color(_attack.AccentColor), Math.Min(1.5f, _attack.MarkRadius * .5f));
        _owner.PresentImpact(_attack.SpellId, GlobalPosition, Vector3.Up, preferArea: true);
        Vector3 to = _player.GlobalPosition - GlobalPosition;
        Vector3 flat = to with { Y = 0 };
        if (flat.Length() > _attack.MarkRadius || Math.Abs(to.Y) > 2.4f) return;
        using var sight = PhysicsRayQueryParameters3D.Create(GlobalPosition + Vector3.Up * .6f, _player.GlobalPosition + Vector3.Up * .8f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
        if (GetWorld3D().DirectSpaceState.IntersectRay(sight).Count > 0) return;
        _owner.Deliver(_attack, _player, flat.LengthSquared() > .01f ? flat.Normalized() : Vector3.Back, _player.GlobalPosition);
    }
}
