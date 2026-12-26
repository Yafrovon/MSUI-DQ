using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M1 shooting fixture (FPS-LAW WEAP-04/05/11, ENEMY-02/03/04/05, ENEMY-08) through the application
/// path: a Bloodhound is placed 10 yd ahead; the wand primary is held for 4 s with injected input while
/// the body stands still; samples record shots, hits, damage, the enemy's state and distance, and the
/// player's health; screenshots at 0.4 s (travel/impact visible) and 2.5 s. Writes
/// <c>_work/m1-shoot-qa/&lt;run&gt;/shoot.json</c>, then quits.
/// </summary>
public partial class ShootQa : Node
{
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly Enemy _enemy;
    private readonly Func<int> _playerHealth;
    private readonly string _root;
    private readonly List<JsonObject> _samples = new();
    private double _t;
    private int _shots;
    private double? _firstHitAt, _deathAt;

    public ShootQa(PlayerBody body, WeaponRig rig, Enemy enemy, Func<int> playerHealth, string root)
    {
        _body = body;
        _rig = rig;
        _enemy = enemy;
        _playerHealth = playerHealth;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        _enemy.Died += _ => _deathAt ??= _t;
    }

    public override void _Process(double delta)
    {
        if ((_t >= 0.4 && _shots == 0) || (_t >= 2.5 && _shots == 1))
        {
            _shots++;
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, $"shot-{_shots}.png"));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        bool fire = _t >= 0.2 && _t < 4.2;
        _rig.ScriptedInput = new ArsenalInput(fire, false, false);
        _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false);
        if (!_enemy.Dead) _body.AimAt(_enemy.GlobalPosition + Vector3.Up * 0.5f); // a player would aim; the fixture aims for it
        if (_rig.HitsLanded > 0) _firstHitAt ??= _t;
        float distance = (_enemy.GlobalPosition - _body.GlobalPosition).Length();
        _samples.Add(new JsonObject
        {
            ["t"] = Math.Round(_t, 3), ["shots"] = _rig.ShotsFired, ["hits"] = _rig.HitsLanded, ["damage"] = Math.Round(_rig.DamageDealt, 1),
            ["impacts"] = _rig.Impacts, ["enemyHealth"] = Math.Round(_enemy.Health, 1), ["enemyState"] = _enemy.CurrentState,
            ["distance"] = Math.Round(distance, 2), ["playerHealth"] = _playerHealth(), ["flinches"] = _enemy.FlinchCount,
        });
        if (_t >= 6.0) Finish();
    }

    private void Finish()
    {
        SetPhysicsProcess(false);
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (WeaponRig.ScriptedInput, PlayerBody.ScriptedInput)",
            ["weapon"] = _rig.Arsenal.ActiveId, ["kit"] = _rig.Arsenal.Active?.Mode(ModeSlot.Primary)?.KitSpellId,
            ["shotsFired"] = _rig.ShotsFired, ["hitsLanded"] = _rig.HitsLanded, ["damageDealt"] = Math.Round(_rig.DamageDealt, 1), ["impacts"] = _rig.Impacts,
            ["firstHitAt"] = _firstHitAt, ["enemyDeathAt"] = _deathAt, ["timeToKillFromFirstHit"] = _firstHitAt is { } f && _deathAt is { } d ? Math.Round(d - f, 3) : null,
            ["enemy"] = new JsonObject { ["name"] = _enemy.Row.Name, ["archetype"] = _enemy.Row.Archetype.ToString(), ["maxHealth"] = _enemy.Row.Health, ["flinches"] = _enemy.FlinchCount, ["attacksLanded"] = _enemy.AttacksLanded, ["dead"] = _enemy.Dead },
            ["playerHealthEnd"] = _playerHealth(),
            ["WEAP-04"] = new JsonObject { ["expectedShotsIn4s"] = 20, ["pass"] = _rig.ShotsFired is >= 19 and <= 21 },
            ["ENEMY-02"] = new JsonObject { ["band"] = "Rusher 1–2 s at the intended weapon (wand is not the intended weapon; informational)", ["ttk"] = _firstHitAt is { } f2 && _deathAt is { } d2 ? Math.Round(d2 - f2, 3) : null },
            ["samples"] = new JsonArray(_samples.Select(s => (JsonNode)s.DeepClone()).ToArray()),
        };
        File.WriteAllText(Path.Combine(_root, "shoot.json"), report.ToJsonString());
        GD.Print($"[m1-shoot-qa] shots {_rig.ShotsFired}, hits {_rig.HitsLanded}, damage {_rig.DamageDealt:F0}, impacts {_rig.Impacts}, enemy {(_enemy.Dead ? "dead" : _enemy.CurrentState)} hp {_enemy.Health:F0}, player hp {_playerHealth()}, flinches {_enemy.FlinchCount}");
        GetTree().Quit(0);
    }
}
