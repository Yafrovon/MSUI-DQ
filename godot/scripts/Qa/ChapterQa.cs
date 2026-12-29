using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Campaign;
using Fps.Core.Enemies;
using Fps.Core.Loot;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// DEC-106 fixture (<c>--chapter-qa --chapter=&lt;id&gt;</c>): a bot plays a campaign chapter from its first step to its last
/// objective. It follows the current objective as the HUD names it, fights what comes, takes what is dropped and starts
/// again from the last save when it dies. Input source: injected application input. Writes <c>_work/chapter-qa/&lt;run&gt;/chapter.json</c>.
/// </summary>
public partial class ChapterQa : Node
{
    private readonly FpsGame _game; private readonly PlayerBody _body; private readonly WeaponRig _rig; private readonly string _root;
    private readonly double _budget, _every; private double _picture = 4; private int _taken; private readonly HashSet<string>? _only;
    private double _t, _lastPath, _anchorAt, _sideUntil, _dodgeUntil, _superAt, _beamUntil, _lastSay, _openAt; private float _side = 1, _dodge = 1;
    private (string Text, Vector3 At, string? Use)? _barrier; private Pickup? _fetching; private double _fetchAt, _barrierAt, _yardAt; private Vector3 _yard;
    private Vector3[] _path = []; private int _corner; private Vector3 _target, _anchor, _last; private Objective? _aim; private bool _wasDead, _done;
    private int _deaths, _stuck, _peak; private readonly List<JsonObject> _log = []; private readonly HashSet<string> _seen = [];
    private readonly Dictionary<int, (double Since, int Hits)> _firing = []; private readonly Dictionary<int, double> _ignore = [];
    private readonly Dictionary<Pickup, double> _refused = []; private readonly List<double> _frames = []; private readonly Dictionary<string, int> _deathsTo = [];
    private double _say = 20;
    private readonly double[] _was = new double[8];
    /// <summary>What changed since the last frame: pipelines compiled, nodes made, garbage collected, and the scripts' own share.</summary>
    private string Why()
    {
        double[] now = [Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh), Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface), Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw),
            Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization), Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), GC.CollectionCount(2), GC.CollectionCount(0), Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)];
        string text = $"pipelines mesh {now[0] - _was[0]} surface {now[1] - _was[1]} draw {now[2] - _was[2]} special {now[3] - _was[3]} nodes {now[4] - _was[4]:+0;-0;0} resources {now[7] - _was[7]:+0;-0;0} gc2 {now[5] - _was[5]} gc0 {now[6] - _was[6]} process {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:F0} physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:F0}";
        text += $" kills {_game.Run!.Kills} awake {Living().Count(e => e.Brain.State != BrainState.Idle)} hp {_game.Vitals.Health}+{_game.Vitals.Armor}, particles {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):F0} draws, video {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:F0} MB";
        now.CopyTo(_was, 0); return text;
    }
    // Released casts distinguish a roster entry from a projectile the player actually has to dodge.
    private readonly Dictionary<int, int> _casterShots = [];
    private readonly HashSet<int> _observed = [];
    private readonly HashSet<int> _bearsAwake = [];
    private int _meleeSwings;
    private readonly bool _waitForMelee = OS.GetCmdlineUserArgs().Contains("--wait-for-melee");
    private readonly List<string> _slow = []; private bool _justShot; private int _before;
    private readonly Queue<string> _shots = []; private int _wait;

    public ChapterQa(FpsGame game, PlayerBody body, WeaponRig rig, string root)
    {
        _game = game; _body = body; _rig = rig; _root = root; Name = "ChapterQa";
        string? Arg(string key) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(key))?[key.Length..];
        _budget = double.TryParse(Arg("--budget="), out double b) ? b : 2400;
        _every = double.TryParse(Arg("--pictures="), out double s) ? s : 0;
        if (double.TryParse(Arg("--say="), out double say)) _say = say;
        _only = Arg("--only=")?.Split(',').ToHashSet();
    }
    public override void _Ready() { _body.Scripted = _rig.Scripted = true; _game.SetSpeedBoost(25); _last = _anchor = _body.GlobalPosition; Capture("start"); }
    private Rid Map => GetViewport().GetWorld3D().NavigationMap;
    private void Capture(string name) { if (DisplayServer.GetName() != "headless" && _shots.Count < 8) _shots.Enqueue(name); }

    public override void _Process(double delta)
    {
        double ms = delta * 1000;
        // A picture costs a readback of its own; that frame says nothing about play.
        if (_t > 3 && !_justShot) { _frames.Add(ms); if (ms > 25) { Vector3 w = _game.Coords!.ToWorld(_body.GlobalPosition); _slow.Add($"{_t:F1} s {ms:F0} ms at {w.X:F0},{w.Y:F0} enemies {_game.Enemies.Count} (+{_game.Enemies.Count - _before}) {Why()}"); GD.Print($"[cost] SLOW {ms:F0} ms at {Time.GetTicksMsec()}"); } Why(); }
        _before = _game.Enemies.Count; _justShot = false;
        if (_shots.Count == 0 || ++_wait < 3) return;
        _justShot = true;
        _wait = 0; GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_root, $"{_game.Chapter!.Id}-{_shots.Dequeue()}.png"));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_done || _game.Board is not { } board) return;
        _t += delta;
        foreach (var enemy in _game.Enemies)
        {
            if (!IsInstanceValid(enemy) || !_observed.Add(enemy.Id)) continue;
            if (enemy.Row.Entry == 822)
                enemy.Woke += e => { if (_bearsAwake.Add(e.SourceGuid) && _bearsAwake.Count <= 3) Capture($"bear-{e.SourceGuid}"); };
            enemy.Fired += e =>
            {
                if (!e.Brain.CurrentAttack.IsMelee || e.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition) >= 32 * 32) return;
                if (++_meleeSwings <= 6) Capture($"swipe-{_meleeSwings}");
            };
            if (enemy.Row.Archetype != EnemyArchetype.Caster) continue;
            enemy.Fired += e => _casterShots[e.Row.Entry] = _casterShots.GetValueOrDefault(e.Row.Entry) + 1;
        }
        if (_game.EpisodeFinished || _only is not null && _only.All(board.Done)) { Finish(true); return; }
        if (_t > _budget) { Finish(false); return; }
        bool dead = _game.PlayerDead;
        if (dead && !_wasDead)
        {
            _deaths++;
            var killer = Living().Where(e => e.Brain.State != BrainState.Idle).GroupBy(e => e.Row.Name).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "?";
            _deathsTo[killer] = _deathsTo.GetValueOrDefault(killer) + 1;
            GD.Print($"[chapter-qa] {_t:F0} s died to {killer} on the way to {_aim?.Id} at {Where()}; near: {string.Join(", ", Living().Where(e => e.Brain.State != BrainState.Idle).OrderBy(e => e.GlobalPosition.DistanceTo(_body.GlobalPosition)).Take(6).Select(e => { Vector3 w = _game.Coords!.ToWorld(e.GlobalPosition); return $"{e.Row.Id} {w.X:F0},{w.Y:F0},{w.Z:F0} {e.GlobalPosition.DistanceTo(_body.GlobalPosition):F0} yd {(e.CanSee(_body) ? "sees" : "blind")} from {e.SourceGuid}"; }))}");
        }
        if (_wasDead && !dead) { _path = []; _aim = null; _firing.Clear(); }
        _wasDead = dead;
        if (dead || _game.Film is not null) { Still(); return; }
        if (_body.GlobalPosition.DistanceTo(_last) > 6) _path = [];
        _last = _body.GlobalPosition;
        int awake = Living().Count(e => e.Brain.State != BrainState.Idle && e.GlobalPosition.DistanceTo(_body.GlobalPosition) < 100);
        _peak = Math.Max(_peak, awake);

        if (_aim is not null && board.Done(_aim.Id)) { Close(); }
        if (_aim is null)
        {
            // DEC-112. --only selects the stopping point. Follow the prerequisites to get there.
            _aim = board.Current;
            if (_aim is not null) { _openAt = _t; GD.Print($"[chapter-qa] {_t:F0} s → {_aim.Id}"); }
        }
        if (_t - _lastSay > _say) { _lastSay = _t; GD.Print($"[chapter-qa] {_t:F0} s {Where()} hp {_game.Vitals.Health}+{_game.Vitals.Armor} kills {_game.Run!.Kills} awake {awake} {_aim?.Id} {(_aim is null ? "" : board.Progress(_aim))} {_rig.Arsenal.ActiveId}{(_say < 10 ? $" swim {_body.Swimming} corner {_corner}/{_path.Length} next {(_corner < _path.Length ? _game.Coords!.ToWorld(_path[_corner]).ToString("F0") : "-")} fetch {_fetching?.Definition.Id}" : "")}"); }

        if (_every > 0 && _t > _picture) { _picture = _t + _every; Capture($"{++_taken:000}"); }
        if (Fight()) { _yardAt = _t; return; }
        // Once it goes for something it goes all the way round for it, as a player would for a weapon left down a mine.
        if (_fetching is { } held && (!IsInstanceValid(held) || held.Collected || _t - _fetchAt > 60)) { if (IsInstanceValid(held) && !held.Collected) { _refused[held] = _t + 90; GD.Print($"[chapter-qa] {_t:F0} s left {held.Definition.Id} at {_game.Coords!.ToWorld(held.GlobalPosition)}"); } _fetching = null; }
        if (_fetching is null && Fetch() is { } found) { _fetching = found; _fetchAt = _t; }
        if (_fetching is { } thing) { Walk(thing.GlobalPosition); return; }
        if (_aim is null) { Still(); if (_t - _openAt > 20 && !board.Complete) { GD.Print("[chapter-qa] nothing is open to do"); Finish(false); } return; }
        Vector3 goal = _game.ObjectivePlace(_aim, _body.GlobalPosition);
        if (_t - _barrierAt > 3) { _barrierAt = _t; _barrier = _game.Barrier(_game.Route(NavQuery.Floor(Map, _body.GlobalPosition), NavQuery.Floor(Map, goal)), goal); }
        if (_barrier is { } bar)
        {
            if (bar.Use is not null && _body.GlobalPosition.DistanceTo(bar.At) < 3.4f)
            {
                Still(); _body.AimAt(bar.At + Vector3.Up);
                if (_game.TryUseSwitch()) { _barrier = null; GD.Print($"[chapter-qa] {_t:F0} s used {bar.Use}"); return; }
                _body.ScriptedInput = new(.5f, 0, false); // a step closer
                if (_t - _yardAt > 75) { GD.Print($"[chapter-qa] gave up: cannot use {bar.Use}"); Finish(false); }
                return;
            }
            goal = bar.At;
        }
        // Somewhere nobody can walk out of is a fault of the chapter, not a reason to stand there for an hour.
        if (_body.GlobalPosition.DistanceTo(_yard) > 12) { _yard = _body.GlobalPosition; _yardAt = _t; }
        if (_t - _yardAt > 75) { GD.Print($"[chapter-qa] gave up: in one place for 75 s at {Where()} going to {_game.Coords!.ToWorld(goal)}"); Finish(false); return; }
        Walk(goal);
    }

    private string Where() { Vector3 w = _game.Coords!.ToWorld(_body.GlobalPosition); return $"({w.X:F0}, {w.Y:F0}, {w.Z:F0})"; }
    private void Still() { _body.ScriptedInput = new(0, 0, false); _rig.ScriptedInput = ArsenalInput.None; }
    private IEnumerable<Enemy> Living() => _game.Enemies.Where(e => IsInstanceValid(e) && !e.Dead && !e.ActivationHeld);
    private void Close()
    {
        _log.Add(new JsonObject { ["objective"] = _aim!.Id, ["at"] = Math.Round(_t), ["seconds"] = Math.Round(_t - _openAt), ["kills"] = _game.Run!.Kills, ["deaths"] = _deaths, ["health"] = _game.Vitals.Health, ["damage"] = _game.PlayerDamageTaken,
            ["held"] = string.Join(",", _rig.Arsenal.Held.OrderBy(x => x)), ["shot"] = _rig.Arsenal.Ammo(AmmoKind.Shot), ["arrows"] = _rig.Arsenal.Ammo(AmmoKind.Arrows), ["mana"] = _rig.Arsenal.Ammo(AmmoKind.Mana) });
        GD.Print($"[chapter-qa] {_t:F0} s done: {_log[^1].ToJsonString()}"); Capture(_aim.Id + "-done"); _aim = null;
    }

    private Pickup? Fetch()
    {
        var a = _rig.Arsenal; var v = _game.Vitals;
        bool Wants(Pickup p) => p.Definition.Kind switch
        {
            PickupKind.Weapon or PickupKind.Key => true, PickupKind.Health => v.Health < 80, PickupKind.Armor => v.Armor < 50, PickupKind.ArmorBonus => v.Armor < 100,
            PickupKind.Ammo => a.Ammo(p.Definition.Ammo) < a.AmmoCap(p.Definition.Ammo) * .6f, _ => false,
        };
        return _game.Pickups.Where(p => !p.Collected && p.Available && !(_refused.TryGetValue(p, out double until) && _t < until) && Wants(p)
            && p.GlobalPosition.DistanceTo(_body.GlobalPosition) < (p.Definition.Kind is PickupKind.Weapon or PickupKind.Key ? 60 : v.Health < 40 ? 45 : 22)).MinBy(p => p.GlobalPosition.DistanceTo(_body.GlobalPosition));
    }

    private bool Sees(Enemy e)
    {
        using var q = PhysicsRayQueryParameters3D.Create(_body.Camera.GlobalPosition, e.GlobalPosition + Vector3.Up * (e.Row.CapsuleHeight * .55f), RegionScene.WorldLayer | RegionScene.TerrainLayer);
        return GetViewport().GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    private bool Fight()
    {
        Vector3 here = _body.GlobalPosition;
        bool Counts(Enemy e) => _aim is { Kind: ObjectiveKind.Kill } o ? o.Entries.Contains(e.Row.Entry) : e.Encounter is not null && _aim?.Encounter == e.Row.Id;
        // Whatever is coming, and the ones the objective asks for, nearest first.
        var foe = Living().Where(e => !(_ignore.TryGetValue(e.Id, out double until) && _t < until)).Select(e => (e, d: e.GlobalPosition.DistanceTo(here)))
            .Where(x => x.d < (x.e.Brain.State != BrainState.Idle ? 40 : Counts(x.e) ? 30 : 9)).OrderBy(x => x.d + (x.e.Encounter is null ? 0 : 6)).Select(x => x.e).FirstOrDefault(Sees);
        if (foe is null) return false;
        // Opt-in visual check. Let the first melee attacker close and swing in view.
        if (_waitForMelee && _t < 20 && _meleeSwings < 2 && foe.Brain.CurrentAttack.IsMelee)
        {
            Still();
            _body.AimAt(foe.GlobalPosition + Vector3.Up * (foe.Row.CapsuleHeight * .55f));
            return true;
        }
        if (foe.Encounter is not null && _seen.Add(foe.Row.Id)) Capture(foe.Row.Id);
        if (_firing.TryGetValue(foe.Id, out var f))
        {
            if (_rig.HitsLanded > f.Hits) _firing[foe.Id] = (_t, _rig.HitsLanded);
            else if (_t - f.Since > 4) { _ignore[foe.Id] = _t + 12; _firing.Remove(foe.Id); return false; }
        }
        else _firing[foe.Id] = (_t, _rig.HitsLanded);
        float d = foe.GlobalPosition.DistanceTo(here);
        _body.AimAt(foe.GlobalPosition + Vector3.Up * (foe.Row.CapsuleHeight * .55f));
        bool tell = foe.CurrentState is "Tell" or "Fire" or "DashTell" or "Dash", melee = foe.Brain.CurrentAttack.IsMelee;
        if (tell && _t > _dodgeUntil + .4) { _dodge = -_dodge; _dodgeUntil = _t + 1; }
        int close = Living().Count(e => e.Brain.State != BrainState.Idle && e.GlobalPosition.DistanceTo(here) < 9);
        float forward = tell && melee || close > 2 || foe.Encounter is not null && d < 8 ? -1 : d > 22 && !foe.Row.Attack.IsMelee ? 1 : 0;
        float strafe = tell && !melee || _t < _dodgeUntil || foe.Encounter is not null || close > 1 ? _dodge : 0;
        Steer(ref forward, ref strafe);
        _body.ScriptedInput = new(forward, strafe, tell && foe.Brain.CurrentAttack.GroundOnly);
        int slot = Pick(foe, d);
        var active = _rig.Arsenal.Active; var second = active?.Mode(ModeSlot.Secondary);
        if (_t < _beamUntil) { _rig.ScriptedInput = new(false, true, false); return true; }
        if (_rig.Arsenal.ChargeFraction > 0) { _rig.ScriptedInput = ArsenalInput.None; return true; }
        bool super = active?.Slot == slot && second is not null && (foe.Encounter is not null || foe.Health >= 50) && _t >= _superAt && _rig.Arsenal.CooldownRemaining(ModeSlot.Secondary) <= 0
            && (active.Ammo == AmmoKind.None || _rig.Arsenal.Ammo(active.Ammo) >= Math.Max(second.AmmoCost, 12)) && (second.Archetype != ShotArchetype.Charge || d > 5);
        if (super) { _superAt = _t + 5; if (second!.Archetype == ShotArchetype.Beam) _beamUntil = _t + .7; }
        _rig.ScriptedInput = new(!super, super, false, SelectSlot: slot);
        return true;
    }

    /// <summary>Back off along ground that is there.</summary>
    private void Steer(ref float forward, ref float strafe)
    {
        Vector3 f = (-_body.Camera.GlobalBasis.Z with { Y = 0 }).Normalized(), r = (_body.Camera.GlobalBasis.X with { Y = 0 }).Normalized();
        // Where half a second of its own speed would carry it. Over an edge: back, before anything else.
        Vector3 speed = new(_body.State.Velocity.X, 0, _body.State.Velocity.Z);
        if (speed.Length() > 1 && _body.IsOnFloor() && Drop(_body.GlobalPosition, speed * .45f)) { Vector3 back = -speed.Normalized(); forward = back.Dot(f); strafe = back.Dot(r); return; }
        if (forward == 0 && strafe == 0) return;
        Vector3 wish = (f * forward + r * strafe).Normalized();
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = wish.Rotated(Vector3.Up, (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * Mathf.Pi / 4), next = _body.GlobalPosition + dir * 4, nav = NavQuery.Floor(Map, next);
            if (Math.Abs(nav.Y - _body.GlobalPosition.Y) > 2.5f || new Vector2(nav.X - next.X, nav.Z - next.Z).Length() > 1.5f || Drop(_body.GlobalPosition, dir * 2.2f)) continue;
            forward = dir.Dot(f); strafe = dir.Dot(r); return;
        }
        forward = strafe = 0;
    }

    private int Pick(Enemy e, float d)
    {
        var a = _rig.Arsenal; bool Has(string id, AmmoKind kind, int need = 1) => a.Held.Contains(id) && (kind == AmmoKind.None || a.Ammo(kind) >= need);
        bool big = e.Row.Archetype is EnemyArchetype.Heavy or EnemyArchetype.Brute or EnemyArchetype.Boss;
        if (big && d > 5 && Has("fire-staff", AmmoKind.Mana, 5)) return 4;
        if (d < 3 && Has("axe", AmmoKind.None)) return 9;
        if (d < 2.6f && Has("sword", AmmoKind.None)) return 6;
        if (d > 9 && Has("crossbow", AmmoKind.Arrows)) return 8;
        if (d < 8 && Has("blunderbuss", AmmoKind.Shot, 2)) return 2;
        if (Has("bow", AmmoKind.Arrows)) return 3;
        if (Has("frost-staff", AmmoKind.Mana, 2)) return 5;
        return Has("wand", AmmoKind.None) ? 7 : 1;
    }

    private void Walk(Vector3 to)
    {
        _rig.ScriptedInput = ArsenalInput.None;
        Vector3 here = _body.GlobalPosition;
        if (here.DistanceTo(_anchor) > 1.2f) { _anchor = here; _anchorAt = _t; }
        if (_t - _anchorAt > 1.6)
        {
            _anchorAt = _t; _sideUntil = _t + .45; _side = -_side; _path = []; _stuck++;
            if (_stuck % 5 == 1) GD.Print($"[chapter-qa] {_t:F0} s stuck at {Where()} going to {_game.Coords!.ToWorld(to)}");
        }
        // Across a lake the way over its bed is the way; out of a canal, whose bed leads nowhere, it is the nearest bank.
        if ((_body.Swimming || _t < _landUntil) && (_bank is not null || !NavQuery.Joined(here, to)))
        {
            _path = [];
            if (_bank is null || _t > _bankUntil) { _bank = Bank(here, to); _bankUntil = _t + 7; }
            _body.AimAt((_bank ?? to) with { Y = _body.Camera.GlobalPosition.Y }); _body.ScriptedInput = new(1, 0, true);
            if (_body.Swimming) _landUntil = _t + .6; else if (_t > _landUntil - .1) _bank = null;
            return;
        }
        _bank = null;
        if (_t < _sideUntil) { _body.AimAt(to with { Y = _body.Camera.GlobalPosition.Y }); _body.ScriptedInput = new(.5f, _side, true); return; }
        if (_path.Length == 0 || _t - _lastPath > 3 || _target.DistanceTo(to) > 4)
        {
            if (_path.Length == 0 || _t - _lastPath > .8) { _path = _game.Route(NavQuery.Floor(Map, here), NavQuery.Floor(Map, to)); _corner = 0; _lastPath = _t; _target = to; }
        }
        // On a plank it takes its corners exactly and slowly, as anybody would with a drop on both sides.
        bool narrow = _body.IsOnFloor() && Enumerable.Range(0, 8).Any(i => Drop(here, Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Tau / 8) * 1.3f));
        // And the foot of a ramp exactly: a yard beside it is under it.
        if (_corner + 1 < _path.Length && Math.Abs(_path[_corner + 1].Y - _path[_corner].Y) > 1.2f && new Vector2(_path[_corner].X - here.X, _path[_corner].Z - here.Z).Length() < 4) narrow = _body.IsOnFloor();
        while (_corner < _path.Length && new Vector2(_path[_corner].X - here.X, _path[_corner].Z - here.Z).Length() < (narrow ? .5f : 1.2f)) _corner++;
        Vector3 next = _corner < _path.Length ? _path[_corner] : to;
        if (_corner >= _path.Length && new Vector2(to.X - here.X, to.Z - here.Z).Length() < 1) { Still(); return; }
        // Under water the way is followed where it lies, along the bed and under docks, and up again with the shore.
        if (_body.Swimming) { _body.AimAt(next + Vector3.Up * (_body.Tuning.EyeHeight + .4f)); _body.ScriptedInput = new(1, 0, false); return; }
        _body.AimAt(new Vector3(next.X, _body.Camera.GlobalPosition.Y, next.Z));
        if (narrow)
        {
            var speed = new Vector3(_body.State.Velocity.X, 0, _body.State.Velocity.Z); Vector3 toward = (next - here) with { Y = 0 };
            float near = toward.Length(), limit = Mathf.Clamp(near * 2.2f, 2.5f, 7f);
            bool astray = speed.Length() > 1.5f && speed.Normalized().Dot(toward.Normalized()) < .8f;
            if (speed.Length() > limit || astray) { _body.ScriptedInput = new(astray && speed.Length() < limit ? 1 : 0, 0, false); return; }
        }
        _body.ScriptedInput = new(1, 0, _body.Swimming || next.Y - here.Y > .6f && new Vector2(next.X - here.X, next.Z - here.Z).Length() < 3);
    }

    private Vector3? _bank; private double _bankUntil, _landUntil; private readonly List<Vector3> _tried = [];
    private Vector3? Bank(Vector3 here, Vector3 to)
    {
        if (_bank is { } failed) _tried.Add(failed);
        if (_tried.Count > 12) _tried.Clear();
        return _body.Water?.Invoke(here) is { } surface ? NavQuery.Shore(here, surface, to, _tried) : null;
    }

    /// <summary>One step that way there is air, and nothing under it for two yards and a half.</summary>
    private bool Drop(Vector3 here, Vector3 step)
    {
        var space = _body.GetWorld3D().DirectSpaceState; Vector3 middle = here + Vector3.Up;
        bool Hits(Vector3 from, Vector3 to) => space.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, _body.CollisionMask, [_body.GetRid()])).Count > 0;
        return !Hits(middle, middle + step) && !Hits(middle + step, middle + step + Vector3.Down * 3.5f);
    }

    private void Finish(bool won)
    {
        _done = true; Still();
        var board = _game.Board!; var sorted = _frames.Order().ToArray(); double P(double q) => sorted.Length == 0 ? 0 : Math.Round(sorted[(int)((sorted.Length - 1) * q)], 2);
        var report = new JsonObject
        {
            ["waitForMelee"] = _waitForMelee,
            ["meleeSwings"] = _meleeSwings, ["bearsAwake"] = new JsonArray(_bearsAwake.Order().Select(i => (JsonNode?)i).ToArray()),
            ["casterShotsByEntry"] = new JsonObject(_casterShots.Select(p => KeyValuePair.Create(p.Key.ToString(), (JsonNode?)p.Value))),
            ["profile"] = "_work/qa-profiles", ["speedBoostPercent"] = 25, ["savedChapter"] = _game.Saved?.Chapter,
            ["chapter"] = _game.Chapter!.Id, ["won"] = won, ["seconds"] = Math.Round(_t), ["deaths"] = _deaths, ["kills"] = _game.Run!.Kills, ["damage"] = _game.PlayerDamageTaken, ["battleCalls"] = _game.BattleCallCount, ["peakAwake"] = _peak, ["stuck"] = _stuck,
            ["objectives"] = new JsonArray(board.All.Select(o => (JsonNode)new JsonObject { ["id"] = o.Id, ["done"] = board.Done(o.Id), ["progress"] = $"{board.Progress(o)}/{o.Count}" }).ToArray()),
            ["order"] = new JsonArray(_log.Select(x => (JsonNode)x).ToArray()), ["deathsTo"] = new JsonObject(_deathsTo.Select(k => KeyValuePair.Create(k.Key, (JsonNode?)k.Value))),
            ["frameMs"] = new JsonObject { ["median"] = P(.5), ["p99"] = P(.99), ["max"] = P(1), ["over25ms"] = _slow.Count, ["slow"] = new JsonArray(_slow.Take(40).Select(x => (JsonNode)x).ToArray()) }, ["display"] = DisplayServer.GetName(), ["seed"] = _game.Run.Seed, ["build"] = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId.ToString(),
            ["input"] = "injected application input; the bot aims perfectly and never uses cover",
        };
        File.WriteAllText(Path.Combine(_root, "chapter.json"), report.ToJsonString(new() { WriteIndented = true }));
        GD.Print($"[chapter-qa] {(won ? "WON" : "NOT WON")} {_game.Chapter.Id} in {_t:F0} s, {_deaths} deaths, {_game.Run.Kills} kills, {board.Finished}/{board.All.Count} objectives, peak {_peak} awake; {_root}");
        GetTree().Quit(won ? 0 : 1);
    }
}
