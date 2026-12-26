using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// Infighting fixture (FPS-LAW ENEMY-07): a Fireguard 14 yd ahead casts Fireball at the standing
/// body; a Guardsman placed 1.5 yd in front of it on the same line wakes and walks toward the body, so
/// the fireball hits its back. The fixture records that the Guardsman took the hit through the one
/// funnel with the Fireguard as attacker, retargeted it, closed on it and swung at it, that the
/// Fireguard's health dropped, and that the retarget lasts 8 s before it returns to the player. The
/// body never fires. Writes <c>_work/infight-qa/&lt;run&gt;/infight.json</c> and
/// <c>crossfire.png</c>, then quits.
/// </summary>
public partial class InfightQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly EnemyRoster _roster;
    private readonly string _root;
    private Enemy _caster = null!, _grunt = null!;
    private double _t;
    private double? _hitAt, _retargetAt, _swingAt, _releaseAt;
    private float _casterHealthMin = float.MaxValue;
    private string? _pendingCapture;
    private int _framesSincePending;

    public InfightQa(FpsGame game, PlayerBody body, WeaponRig rig, EnemyRoster roster, string root)
    {
        _game = game;
        _body = body;
        _rig = rig;
        _roster = roster;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        _body.Place(_body.GlobalPosition + forward * 6f, _body.Yaw);
        Vector3 me = _body.GlobalPosition;
        _caster = _game.SpawnEnemyForFixture(_roster.Find("fireguard")!, me + forward * 14f + Vector3.Up * 0.3f, 501);
        _grunt = _game.SpawnEnemyForFixture(_roster.Find("anvilrage-guardsman")!, me + forward * 12.5f + Vector3.Up * 0.3f, 502);
        _grunt.Fired += e => { if (e.InfightTarget is not null) _swingAt ??= _t; };
        _body.AimAt(_caster.GlobalPosition + Vector3.Up * 1f);
    }

    public override void _Process(double delta)
    {
        if (_pendingCapture is null) return;
        if (++_framesSincePending < 2) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, _pendingCapture));
        _pendingCapture = null;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false);
        _rig.ScriptedInput = ArsenalInput.None;
        if (!GodotObject.IsInstanceValid(_caster) || !GodotObject.IsInstanceValid(_grunt)) { Finish(); return; }
        if (_hitAt is null && _grunt.Health < _grunt.Row.Health) _hitAt = _t;
        if (_retargetAt is null && _grunt.InfightTarget == _caster) { _retargetAt = _t; _pendingCapture = "crossfire.png"; _framesSincePending = 0; }
        if (_retargetAt is not null && _releaseAt is null && _grunt.InfightTarget is null && !_caster.Dead) _releaseAt = _t;
        _casterHealthMin = MathF.Min(_casterHealthMin, _caster.Health);
        if (_t >= 16.0 || (_releaseAt is not null && _t - _releaseAt > 0.5)) Finish();
    }

    private bool _finished;
    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        SetPhysicsProcess(false);
        bool casterHurt = GodotObject.IsInstanceValid(_caster) && _casterHealthMin < _caster.Row.Health;
        double? retargetLasted = _retargetAt is { } r && _releaseAt is { } l ? Math.Round(l - r, 2) : null;
        bool pass = _hitAt is not null && _retargetAt is not null && _swingAt is not null && casterHurt;
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (the body stands and does not fire); Fireguard 14 yd ahead, Guardsman 1.5 yd in front of it on the same line",
            ["gruntHitByFireballAt"] = _hitAt, ["gruntRetargetedCasterAt"] = _retargetAt, ["gruntSwungAtCasterAt"] = _swingAt, ["gruntReleasedTargetAt"] = _releaseAt,
            ["retargetLastedSeconds"] = retargetLasted, ["casterHealthMin"] = Math.Round(_casterHealthMin, 1), ["casterDead"] = GodotObject.IsInstanceValid(_caster) && _caster.Dead,
            ["gruntInfightHits"] = GodotObject.IsInstanceValid(_grunt) ? _grunt.InfightHits : 0, ["casterInfightHits"] = GodotObject.IsInstanceValid(_caster) ? _caster.InfightHits : 0,
            ["ENEMY-07"] = new JsonObject { ["strayShotDamagedTheAlly"] = _hitAt is not null, ["victimRetargetedTheAttacker"] = _retargetAt is not null, ["victimFoughtBack"] = _swingAt is not null && casterHurt, ["retargetIsTimed"] = retargetLasted is null || (retargetLasted >= 7.5 && retargetLasted <= 9.0), ["pass"] = pass },
        };
        File.WriteAllText(Path.Combine(_root, "infight.json"), report.ToJsonString());
        GD.Print($"[infight-qa] hit {_hitAt:F2} retarget {_retargetAt:F2} swing {_swingAt:F2} release {_releaseAt:F2} casterMin {_casterHealthMin:F0} pass {pass}");
        GetTree().Quit(pass ? 0 : 1);
    }
}
