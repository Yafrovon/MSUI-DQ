using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Loot;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// Death and checkpoint fixture (FPS-LAW ENC-08, DEC-030, DEC-032): the entrance checkpoint holds the
/// starting shotgun; the body then collects a bow pickup and fires five shots (so the arsenal differs
/// from the checkpoint), three Bloodhounds are placed around it and it stands still until they kill
/// it. Two seconds later the checkpoint restores: the fixture asserts the feet are back at the
/// checkpoint, health is 100, the arsenal is the checkpoint's (the starting shotgun, 12 Shot), the bow lies
/// on the floor again where it was collected, and the post-checkpoint hounds are removed,
/// while kills counted before death stay counted. Writes <c>_work/death-qa/&lt;run&gt;/death.json</c>,
/// <c>dead.png</c> and <c>respawn.png</c>, then quits. Input source: injected application input.
/// </summary>
public partial class DeathQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly PickupTable _table;
    private readonly RunState _run;
    private readonly string _root;
    private readonly List<JsonObject> _samples = new();
    private readonly List<Enemy> _hounds = new();
    private readonly List<Vector3> _houndSpawns = new();
    private Vector3 _checkpointFeet;
    private float _checkpointYaw;
    private Vector3 _weaponFeet;
    private double _t;
    private double? _deathAt, _respawnAt;
    private int _stage; // 0 collect, 1 fire, 2 hounds, 3 dead, 4 respawned
    private int _killsBeforeDeath;
    private JsonArray? _houndsAtRespawn;
    private bool _houndsResetAtRespawn;
    private string? _pendingCapture;
    private int _framesSincePending;
    private bool _finished;

    public DeathQa(FpsGame game, PlayerBody body, WeaponRig rig, PickupTable table, RunState run, string root)
    {
        _game = game;
        _body = body;
        _rig = rig;
        _table = table;
        _run = run;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        _checkpointFeet = _body.GlobalPosition;
        _checkpointYaw = _body.Yaw;
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        _weaponFeet = _body.GlobalPosition + forward * 2.5f; // outside the respawn touch radius, so the returned weapon is not re-collected on respawn
        _game.SpawnPickup(_table.Weapon("bow"), _weaponFeet, ceremony: true);
        _game.SaveCheckpoint();
        _body.AimAt(_body.GlobalPosition + forward * 8f + Vector3.Up * 1.3f);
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
        _body.ScriptedInput = new PlayerBody.ScriptedMove(_stage == 0 ? 1f : 0f, 0f, false); // walk onto the weapon, then stand
        bool fire = _stage == 1;
        _rig.ScriptedInput = new ArsenalInput(fire, false, false);
        switch (_stage)
        {
            case 0 when _rig.Arsenal.Held.Contains("bow"):
                _stage = 1; // auto-switched to the bow on pickup (Quake), raise 150 ms
                break;
            case 1 when _rig.ShotsFired >= 5:
                _stage = 2;
                _rig.ScriptedInput = ArsenalInput.None;
                PlaceHounds();
                _killsBeforeDeath = _run.Kills;
                break;
            case 2 when _game.Vitals.Dead:
                _stage = 3;
                _deathAt = _t;
                _pendingCapture = "dead.png"; _framesSincePending = 0;
                break;
            case 3 when !_game.Vitals.Dead:
                _stage = 4;
                _respawnAt = _t;
                // DEC-087. These three actors spawned after the checkpoint.
                _houndsAtRespawn = new JsonArray();
                _houndsResetAtRespawn = _hounds.Count == 3 && _hounds.All(h => !_game.Enemies.Contains(h));
                _pendingCapture = "respawn.png"; _framesSincePending = 0;
                break;
        }
        _samples.Add(new JsonObject
        {
            ["t"] = Math.Round(_t, 3), ["stage"] = _stage, ["health"] = _game.Vitals.Health, ["shot"] = _rig.Arsenal.Ammo(AmmoKind.Shot),
            ["held"] = _rig.Arsenal.Held.Count, ["feetDistanceToCheckpoint"] = Math.Round(_body.GlobalPosition.DistanceTo(_checkpointFeet), 2),
        });
        if (_stage == 4 && _t - _respawnAt >= 0.5 && _pendingCapture is null) Finish();
        else if (_t >= 40.0) Finish();
    }

    private void PlaceHounds()
    {
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        Vector3 right = forward.Cross(Vector3.Up);
        foreach (Vector3 at in new[] { _body.GlobalPosition + forward * 3f, _body.GlobalPosition + right * 3f, _body.GlobalPosition - right * 3f })
        {
            Enemy hound = _game.SpawnEnemyForFixture(_game.Roster.Find("bloodhound")!, at + Vector3.Up * 0.3f, _hounds.Count + 11);
            _hounds.Add(hound);
            _houndSpawns.Add(at + Vector3.Up * 0.3f);
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        SetPhysicsProcess(false);
        var arsenal = _rig.Arsenal;
        Pickup? replaced = _game.Pickups.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && !p.Collected && p.Definition.WeaponId == "bow");
        bool feetBack = _body.GlobalPosition.DistanceTo(_checkpointFeet) < 0.15f;
        bool yawBack = MathF.Abs(Mathf.AngleDifference(_body.Yaw, _checkpointYaw)) < 0.01f;
        bool vitalsBack = _game.Vitals.Health == 100 && _game.Vitals.Armor == 0 && !_game.Vitals.Dead;
        bool arsenalBack = arsenal.Held.Count == 1 && arsenal.Held.Contains("starter-blunderbuss") && arsenal.ActiveId == "starter-blunderbuss" && arsenal.Ammo(AmmoKind.Shot) == 12 && arsenal.Ammo(AmmoKind.Arrows) == 0;
        bool weaponReplaced = replaced is not null && replaced.GlobalPosition.DistanceTo(_weaponFeet) < 0.2f;
        bool houndsReset = _houndsResetAtRespawn;
        bool inputBack = _body.InputEnabled;
        double? respawnDelay = _deathAt is { } d && _respawnAt is { } r ? Math.Round(r - d, 3) : null;
        bool pass = _deathAt is not null && _respawnAt is not null && feetBack && yawBack && vitalsBack && arsenalBack && weaponReplaced && houndsReset && inputBack && _run.Kills == _killsBeforeDeath;
        var report = new JsonObject
        {
            ["build"] = GetType().Assembly.ManifestModule.ModuleVersionId.ToString(), ["seed"] = _run.Seed, ["profile"] = "isolated QA",
            ["inputSource"] = "injected application input (PlayerBody.ScriptedInput, WeaponRig.ScriptedInput); enemies: three Bloodhounds 8921 at 3 yd",
            ["deathAt"] = _deathAt, ["respawnAt"] = _respawnAt, ["respawnDelaySeconds"] = respawnDelay,
            ["shotsFiredBeforeDeath"] = _rig.ShotsFired, ["killsBeforeDeath"] = _killsBeforeDeath, ["killsAfter"] = _run.Kills,
            ["after"] = new JsonObject
            {
                ["feetDistanceToCheckpoint"] = Math.Round(_body.GlobalPosition.DistanceTo(_checkpointFeet), 3), ["yawDelta"] = Math.Round(Mathf.AngleDifference(_body.Yaw, _checkpointYaw), 4),
                ["health"] = _game.Vitals.Health, ["armor"] = _game.Vitals.Armor, ["held"] = new JsonArray(arsenal.Held.OrderBy(x => x).Select(x => (JsonNode)x).ToArray()), ["active"] = arsenal.ActiveId,
                ["shot"] = arsenal.Ammo(AmmoKind.Shot), ["bowReplacedAt"] = replaced is null ? null : $"{replaced.GlobalPosition}",
                ["houndsOnRestoreTick"] = _houndsAtRespawn,
                ["houndsHalfASecondLater"] = new JsonArray(_hounds.Where(GodotObject.IsInstanceValid).Select((h, i) => (JsonNode)new JsonObject { ["state"] = h.CurrentState, ["dead"] = h.Dead, ["distanceToSpawn"] = Math.Round(h.GlobalPosition.DistanceTo(_houndSpawns[i]), 2), ["health"] = h.Health }).ToArray()),
            },
            ["ENC-08"] = new JsonObject
            {
                ["diedToEnemies"] = _deathAt is not null, ["respawnedAtCheckpoint"] = feetBack && yawBack, ["checkpointLoadout"] = arsenalBack, ["vitalsReset"] = vitalsBack,
                ["weaponCollectedSinceCheckpointReturnedToFloor"] = weaponReplaced, ["postCheckpointEnemiesRemoved"] = houndsReset, ["killsKept"] = _run.Kills == _killsBeforeDeath, ["inputRestored"] = inputBack,
                ["pass"] = pass,
            },
            ["samples"] = new JsonArray(_samples.Where((s, i) => i % 6 == 0).Select(s => (JsonNode)s.DeepClone()).ToArray()),
        };
        File.WriteAllText(Path.Combine(_root, "death.json"), report.ToJsonString());
        GD.Print($"[death-qa] died at {_deathAt:F2} s, respawned at {_respawnAt:F2} s; feet back {feetBack}, arsenal back {arsenalBack} (held {string.Join(',', arsenal.Held)}, shot {arsenal.Ammo(AmmoKind.Shot)}), weapon replaced {weaponReplaced}, hounds reset {houndsReset}, pass {pass}");
        GetTree().Quit(pass ? 0 : 1);
    }
}
