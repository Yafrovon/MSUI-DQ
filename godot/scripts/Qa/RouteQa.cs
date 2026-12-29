using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Enemies;
using Fps.Core.Episode;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// M4 route fixture (FPS-LAW LEVEL-01/02, ENC-01..04, ENC-06/08/09, ENEMY-06): a bot walks Episode 1's
/// authored rooms in order along the navmesh, fights what it meets the way a player would (nearest
/// visible enemy, the blunderbuss up close, the fire staff for Heavies and Brutes, the wand otherwise;
/// strafes or backs away while an enemy telegraphs), reaches the boss door (the checkpoint), dies there
/// to three hounds and respawns with the same loadout, then fights Gerstahn through her phases, collects
/// her drops and walks out through the unlocked gate. Records per room: time, kills, damage, deaths,
/// doors; per boss: wake, phase log, death, drops, doors. Writes <c>_work/m4-qa/&lt;run&gt;/route.json</c>
/// and captures per room and per phase, then quits. Input source: injected application input.
/// </summary>
public partial class RouteQa : Node
{
    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly string _root;
    private readonly string _end;
    private Enemy? CurrentBoss => _roomIndex >= 0 && _roomIndex < _route.Length ? _game.BossFor(_route[_roomIndex].Encounter) : null;
    private IEnumerable<Door> CurrentDoors => _game.DoorsFor(_route[_roomIndex].Encounter);
    private readonly List<JsonObject> _rooms = new();
    private Room[] _route = Array.Empty<Room>();
    private int _roomIndex = -1;
    private bool _rewound;
    private Vector3[] _path = Array.Empty<Vector3>();
    private int _pathIndex;
    private Vector3 _target;
    private Vector3 _lastFeet;
    private double _t, _roomStart, _lastRepath;
    private int _killsAtRoom, _damageAtRoom, _deathsAtRoom;
    private int _deaths;
    private bool _wasDead;
    private JsonObject _room = new();
    private enum Stage { Walk, DeathTest, DeathWait, ToBoss, BossFight, Collect, ExitSwitch, Leave, Done }
    private Stage _stage = Stage.Walk;
    private readonly List<Enemy> _hounds = new();
    private Vector3 _doorFeet;
    private Arsenal.Snapshot? _loadoutAtDoor;
    private JsonObject _bossReport = new();
    private JsonObject _deathReport = new();
    private string? _pendingCapture;
    private readonly Queue<string> _captureQueue=new();
    private int _framesSincePending;
    private readonly HashSet<string> _phaseCaptures = new();
    private readonly HashSet<string> _attackCaptures=new();
    private bool _finished;
    private bool _previousFrameCaptured;
    private readonly List<double> _playFrameMs=new();
    private readonly List<object> _hitches=new();
    private double _collectStart;
    // Bot habits a player has (run 5 lessons): give up on an enemy you cannot hit (a caster behind the cell bars), kill the adds
    // beside a boss first, and keep moving for a moment after a tell ends (a bolt aimed at launch still needs outrunning).
    private readonly Dictionary<int, (double since, int hitsThen)> _shootingAt = new();
    private readonly Dictionary<int, double> _ignoreUntil = new();
    private double _dodgeUntil;
    private float _dodgeSide = 1f;
    private int _lastTellEnemy;
    private double _lastLosReport = -10;
    private double _lastCombatReport;

    private bool CanSee(Enemy e)
    {
        var q = PhysicsRayQueryParameters3D.Create(_body.Camera.GlobalPosition, e.GlobalPosition + Vector3.Up * (e.Row.CapsuleHeight * 0.55f), RegionScene.WorldLayer | RegionScene.TerrainLayer);
        return GetViewport().GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    public RouteQa(FpsGame game, PlayerBody body, WeaponRig rig, string root, string end = "gerstahn")
    {
        _game = game;
        _body = body;
        _rig = rig;
        _root = root;
        _end = end;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        _route = _game.Episode!.Rooms.Where(r => !r.OffRoute).ToArray(); // off-route rooms are staged, not walked (DEC-042)
        int end = Array.FindIndex(_route, r => r.Encounter == _end);
        if(end<0)throw new InvalidDataException("Route endpoint is missing: "+_end);
        _route = _route.Take(end + 1).ToArray();
        string? from = OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--from-room="))?["--from-room=".Length..];
        int start = Array.FindIndex(_route,r=>r.Id==from);
        if(from is not null&&start<0)throw new InvalidDataException("Unknown isolated leg: "+from);
        if(start>0) { _game.PrepareLegFixture(_route.Take(start).ToArray(),_route[start]); _route=_route.Skip(start).ToArray(); }
        _game.SetSpeedBoost(int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--qa-speed="))?[11..],out int boost)?boost:25);
        InitializeTelemetry();
        _lastFeet = _body.GlobalPosition;
        NextRoom();
    }

    public override void _Process(double delta)
    {
        double ms=delta*1000;
        RecordFrame(ms);
        if(_t>3)
        {
            if(!_previousFrameCaptured)_playFrameMs.Add(ms);
            if(ms>16)_hitches.Add(new{seconds=Math.Round(_t,2),frameMs=ms,captureReadback=_previousFrameCaptured,room=_roomIndex>=0&&_roomIndex<_route.Length?_route[_roomIndex].Id:"setup"});
        }
        _previousFrameCaptured=false;
        if(CurrentBoss is {} boss && !boss.Dead)
            foreach(int spell in boss.CastsBySpell.Keys.Where(s=>s>0))
                if(_attackCaptures.Add(boss.Row.Id+":"+spell))Capture($"{boss.Row.Id}-attack-{spell}.png");
        if (_pendingCapture is null) return;
        if (++_framesSincePending < 2) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, _pendingCapture));
        _previousFrameCaptured=true;
        _pendingCapture = _captureQueue.Count>0?_captureQueue.Dequeue():null;
        _framesSincePending=0;
    }

