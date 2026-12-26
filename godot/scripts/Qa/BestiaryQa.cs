using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M3 bestiary fixture (FPS-LAW ENEMY-01..05, ENEMY-08 per roster row, through the application path).
/// For each row of data/game/roster.json, one at a time at the entrance: the creature is placed ahead
/// in sight (wake by sight is timed), the body holds the row's intended weapon and aims at it.
/// Phase 1, the telegraph: the fixture waits for the first tell, captures it, and dodges the way a
/// player would (strafe against ranged and area attacks, back away from melee) from the tell's start;
/// it records tell→fire time and the damage taken while dodging. Phase 2, the kill: the body stands
/// and fires until the row dies; it records time-to-kill from the first hit against the ENEMY-02 band,
/// flinches, whether the drop appeared in the death tick, and whether the corpse persists. A Priority
/// gets a hurt ally to heal. Writes <c>_work/m3-qa/&lt;run&gt;/bestiary.json</c> and
/// <c>&lt;row&gt;-tell.png</c>, then quits. Input source: injected application input.
/// </summary>
public partial class BestiaryQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly EnemyRoster _roster;
    private readonly string _root;
    private readonly List<JsonObject> _rows = new();
    private int _index = -1;
    private Enemy? _enemy;
    private Enemy? _ally;
    private JsonObject _row = new();
    private int _phase; // 0 setup, 1 telegraph, 2 dodge, 3 kill, 4 corpse, 5 next
    private double _t, _phaseAt, _rowStart;
    private double? _wokeAt, _tellAt, _firedAt, _firstHitAt, _deathAt;
    private int _damageAtTell, _damageAtKillStart, _damageInTelegraphWindow;
    private double _telegraphWindowEnd = double.MaxValue;
    private bool _diedDuringRow;
    private Vector3 _stage;
    private float _stageYaw;
    private int _pickupsBeforeDeath;
    private int _dropsAtDeathTick;
    private float _allyHealthBeforeHeal;
    private string? _pendingCapture;
    private int _framesSincePending;
    private bool _finished;
    private static readonly string[] Order =
    {
        "anvilrage-reservist", "anvilrage-guardsman", "anvilrage-footman", "anvilrage-soldier", "anvilrage-officer", "anvilrage-warden",
        "anvilrage-medic", "anvilrage-marshal", "twilight-ambassador", "twilight-emissary", "twilight-torturer", "fireguard",
        "fireguard-destroyer", "bloodhound", "bloodhound-mastiff", "ragereaver-golem", "warbringer-construct",
    };

    public BestiaryQa(FpsGame game, PlayerBody body, WeaponRig rig, EnemyRoster roster, string root)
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
        // The stage is 8 yd into the entrance hall: the spawn sits in the tunnel, and a body backing away from
        // a swing must not end up inside the tunnel wall (the first run did, and died there).
        _stage = _body.GlobalPosition + Forward * 8f;
        _stageYaw = _body.Yaw;
        NextRow();
    }

    public override void _Process(double delta)
    {
        if (_pendingCapture is null) return;
        if (++_framesSincePending < 2) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, _pendingCapture));
        _pendingCapture = null;
    }

    private Vector3 Forward => (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();

    private void NextRow()
    {
        _index++;
        if (_index >= Order.Length) { Finish(); return; }
        EnemyRow row = _roster.Find(Order[_index]) ?? throw new InvalidDataException(Order[_index]);
        _game.ClearPickups();
        _body.Place(_stage, _stageYaw);
        _game.Vitals.Heal(200, overheal: true);
        // A death in an earlier row restores the checkpoint arsenal (wand only): give everything back and refill.
        foreach (var w in _rig.Table.Weapons.OrderBy(w => w.Slot)) _rig.Arsenal.Give(w.Id);
        foreach (AmmoKind kind in new[] { AmmoKind.Shot, AmmoKind.Arrows, AmmoKind.Mana }) _rig.Arsenal.AddAmmo(kind, 500);
        _diedDuringRow = false;
        _damageInTelegraphWindow = 0;
        _telegraphWindowEnd = double.MaxValue;
        _wokeAt = _tellAt = _firedAt = _firstHitAt = _deathAt = null;
        _dropsAtDeathTick = 0;
        _rowStart = _t;
        var weapon = _rig.Table.Find(row.IntendedWeapon)!;
        _rig.ScriptedInput = new ArsenalInput(false, false, false, SelectSlot: weapon.Slot);
        float distance = row.Attack.IsHeal ? 12f : row.Attack.HoldMin > 0f ? 14f : row.Archetype is EnemyArchetype.Elemental or EnemyArchetype.Charger ? 8f : row.Archetype == EnemyArchetype.Heavy ? 14f : 5f;
        Vector3 feet = _body.GlobalPosition + Forward * distance + Vector3.Up * 0.3f;
        _enemy = _game.SpawnEnemyForFixture(row, feet, 100 + _index);
        _enemy.TellStarted += OnTell;
        _enemy.Fired += OnFired;
        _enemy.Died += OnDied;
        if (row.Attack.IsHeal)
        {
            // A hurt Reservist beside the medic, so there is someone to heal.
            _ally = _game.SpawnEnemyForFixture(_roster.Find("anvilrage-reservist")!, feet + Forward.Cross(Vector3.Up) * 3f, 900 + _index);
            _ally.Hit(new HitInfo(15f, _ally.GlobalPosition, Vector3.Up, Forward, ShotArchetype.Hitscan, null));
            _allyHealthBeforeHeal = _ally.Health;
        }
        _row = new JsonObject
        {
            ["id"] = row.Id, ["name"] = row.Name, ["entry"] = row.Entry, ["archetype"] = row.Archetype.ToString(), ["attack"] = row.Attack.Archetype, ["spell"] = row.Attack.SpellId,
            ["placedAtYards"] = distance, ["intendedWeapon"] = row.IntendedWeapon, ["tellRequired"] = row.Attack.TellSeconds,
        };
        _phase = 1;
        _phaseAt = _t;
    }

    private void OnTell(Enemy e)
    {
        if (_tellAt is not null) return;
        _tellAt = _t;
        _damageAtTell = _game.PlayerDamageTaken;
        _pendingCapture = $"{e.Row.Id}-tell.png";
        _framesSincePending = 0;
    }

    private void OnFired(Enemy e)
    {
        if (_firedAt is not null) return;
        _firedAt = _t;
        // The telegraphed attack is judged until it has resolved: a swing or ray at once, a projectile after its flight.
        _telegraphWindowEnd = _t + (e.Row.Attack.IsProjectile ? 1.4 : 0.3);
    }

    private void OnDied(Enemy e)
    {
        _deathAt = _t;
        // The drop is spawned by the game inside the same Died dispatch (ENEMY-05: within 1 tick).
        _dropsAtDeathTick = _game.Pickups.Count() - _pickupsBeforeDeath;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        if (_enemy is null || !GodotObject.IsInstanceValid(_enemy)) return;
        EnemyRow row = _enemy.Row;
        Vector3 aim = _enemy.GlobalPosition + Vector3.Up * (row.CapsuleHeight * 0.55f);
        if (!_enemy.Dead) _body.AimAt(aim);
        if (_wokeAt is null && _enemy.CurrentState != "Idle") _wokeAt = _t;
        if (_game.PlayerDead) _diedDuringRow = true;
        if (_tellAt is not null && _t <= _telegraphWindowEnd) _damageInTelegraphWindow = _game.PlayerDamageTaken - _damageAtTell;
        _pickupsBeforeDeath = _deathAt is null ? _game.Pickups.Count() : _pickupsBeforeDeath;

        float forward = 0f, strafe = 0f;
        bool fire = false;
        switch (_phase)
        {
            case 1: // wait for the first tell
                if (_tellAt is not null) { _phase = 2; _phaseAt = _t; }
                else if (_t - _phaseAt > 8.0) { _row["telegraph"] = new JsonObject { ["observed"] = false }; _phase = 3; _phaseAt = _t; _damageAtKillStart = _game.PlayerDamageTaken; }
                break;
            case 2: // dodge from the tell: back away from a swing, strafe from everything else, only while the attack is live
                bool live = _t <= _telegraphWindowEnd && _t - _phaseAt < 1.6;
                if (live && row.Attack.IsMelee) forward = -1f; else if (live) strafe = 1f;
                if (row.Attack.IsHeal) { forward = 0f; strafe = 0f; }
                bool resolved = _firedAt is not null && _t > _telegraphWindowEnd;
                if (resolved || _t - _phaseAt > 6.0)
                {
                    double? tellToFire = _firedAt is { } f2 && _tellAt is { } t2 ? Math.Round(f2 - t2, 3) : null;
                    int taken = _damageInTelegraphWindow;
                    _row["telegraph"] = new JsonObject
                    {
                        ["observed"] = true, ["tellAt"] = Round(_tellAt), ["firedAt"] = Round(_firedAt), ["tellToFireSeconds"] = tellToFire,
                        ["tellLongEnough"] = tellToFire is { } tf && tf >= row.Attack.TellSeconds - 0.02,
                        ["dodge"] = row.Attack.IsHeal ? "n/a (no player attack)" : row.Attack.IsMelee ? "backed away from the tell" : "strafed from the tell",
                        ["damageFromTheTelegraphedAttack"] = taken, ["dodged"] = row.Attack.IsHeal || taken == 0,
                        ["projectiles"] = _enemy.ProjectilesLaunched,
                    };
                    if (row.Attack.IsHeal && _ally is not null && GodotObject.IsInstanceValid(_ally))
                        _row["heal"] = new JsonObject { ["allyBefore"] = _allyHealthBeforeHeal, ["allyAfter"] = _ally.Health, ["healsCast"] = _enemy.HealsCast, ["healed"] = _ally.Health > _allyHealthBeforeHeal };
                    _phase = 3; _phaseAt = _t; _damageAtKillStart = _game.PlayerDamageTaken;
                }
                break;
            case 3: // kill with the intended weapon's primary
                fire = !_enemy.Dead;
                if (_firstHitAt is null && _rig.HitsLanded > _hitsAtKillStart) _firstHitAt = _t;
                if (_enemy.Dead) { _phase = 4; _phaseAt = _t; }
                else if (_t - _phaseAt > 25.0) { _phase = 4; _phaseAt = _t; }
                break;
            case 4: // corpse and drop
                if (_t - _phaseAt >= 1.0)
                {
                    var (min, max) = EnemyRoster.TtkBand(row.Archetype);
                    double? ttk = _firstHitAt is { } h && _deathAt is { } d ? Math.Round(d - h, 3) : null;
                    _row["kill"] = new JsonObject
                    {
                        ["killed"] = _enemy.Dead, ["firstHitAt"] = Round(_firstHitAt), ["deathAt"] = Round(_deathAt), ["ttkSeconds"] = ttk,
                        ["band"] = $"{min}–{max} s", ["inBand"] = ttk is { } v && v >= min - 0.05 && v <= max + 0.05,
                        ["shots"] = _rig.ShotsFired - _shotsAtKillStart, ["hits"] = _rig.HitsLanded - _hitsAtKillStart,
                        ["damageTakenWhileKilling"] = _game.PlayerDamageTaken - _damageAtKillStart, ["flinches"] = _enemy.FlinchCount,
                        ["weaponUsed"] = _weaponAtKill, ["playerDiedDuringRow"] = _diedDuringRow,
                        ["corpsePersists"] = GodotObject.IsInstanceValid(_enemy) && _enemy.Dead,
                    };
                    _row["drops"] = new JsonObject { ["expected"] = row.Drops.Length, ["spawnedInDeathTick"] = _dropsAtDeathTick, ["pass"] = _dropsAtDeathTick == row.Drops.Length };
                    _row["wokeAtSeconds"] = _wokeAt is { } w ? Math.Round(w - _rowStart, 3) : null;
                    _rows.Add(_row);
                    GD.Print($"[m3-qa] {row.Id}: tell→fire {_row["telegraph"]?["tellToFireSeconds"]}, dodged {_row["telegraph"]?["dodged"]}, ttk {ttk} ({min}–{max}), flinches {_enemy.FlinchCount}, drops {_dropsAtDeathTick}/{row.Drops.Length}");
                    Cleanup();
                    NextRow();
                    return;
                }
                break;
        }
        if (_phase == 3 && _hitsAtKillStart < 0) { _hitsAtKillStart = _rig.HitsLanded; _shotsAtKillStart = _rig.ShotsFired; _weaponAtKill = _rig.Arsenal.ActiveId; }
        _body.ScriptedInput = new PlayerBody.ScriptedMove(forward, strafe, false);
        if (_phase != 1 || _t - _rowStart > 0.1) _rig.ScriptedInput = new ArsenalInput(fire, false, false);
    }

    private int _hitsAtKillStart = -1, _shotsAtKillStart;
    private string? _weaponAtKill;

    private void Cleanup()
    {
        if (_enemy is not null) _game.RemoveEnemy(_enemy);
        if (_ally is not null) _game.RemoveEnemy(_ally);
        _enemy = null;
        _ally = null;
        _hitsAtKillStart = -1;
        _game.ClearPickups();
    }

    private static double? Round(double? v) => v is { } x ? Math.Round(x, 3) : null;

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        SetPhysicsProcess(false);
        int rows = _rows.Count;
        int telegraphed = _rows.Count(r => r["telegraph"]?["tellLongEnough"]?.GetValue<bool>() == true);
        int dodged = _rows.Count(r => r["telegraph"]?["dodged"]?.GetValue<bool>() == true);
        int killed = _rows.Count(r => r["kill"]?["killed"]?.GetValue<bool>() == true);
        int inBand = _rows.Count(r => r["kill"]?["inBand"]?.GetValue<bool>() == true);
        int deaths = _rows.Count(r => r["kill"]?["playerDiedDuringRow"]?.GetValue<bool>() == true);
        int dropped = _rows.Count(r => r["drops"]?["pass"]?.GetValue<bool>() == true);
        int woke = _rows.Count(r => r["wokeAtSeconds"] is not null);
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input (PlayerBody.ScriptedInput, WeaponRig.ScriptedInput); one roster row at a time at the entrance",
            ["rows"] = rows,
            ["ENEMY-08"] = new JsonObject { ["wokeBySight"] = woke, ["pass"] = woke == rows },
            ["ENEMY-03"] = new JsonObject { ["telegraphAtLeastTheTell"] = telegraphed, ["dodgedFromTheTell"] = dodged, ["pass"] = telegraphed == rows && dodged == rows },
            ["ENEMY-02"] = new JsonObject { ["killed"] = killed, ["ttkInBand"] = inBand, ["playerDeathsDuringRows"] = deaths, ["note"] = "Rusher/Priority/Charger bands are behavioural (see RosterTests); Rushers die to one blast by SPEC §5" },
            ["ENEMY-05"] = new JsonObject { ["dropInDeathTick"] = dropped, ["pass"] = dropped == rows },
            ["perRow"] = new JsonArray(_rows.Select(r => (JsonNode)r.DeepClone()).ToArray()),
        };
        File.WriteAllText(Path.Combine(_root, "bestiary.json"), report.ToJsonString());
        GD.Print($"[m3-qa] rows {rows}: woke {woke}, telegraphed {telegraphed}, dodged {dodged}, killed {killed}, ttk in band {inBand}, drops {dropped}");
        GetTree().Quit(0);
    }
}