    private void Capture(string name) { if (DisplayServer.GetName()=="headless") return;  if(_pendingCapture is not null){if(_captureQueue.Count<6)_captureQueue.Enqueue(name);return;} _pendingCapture = name; _framesSincePending = 0; }

    private Rid Map => GetViewport().GetWorld3D().NavigationMap;

    private Vector3 RoomTarget(Room room)
    {
        Vector3 wp = _game.Stage!.WorldToRegion(room.Waypoint);
        if(room.Encounter=="ring-of-law")return wp; // Enter the arena through its open entrance, not a closed summon gate.
        if(room.CheckpointAt.Length==3)return _game.Stage.WorldToRegion(room.CheckpointAt);
        if (room.Encounter is null) return wp;
        // A boss room's first target is its gate (the checkpoint), 3 yd outside.
        foreach ((int _, Door door) in _game.Stage.Doors)
            if (room.Doors.Any(d => d.Opens == "encounter" && (d.Guid == 0 ? door.DisplayName == (d.Name ?? "") : d.Guid == door.Guid)))
            {
                Vector3 away = (_body.GlobalPosition - door.GlobalPosition) with { Y = 0f };
                return door.GlobalPosition + (away.LengthSquared() > 1e-3f ? away.Normalized() : Vector3.Forward) * 2.5f;
            }
        return wp;
    }

    private void NextRoom(int? to = null)
    {
        if (_roomIndex >= 0) CloseRoom();
        _roomIndex = to ?? _roomIndex + 1;
        if (_roomIndex >= _route.Length) { Finish(); return; }
        Room room = _route[_roomIndex];
        _bossReport = new(); _deathReport = new(); _phaseCaptures.Clear();
        _roomStart = _t;
        _killsAtRoom = _game.Run!.Kills;
        _damageAtRoom = _game.PlayerDamageTaken;
        _deathsAtRoom = _deaths;
        _room = new JsonObject { ["id"] = room.Id, ["name"] = room.Name, ["spawns"] = room.Spawns.Count(s => s.Closet is null), ["enteredAt"] = Math.Round(_t, 1) };
        _target = RoomTarget(room);
        Repath();
        _stage = Stage.Walk;
        Capture($"{room.Id}.png");
        GD.Print($"[m4-qa] → {room.Id} ({_target})");
    }

    private void CloseRoom()
    {
        Room room = _route[_roomIndex];
        _room["leftAt"] = Math.Round(_t, 1);
        _room["seconds"] = Math.Round(_t - _roomStart, 1);
        _room["kills"] = _game.Run!.Kills - _killsAtRoom;
        _room["damageTaken"] = _game.PlayerDamageTaken - _damageAtRoom;
        _room["deaths"] = _deaths - _deathsAtRoom;
        _room["held"] = new JsonArray(_rig.Arsenal.Held.OrderBy(x => x).Select(x => (JsonNode)x).ToArray());
        _room["ammo"] = new JsonObject { ["Shot"] = _rig.Arsenal.Ammo(AmmoKind.Shot), ["Arrows"] = _rig.Arsenal.Ammo(AmmoKind.Arrows), ["Mana"] = _rig.Arsenal.Ammo(AmmoKind.Mana) };
        _room["health"] = _game.Vitals.Health;
        if (_bossReport.Count > 0 && room.Encounter is not null) _room["boss"] = _bossReport.DeepClone();
        if (_deathReport.Count > 0 && room.Encounter is not null) _room["deathAtTheDoor"] = _deathReport.DeepClone();
        _rooms.Add(_room);
        File.WriteAllText(Path.Combine(_root,"rooms-progress.json"),new JsonArray(_rooms.Select(r=>(JsonNode)r.DeepClone()).ToArray()).ToJsonString(new(){WriteIndented=true}));
        GD.Print($"[m4-qa] {room.Id}: {_room["seconds"]} s, kills {_room["kills"]}, damage {_room["damageTaken"]}, deaths {_room["deaths"]}");
    }

    private Vector3 _walkAnchor;
    private double _lastAdvance, _sidestepUntil;
    private float _sidestep;
    private void Repath()
    {
        if (NavigationServer3D.MapGetIterationId(Map) == 0) return;
        Vector3 from = NavigationServer3D.MapGetClosestPoint(Map, _body.GlobalPosition);
        Vector3 to = NavigationServer3D.MapGetClosestPoint(Map, _target);
        _path = _stage == Stage.BossFight ? _game.Route(from,to)
            : _game.GuidedRoute(_route[_roomIndex],_body.GlobalPosition,to);
        _pathIndex = 0;
        _lastRepath = _t;
    }

    private Enemy? NearestVisibleEnemy(float range)
    {
        Enemy? best = null;
        float bestD = range;
        var space = GetViewport().GetWorld3D().DirectSpaceState;
        foreach (Enemy e in _game.Enemies)
        {
            if (!GodotObject.IsInstanceValid(e) || e.Dead || e.ActivationHeld || _hounds.Contains(e) && _stage != Stage.DeathWait) continue;
            if (e.Encounter is not null && (_stage != Stage.BossFight || e != CurrentBoss)) continue; // a boss is fought inside its arena, not shot through the gate
            if (_ignoreUntil.TryGetValue(e.Id, out double until) && _t < until) continue; // unreachable for now (shot at, never hit)
            float d = e.GlobalPosition.DistanceTo(_body.GlobalPosition);
            if (d >= bestD) continue;
            var q = PhysicsRayQueryParameters3D.Create(_body.Camera.GlobalPosition, e.GlobalPosition + Vector3.Up * (e.Row.CapsuleHeight * 0.55f), RegionScene.WorldLayer | RegionScene.TerrainLayer);
            if (space.IntersectRay(q).Count > 0) continue;
            best = e; bestD = d;
        }
        return best;
    }

    private int WeaponFor(Enemy e, float distance)
    {
        var a = _rig.Arsenal;
        bool Has(string id, AmmoKind kind) => a.Held.Contains(id) && (kind == AmmoKind.None ||
            a.Ammo(kind) >= (id switch { "fire-staff" => 5, "frost-staff" => 2, "blunderbuss" => 2, _ => 1 }));
        if (e.Row.Archetype is EnemyArchetype.Heavy or EnemyArchetype.Brute or EnemyArchetype.Boss && Has("fire-staff", AmmoKind.Mana) && distance > 5f) return 4;
        if (distance < 3 && Has("axe",AmmoKind.None)) return 9;
        if (distance < 2.6f && Has("sword",AmmoKind.None)) return 6;
        if (distance > 9 && Has("crossbow",AmmoKind.Arrows)) return 8;
        if (distance < 7f && Has("blunderbuss", AmmoKind.Shot)) return 2;
        if (Has("bow", AmmoKind.Arrows) && (distance > 12f || a.ActiveId=="bow" && distance>6f)) return 3;
        if(Has("frost-staff",AmmoKind.Mana))return 5;
        if(Has("wand",AmmoKind.None))return 7;
        return 1;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        SampleCombat();
        if (_finished || _roomIndex < 0 || _roomIndex >= _route.Length) return;
        // A checkpoint restore teleports the body: re-path from where it stands.
        bool dead = _game.PlayerDead;
        if (dead && !_wasDead) { _deaths++; if (_stage == Stage.BossFight) _bossReport["deathsInside"] = (_bossReport["deathsInside"]?.GetValue<int>() ?? 0) + 1; GD.Print($"[m4-qa] died at {_t:F1} s ({_route[_roomIndex].Id})"); }
        if (!dead && _wasDead) Repath();
        _wasDead = dead;
        if (dead)
        {
            _rewound = true;
            if (_stage == Stage.DeathWait && _deathReport["diedAt"] is null) _deathReport["diedAt"] = Math.Round(_t, 1);
            _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false); _rig.ScriptedInput = ArsenalInput.None; return;
        }
        if (_body.GlobalPosition.DistanceTo(_lastFeet) > 5f) Repath();
        _lastFeet = _body.GlobalPosition;
        // DEC-099. A death can rewind past a victory that was never saved. Go back to that boss, as the objective does for a player.
        if (_rewound && !dead)
        {
            _rewound = false;
            int undone = Array.FindIndex(_route, r => r.Encounter is { } key && !_game.Run!.Defeated(key));
            if (undone >= 0 && (undone < _roomIndex || (undone == _roomIndex && _stage is Stage.Collect or Stage.ExitSwitch or Stage.Leave))) { GD.Print($"[m4-qa] victory over {_route[undone].Encounter} was rewound; going back"); NextRoom(undone); return; }
        }
        Room room = _route[_roomIndex];
        // Open source chambers can wake during the last approach pack. Fight the
        // attacking boss instead of ignoring it to finish a waypoint behind us.
        if(_stage==Stage.Walk && room.Encounter is null && _roomIndex+1<_route.Length
            && _route[_roomIndex+1].Encounter is {} nextEncounter
            && _game.BossFor(nextEncounter)?.Encounter is {Woke:true})
        {NextRoom();_stage=Stage.ToBoss;return;}
        if (_stage == Stage.BossFight && _t - _lastCombatReport > 5)
        {
            _lastCombatReport = _t;
            GD.Print($"[route-combat] {_t:F1} player {_body.GlobalPosition} hp {_game.Vitals.Health} speed {_body.State.HorizontalSpeed:F1} boss {CurrentBoss?.GlobalPosition} hp {CurrentBoss?.Health} state {CurrentBoss?.CurrentState} shots {_rig.ShotsFired} hits {_rig.HitsLanded}");
            if (_bossReport["combatCapture"] is null) { Capture($"{room.Encounter}-combat.png"); _bossReport["combatCapture"] = true; }
        }
        // A boss room holds the door death test, the fight and any restart after a death inside (DEC-041); ordinary rooms are short.
        double budget = room.Encounter is null ? 240.0 : 600.0;
        if (_t - _roomStart > budget) { GD.PrintErr($"[m4-qa] {room.Id}: timed out"); _room["timedOut"] = true; CloseRoom(); Finish(); return; }

        switch (_stage)
        {
            case Stage.Walk:
                if (Engage(30f)) return;
                if (room.Encounter == "magmus")
                {
                    if (_game.LyceumTarget(_body.GlobalPosition) is {} goal)
                    {
                        if (_target != goal.at) { _target=goal.at; Repath(); }
                        if (goal.action.StartsWith("Light") && _body.GlobalPosition.DistanceTo(_target)<3.1f)
                        {
                            _body.ScriptedInput=new(0,0,false);
                            _body.AimAt(_target+Vector3.Up);
                            if (!_game.TryUseSwitch())
                            {
                                _body.ScriptedInput=new(.2f,1,false);
                                if(_t-_lastLosReport>2) { _lastLosReport=_t; GD.Print($"[route] use blocked at {_body.GlobalPosition}, target {_target}, aim {-_body.Camera.GlobalBasis.Z}"); }
                            }
                        }
                        else WalkPath();
                        return;
                    }
                    _target = _game.Stage!.WorldToRegion(room.Waypoint);
                    Repath();
                    _stage = Stage.ToBoss;
                    return;
                }
                if (WalkPath() || CurrentBoss?.Encounter?.Woke == true)
                {
                    if (room.Encounter is null) { NextRoom(); return; }
                    if (OS.GetCmdlineUserArgs().Contains("--door-death-test")) _stage = Stage.DeathTest;
                    else { _target = _game.Stage!.WorldToRegion(room.Waypoint); Repath(); _stage = Stage.ToBoss; }
                }
                break;
            case Stage.DeathTest:
                // At the boss door: the checkpoint has been taken there; die to three hounds and come back (ENC-08).
                _doorFeet = _body.GlobalPosition;
                _loadoutAtDoor = _rig.Arsenal.Save();
                Vector3 fwd = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
                Vector3 right = fwd.Cross(Vector3.Up);
                foreach (Vector3 at in new[] { _body.GlobalPosition + fwd * 3f, _body.GlobalPosition + right * 3f, _body.GlobalPosition - right * 3f })
                    _hounds.Add(_game.SpawnEnemyForFixture(_game.Roster.Find("bloodhound")!, at + Vector3.Up * 0.3f, 400 + _hounds.Count));
                _deathReport = new JsonObject { ["startedAt"] = Math.Round(_t, 1), ["healthBefore"] = _game.Vitals.Health };
                _stage = Stage.DeathWait;
                break;
            case Stage.DeathWait:
                _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false);
                _rig.ScriptedInput = ArsenalInput.None;
                if (_deathReport["diedAt"] is null && _game.PlayerDead) _deathReport["diedAt"] = Math.Round(_t, 1);
                if (_deathReport["diedAt"] is not null && !_game.PlayerDead)
                {
                    var after = _rig.Arsenal.Save();
                    bool sameLoadout = _loadoutAtDoor is not null && after.Held.SequenceEqual(_loadoutAtDoor.Held) && after.Ammo.OrderBy(a => a.Key).SequenceEqual(_loadoutAtDoor.Ammo.OrderBy(a => a.Key));
                    _deathReport["respawnedAt"] = Math.Round(_t, 1);
                    _deathReport["feetFromDoorCheckpoint"] = Math.Round(_body.GlobalPosition.DistanceTo(_doorFeet), 2);
                    _deathReport["sameWeaponsAndAmmo"] = sameLoadout;
                    _deathReport["health"] = _game.Vitals.Health;
                    _deathReport["pass"] = sameLoadout && _body.GlobalPosition.DistanceTo(_doorFeet) < 1.5f && _game.Vitals.Health > 0;
                    foreach (Enemy h in _hounds) _game.RemoveEnemy(h);
                    _hounds.Clear();
                    _target = _game.Stage!.WorldToRegion(room.Waypoint);
                    Repath();
                    _stage = Stage.ToBoss;
                    GD.Print($"[m4-qa] respawned at the door: {_deathReport["pass"]}");
                }
                else if (_t - _deathReport["startedAt"]!.GetValue<double>() > 60) { _deathReport["pass"] = false; foreach (Enemy h in _hounds) _game.RemoveEnemy(h); _hounds.Clear(); _stage = Stage.ToBoss; _target = _game.Stage!.WorldToRegion(room.Waypoint); Repath(); }
                break;
            case Stage.ToBoss:
                if (CurrentBoss is { } boss && boss.Encounter is { Woke: true })
                {
                    _stage = Stage.BossFight; _bossReport["wokeAt"] = Math.Round(_t, 1);
                    // Look back at the gate for the ENC-03 capture (it closes behind the player), then the fight.
                    if (CurrentDoors.FirstOrDefault() is { } gate)
                    {
                        _body.AimAt(gate.GlobalPosition + Vector3.Up * 1.5f);
                        _bossReport["gateLockedOnWake"] = gate.Locked && !gate.Open;
                        _bossReport["gateDistanceOnWake"] = Math.Round(gate.GlobalPosition.DistanceTo(_body.GlobalPosition), 1);
                    }
                    _bossReport["sourceDoorCount"]=CurrentDoors.Count();
                    Capture($"{room.Encounter}-{(CurrentDoors.Any()?"gate-locked":"open-chamber")}.png");
                    break;
                }
                if(CurrentBoss is {Dead:false} roaming && _target.DistanceTo(roaming.GlobalPosition)>3 && room.Encounter!="ring-of-law")
                {_target=roaming.GlobalPosition;Repath();}
                if (Engage(45f, preferBoss: room.Encounter=="ring-of-law" && _game.Ring?.State==Fps.Core.Encounters.RingState.Waves)) return;
                if (WalkPath()) { _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false); }
                break;
            case Stage.BossFight:
            {
                Enemy? b = CurrentBoss;
                if(b is null && room.Encounter=="ring-of-law" && _game.Ring?.State!=Fps.Core.Encounters.RingState.Complete)
                { _stage=Stage.ToBoss;_target=_game.Stage!.WorldToRegion(room.Waypoint);Repath();break; }
                if (b is null || !GodotObject.IsInstanceValid(b)) { _stage = Stage.Collect; break; }
                if (b.Encounter is { Woke: false, Dead: false })
                {
                    // DEC-041: the bot died inside and the encounter reset; the gate is open again, so walk back in and start over.
                    _bossReport["resets"] = b.Encounter.Resets;
                    _target = _game.Stage!.WorldToRegion(room.Waypoint);
                    Repath();
                    _stage = Stage.ToBoss;
                    GD.Print($"[m4-qa] {room.Id}: encounter reset after a death inside (reset #{b.Encounter.Resets}); re-entering");
                    break;
                }
                if (b.Encounter is { } runner)
                {
                    foreach ((string phase, float at) in runner.PhaseLog)
                        if (_phaseCaptures.Add(phase) && phase != "p1") Capture($"{room.Encounter}-{phase}.png");
                }
                if (b.Dead)
                {
                    _bossReport["diedAt"] = Math.Round(_t, 1);
                    _bossReport["fightSeconds"] = Math.Round(b.Encounter!.Elapsed, 1);
                    _bossReport["engagedSeconds"] = Math.Round(_t-(_bossReport["wokeAt"]?.GetValue<double>()??_t),1);
                    _bossReport["groundTremorHits"] = b.GroundBurstHits;
                    _bossReport["jumpedTremors"] = b.GroundBurstJumps;
                    _bossReport["phases"] = new JsonArray(b.Encounter!.PhaseLog.Select(p => (JsonNode)$"{p.phase}@{p.at:F1}").ToArray());
                    _bossReport["casts"] = b.Encounter.Casts;
                    _bossReport["landedDamageHits"]=b.LandedDamageHits;
                    _bossReport["equipmentCount"]=b.EquipmentCount;
                    _bossReport["castsBySpell"]=new JsonObject(b.CastsBySpell.Select(p=>KeyValuePair.Create<string,JsonNode?>(p.Key.ToString(),JsonValue.Create(p.Value))));
                    _bossReport["closetsAlive"] = _game.Enemies.Count(e => GodotObject.IsInstanceValid(e) && !e.Dead && !ReferenceEquals(e, b));
                    _bossReport["dropsOnFloor"] = new JsonArray(_game.Pickups.Where(p => !p.Collected).Select(p => (JsonNode)p.Definition.Id).ToArray());
                    Capture($"{room.Encounter}-dead.png");
                    _bossReport["gateOpenOnDeath"] = CurrentDoors.All(d => !d.Locked);
                    _stage = Stage.Collect;
                    _collectStart = _t;
                    break;
                }
                Engage(40f, preferBoss: true);
                break;
            }
            case Stage.Collect:
            {
                if(room.Encounter=="ring-of-law" && _game.Ring?.State!=Fps.Core.Encounters.RingState.Complete)
                { _stage=Stage.ToBoss;_target=_game.Stage!.WorldToRegion(room.Waypoint);Repath();break; }
                if (Engage(30f)) return;
                Pickup? next = _game.Pickups.FirstOrDefault(p => !p.Collected && (p.Definition.Kind == Fps.Core.Loot.PickupKind.Key || p.Definition.Kind == Fps.Core.Loot.PickupKind.Weapon && p.GlobalPosition.DistanceTo(_body.GlobalPosition) < 25f));
                if (next == null && _game.Vitals.Health < 100 && _t - _collectStart < 8)
                    next = _game.Pickups.Where(p => !p.Collected && p.Definition.Kind == Fps.Core.Loot.PickupKind.Health &&
                        p.GlobalPosition.DistanceTo(_body.GlobalPosition)<22).MinBy(p=>p.GlobalPosition.DistanceTo(_body.GlobalPosition));
                if (next is null || _t - _collectStart > 40)
                {
                    _bossReport["heldAfter"] = new JsonArray(_rig.Arsenal.Held.OrderBy(x => x).Select(x => (JsonNode)x).ToArray());
                    _bossReport["keys"] = new JsonArray(_game.Run!.Keys.Select(x => (JsonNode)x).ToArray());
                    _bossReport["gateOpen"] = CurrentDoors.All(d => d.Open && !d.Locked);
                    _bossReport["pass"] = _bossReport["diedAt"] is not null && _rig.Arsenal.Held.Count >= 2 && _game.Run.Keys.Count >= 1 && _bossReport["gateOpen"]!.GetValue<bool>();
                    if(room.Encounter=="ring-of-law" && _end=="ring-of-law") { _stage=Stage.ExitSwitch; _target=_game.Stage!.Switches["ring-exit"].GlobalPosition; Repath(); return; }
                    NextRoom();
                    return;
                }
                if (_target.DistanceTo(next.GlobalPosition) > 0.5f) { _target = next.GlobalPosition; Repath(); }
                WalkPath();
                break;
            }
            case Stage.ExitSwitch:
                if(_game.Stage!.ActivatedSwitches.Contains("ring-exit")) { _bossReport["exitSwitch"]=true; Capture("episode-tally.png"); _collectStart=_t; _stage=Stage.Done; break; }
                if(_body.GlobalPosition.DistanceTo(_target)<3) { _body.AimAt(_target+Vector3.Up);_game.TryUseSwitch(); }
                else WalkPath();
                break;
            case Stage.Done:
                _body.ScriptedInput=new PlayerBody.ScriptedMove(0,0,false);_rig.ScriptedInput=ArsenalInput.None;
                if(_t-_collectStart>2)NextRoom();
                break;
        }
    }

    /// <summary>Fight the nearest visible enemy: stop, aim, pick the weapon, fire; strafe or back away while it telegraphs. Returns true while busy.</summary>
    private bool Engage(float range, bool preferBoss = false)
    {
        // Beside a boss, the adds die first (the Torturer at her side, the closets): a player never lets them plink while dueling her.
        Enemy? add = preferBoss ? NearestVisibleEnemy(20f) : null;
        if (add is { Encounter: not null }) add = null;
        Enemy? e = add ?? (preferBoss && CurrentBoss is { } b && !b.Dead ? b : NearestVisibleEnemy(range));
        if (e is null) return false;
        if (e.Encounter is not null && !CanSee(e))
        {
            // Out of her sight (her scream pushed the bot behind a pillar, or worse): walk to where she stands instead of firing at a wall.
            if (_target.DistanceTo(e.GlobalPosition) > 1.5f) { _target = e.GlobalPosition; Repath(); }
            if (_t - _lastLosReport > 5.0)
            {
                _lastLosReport = _t;
                Door? gate = _game.Stage!.Doors.Values.FirstOrDefault(d => d.DisplayName.Contains("gate", StringComparison.OrdinalIgnoreCase));
                GD.Print($"[m4-qa] boss out of sight: bot {_body.GlobalPosition} boss {e.GlobalPosition} d={e.GlobalPosition.DistanceTo(_body.GlobalPosition):F1}" + (gate is null ? "" : $" gate {(gate.Open ? "open" : "closed")}{(gate.Locked ? " locked" : "")} bot→gate {gate.GlobalPosition.DistanceTo(_body.GlobalPosition):F1} boss→gate {gate.GlobalPosition.DistanceTo(e.GlobalPosition):F1}"));
            }
            WalkPath();
            return true;
        }
        // Shot at for 4 s without a single hit landing: it is behind something (cell bars); walk on and try again in 30 s.
        if (_shootingAt.TryGetValue(e.Id, out var shooting))
        {
            if (_rig.HitsLanded > shooting.hitsThen) _shootingAt[e.Id] = (_t, _rig.HitsLanded);
            else if (_t - shooting.since > 4.0) { _ignoreUntil[e.Id] = _t + 30.0; _shootingAt.Remove(e.Id); GD.Print($"[m4-qa] cannot hit {e.Row.Id} #{e.Id}; ignoring it for 30 s"); return false; }
        }
        else _shootingAt[e.Id] = (_t, _rig.HitsLanded);
        float distance = e.GlobalPosition.DistanceTo(_body.GlobalPosition);
        _body.AimAt(e.GlobalPosition + Vector3.Up * (e.Row.CapsuleHeight * 0.55f));
        bool telegraphing = e.CurrentState is "Tell" or "Fire" or "DashTell" or "Dash";
        if (telegraphing)
        {
            if (_lastTellEnemy != e.Id || _t > _dodgeUntil + 0.5) _dodgeSide = -_dodgeSide; // alternate so a wall never pins the strafe
            _lastTellEnemy = e.Id;
            _dodgeUntil = _t + 1.0; // keep moving a second past the tell: a bolt aimed at launch is outrun, not sidestepped
        }
        float forward = 0f, strafe = 0f;
        if (preferBoss) strafe = _dodgeSide; // sustain the orbit between tells as a player does.
        bool meleeTell = e.Brain.CurrentAttack.IsMelee || e.Brain.CurrentAttack.Accent=="detonation"; // react to the active pattern, not the boss's default melee row
        if (telegraphing && meleeTell) forward = -1f;
        else if (telegraphing || _t < _dodgeUntil) strafe = _dodgeSide;
        else if (distance > 22f && !e.Row.Attack.IsMelee) forward = 1f; // close on a caster that holds its band
        // A boss is kited, never dueled at arm's length: hold an 8–18 yd band so her melee needs a walk and her bolts a flight (run 6: the
        // bot stood on her and died in phase 3 every time).
        if ((e.Encounter is not null || preferBoss) && !(telegraphing && meleeTell)) { if (distance < 8f) forward = -1f; else if (distance > 18f) forward = 1f; }
        // Gate-mouth kiting blocked the recorded total (DEC-043). Steer inward when retreat would cross the entrance.
        if (preferBoss && CurrentBoss is { } arenaBoss && CurrentDoors.FirstOrDefault() is { } arenaGate)
        {
            Vector3 inward = (arenaBoss.SpawnPoint - arenaGate.GlobalPosition) with { Y = 0 };
            if (inward.LengthSquared() > 0.01f && (_body.GlobalPosition - arenaGate.GlobalPosition).Dot(inward.Normalized()) < 5f)
            {
                inward = inward.Normalized();
                Vector3 fwd = -_body.Camera.GlobalBasis.Z, right = _body.Camera.GlobalBasis.X;
                forward = inward.Dot(fwd); strafe = inward.Dot(right);
            }
        }
        bool jump = telegraphing && e.Brain.CurrentAttack.GroundOnly;
        if(preferBoss && CurrentBoss is { } homeBoss)
        {
            Vector3 home = homeBoss.SpawnPoint;
            Vector3 towardHome = (home - _body.GlobalPosition) with {Y=0};
            if(towardHome.Length()>24 && !(telegraphing && meleeTell))
            {
                Vector3 safe=NavigationServer3D.MapGetClosestPoint(Map,home);
                var route=NavigationServer3D.MapGetPath(Map,NavigationServer3D.MapGetClosestPoint(Map,_body.GlobalPosition),safe,true);
                Vector3 step=route.FirstOrDefault(p=>p.DistanceTo(_body.GlobalPosition)>2,home)-_body.GlobalPosition;
                step=(step with {Y=0}).Normalized();
                forward=step.Dot(-_body.Camera.GlobalBasis.Z);strafe=step.Dot(_body.Camera.GlobalBasis.X);
            }
        }
        // Stay on the bridge. Even a small sideways input can take the bot off
        // the Black Anvil at Quake running speed.
        if (NearBlackAnvil() || preferBoss && CurrentBoss?.Row.Id == "incendius")
        {
            forward = strafe = 0;
            jump = telegraphing && e.Brain.CurrentAttack.GroundOnly;
        }
        else if (preferBoss && CurrentBoss?.Row.Id == "fineous")
        {
            forward = distance > 22 ? 1 : distance < 6 ? -.45f : 0;
            strafe = telegraphing && distance < 18 ? .38f*_dodgeSide : 0;
            jump = false;
        }
        else AvoidWalls(ref forward,ref strafe,e,telegraphing && meleeTell);
        _body.ScriptedInput = new PlayerBody.ScriptedMove(forward, strafe, jump);
        int slot = WeaponFor(e, distance);
        SetCombatFire(e,distance,slot);
        return true;
    }

    private bool NearBlackAnvil()
    {
        if (_route[_roomIndex].Encounter is not ("incendius" or "baelgar" or "fineous")) return false;
        var center = _game.Stage!.WorldToRegion(_game.Episode!.Rooms.Single(r=>r.Encounter=="incendius").Waypoint);
        return _body.GlobalPosition.DistanceSquaredTo(center) < 52*52;
    }

    /// <summary>Follow the path. Returns true when the target is reached.</summary>
    private bool WalkPath()
    {
        _rig.ScriptedInput = ArsenalInput.None;
        if (_body.GlobalPosition.DistanceTo(_walkAnchor)>1.2f)
        {
            _walkAnchor=_body.GlobalPosition;
            _lastAdvance=_t;
        }
        if (_t-_lastAdvance>1.4)
        {
            _lastAdvance=_t;
            _sidestepUntil=_t+.36;
            _sidestep=_sidestep>0 ? -1 : 1;
            Repath();
            GD.Print($"[route] stuck {_body.GlobalPosition}, target {_target}, path {_path.Length} from {_path.FirstOrDefault()} to {_path.LastOrDefault()}");
        }
        if (_t<_sidestepUntil)
        {
            _body.AimAt(_target with {Y=_body.Camera.GlobalPosition.Y});
            _body.ScriptedInput=new PlayerBody.ScriptedMove(.5f,_sidestep,true);
            return false;
        }
        // Combat strafing leaves the old route segment behind. Rejoin from the current
        // feet instead of steering at a stale corner through the corridor wall.
        if(_t-_lastRepath>1.5)Repath();
        if (_path.Length == 0) { if (_t - _lastRepath > 1.0) Repath(); return _body.GlobalPosition.DistanceTo(_target) < 2f; }
        while (_pathIndex < _path.Length && new Vector2(_path[_pathIndex].X - _body.GlobalPosition.X, _path[_pathIndex].Z - _body.GlobalPosition.Z).Length() < 1.2f) _pathIndex++;
        if (_pathIndex >= _path.Length) { _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false); return true; }
        Vector3 next = _path[_pathIndex];
        _body.AimAt(new Vector3(next.X, _body.Camera.GlobalPosition.Y, next.Z));
        bool jump = !NearBlackAnvil() && !(_route[_roomIndex].Approach.Length>0 && _stage==Stage.Walk)
            && next.Y - _body.GlobalPosition.Y > 0.6f;
        _body.ScriptedInput = new PlayerBody.ScriptedMove(1f, 0f, jump);
        return false;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        SetPhysicsProcess(false);
        int cleared = _rooms.Count(r => r["timedOut"] is null);
        bool reachedExit=_end!="dagran" || _game.EpisodeFinished && _game.Run!.BossesDefeated==_game.Episode!.Rooms.Count(r=>r.Encounter!=null);
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input; a bot walks data/episodes/ep1.json along the navmesh and fights what it sees",
            ["profile"] = "isolated QA",
            ["display"] = DisplayServer.GetName(),
            ["isolatedLeg"] = OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--from-room=")),
            ["rooms"] = new JsonArray(_rooms.Select(r => (JsonNode)r.DeepClone()).ToArray()),
            ["totalSeconds"] = Math.Round(_t, 1), ["deaths"] = _deaths, ["kills"] = _game.Run!.Kills,
            ["seed"] = _game.Run.Seed,
            ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString(),
            ["LEVEL-01"] = new JsonObject { ["roomsReached"] = cleared, ["of"] = _route.Length, ["pass"] = reachedExit && cleared == _route.Length && _rooms.Where(r => r["boss"] is not null).All(r => r["boss"]!["pass"]?.GetValue<bool>() == true) },
            ["ENC-06"] = new JsonObject { ["secondsIncludingDeaths"] = Math.Round(_t,1), ["withinTwentyMinutes"] = _t <= 1200, ["endpoint"] = _end },
            ["LEVEL-03"] = new JsonObject { ["exitActivated"] = _game.EpisodeFinished, ["bosses"] = _game.Run.BossesDefeated },
            ["composition"] = new JsonArray(_game.Episode!.Composition(_game.Roster, _game.Stage!.SpawnEntries).Select(c => (JsonNode)new JsonObject { ["room"] = c.RoomId, ["standing"] = c.Standing, ["ranged"] = c.Ranged, ["melee"] = c.Melee, ["closet"] = c.Closet, ["rows"] = new JsonArray(c.Rows.Distinct().Select(r => (JsonNode)r).ToArray()) }).ToArray()),
            ["ENC-08"] = _deathReport.DeepClone(),
            ["ENC-01/02/03/09"] = _bossReport.DeepClone(),
        };
        FinishTelemetry(report);
        File.WriteAllText(Path.Combine(_root, "route.json"), report.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        var frames=_playFrameMs.OrderBy(x=>x).ToArray();
        if(frames.Length>0)File.WriteAllText(Path.Combine(_root,"frame-pacing.json"),System.Text.Json.JsonSerializer.Serialize(new{basis="render deltas during full route; first3s excluded; intervals caused by the fixture PNG readback separated explicitly; all >16ms intervals retained",medianMs=frames[frames.Length/2],p99Ms=frames[Math.Min(frames.Length-1,(int)(frames.Length*.99))],hitches=_hitches},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        GD.Print($"[m4-qa] {cleared}/{_route.Length} rooms in {_t:F0} s, {_deaths} death(s), boss {_bossReport["pass"]}, door death test {_deathReport["pass"]}");
        GetTree().Quit(report["LEVEL-01"]!["pass"]!.GetValue<bool>() && (_end=="dagran" || _t <= 1200) ? 0 : 1);
    }
}
