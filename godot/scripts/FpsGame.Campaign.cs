using Fps.Core.Campaign;
using Fps.Client.Enemies;
using Fps.Client.Hud;
using Fps.Client.World;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Loot;
using Fps.Core.Run;
using Godot;

namespace Fps.Client;

public partial class FpsGame
{
    // ENC-08 / DEC-087. No save files. Checkpoint boundaries exclude live encounters.
    private sealed record ActorState(Enemy Actor, EnemyRow Row, int Guid, int Seed, Vector3 Home,
        float Yaw, Vector3 Position, Enemy.Memory Memory);
    private sealed record FloorItem(PickupDefinition Def, Vector3 Position, bool Ceremony, string? Secret);
    private sealed record Gate(Door Door, bool Open, bool Locked);
    private sealed record WorldState(RunState.Snapshot Run, float Pitch, ActorState[] Actors,
        FloorItem[] Floor, Gate[] Doors, string[] Switches, string[] Released, string[] Rooms, int[] Materialized);
    private WorldState? _worldState;
    private bool _checkpointPending;
    private float _stableFooting;
    private Vector3? _checkpointOrigin;
    private void RequestCheckpoint()
    {
        if (!_checkpointPending) { _calm.Reset(); _calmLook = 0; }
        _checkpointPending = true;
        _checkpointOrigin = _body!.GlobalPosition;
    }
    // A boss can die just as the player steps off a bridge. Never promote a
    // transient ledge contact or the floor beneath the lava to a checkpoint.
    private bool SupportedCheckpoint()
    {
        if (!_body!.IsOnFloor() || _submerged || _liquids?.InLava(_body.GlobalPosition) == true)
        {
            _stableFooting = 0;
            return false;
        }
        _stableFooting += Fps.Core.Tick.Seconds;
        if (_stableFooting < .3f) return false;
        return true;
    }
    // DEC-099. Asked only while a save is waiting. Four looks a second are plenty and cost at most one ray per awake enemy.
    private readonly CheckpointCalm _calm = new();
    private float _calmLook;
    private bool _threatened = true;
    private bool Calm()
    {
        _calmLook -= Fps.Core.Tick.Seconds;
        if (_calmLook <= 0)
        {
            _calmLook = .25f;
            Vector3 me = _body!.GlobalPosition;
            _threatened = Combatants().Any(e => GodotObject.IsInstanceValid(e) && !e.Dead && !e.ActivationHeld && e.Awake
                && e.GlobalPosition.DistanceTo(me) is var d && d <= CheckpointCalm.SightYards
                && CheckpointCalm.Threatens(true, d, e.GlobalPosition.Y - me.Y, e.CanSee(_body)));
        }
        _calm.Tick(_threatened, Fps.Core.Tick.Seconds);
        return _calm.Settled;
    }
    private float _campaignClock;
    private readonly List<Enemy> _nearby = new();
    private IReadOnlyList<Enemy> Combatants() => _stage == null ? _enemies : _nearby;
    private Label? _objective;
    private bool HasStaff => _rig!.Arsenal.Held.Any(id => _table!.Find(id)?.Family == "staff");
    private bool ReadyFor(Encounter e) => _board is not null ? _board.Ready(e.Key) : TombReady(e.Key) && (e.Key != "magmus" || (_stage!.ActivatedSwitches.Contains("brazier-east") && _stage.ActivatedSwitches.Contains("brazier-west"))) && e.Unlocked(_run!.Defeated, _encounters.Keys, !e.RequiresStaff || HasStaff);
    private ulong _nextLockMessage;
    private void ExplainLock(Encounter encounter)
    {
        ulong now = Time.GetTicksMsec();
        if (now < _nextLockMessage) return;
        _nextLockMessage = now + 1500;
        string? prerequisite = encounter.ActivateAfterEncounter;
        if (_board is not null) { ExplainObjective(encounter); return; }
        string hint = encounter.RequiresAll ? "Defeat every other boss first" :
            prerequisite != null && !_run!.Defeated(prerequisite) ? $"Defeat {_encounters[prerequisite].Name} first" :
            encounter.RequiresStaff && !HasStaff ? "Claim the staff from Gerstahn" :
            _tomb.Contains(encounter.Key) ? "The Seven fight one at a time" : "Light both Lyceum braziers";
        Message(hint, HudMessages.Info);
    }

    private bool SafeCheckpoint() => !_dead && !EpisodeFinished && SupportedCheckpoint()
        && _ring?.State is not (RingState.Waves or RingState.Champion)
        && !_arenas.Any(a => GodotObject.IsInstanceValid(a.boss) && a.boss.Encounter is { Dead: false } e && (e.Woke
            || _board is not null && a.boss.GlobalPosition.DistanceTo(_body!.GlobalPosition) < RoadSave.BossYards));

    internal void SaveCheckpoint()
    {
        if (_body is null || _rig is null || _run is null || _dead) return;
        _checkpointOrigin = null;
        _checkpointPending = false;
        _checkpoint = new(_body.GlobalPosition, _body.Yaw, _rig.Arsenal.Save(), _vitals.Health, _vitals.Armor, _vitals.Tier);
        _worldState = new(_run.Save(), _body.Pitch,
            _enemies.Where(e => GodotObject.IsInstanceValid(e) && !e.Dead && !e.IsQueuedForDeletion())
                .Select(e => new ActorState(e, e.Row, e.SourceGuid, e.SourceSeed, e.SpawnPoint, e.SpawnYaw,
                    e.GlobalPosition, e.Remember())).ToArray(),
            Pickups.Where(p => !p.Collected && !p.IsQueuedForDeletion()).Select(p =>
                new FloorItem(p.Definition,p.GlobalPosition,p.Ceremony,_secretPickups.GetValueOrDefault(p))).ToArray(),
            _stage?.Doors.Values.Concat(_stage.Switches.Values).Select(d => new Gate(d, d.Open, d.Locked)).ToArray() ?? [],
            _stage?.ActivatedSwitches.ToArray() ?? [], _stage?.Released ?? [], _checkpointsTaken.ToArray(),
            _stage?.SourceEnemies.Keys.ToArray() ?? []);
        if (_board is not null) { _boardSaved = _board.Save(); WriteSave(); }
    }

    private void RestoreCheckpoint()
    {
        if (_checkpoint is not {} cp || _worldState is not {} world || _body is null || _rig is null) return;
        _run!.Restore(world.Run);
        if (_board is not null && _boardSaved is not null) _board.Restore(_boardSaved);
        _rig.Arsenal.Restore(cp.Arsenal);
        _vitals.ResetToCheckpoint(_board is null ? cp.Health : RoadSave.Health(cp.Health), cp.Armor, cp.Tier);
        _body.Place(cp.Feet, cp.Yaw, world.Pitch);
        _body.InputEnabled = true;
        _stableFooting = 0;
        _checkpointOrigin = null;
        _submerged = false;
        _lavaContact.Step(false,0);
        _dead = _checkpointPending = false;
        _checkpointsTaken.Clear();
        _checkpointsTaken.UnionWith(world.Rooms);
        foreach (Node fx in _fxRoot!.GetChildren()) { _fxRoot.RemoveChild(fx); fx.QueueFree(); }
        foreach (Pickup p in Pickups.ToArray()) { _pickupRoot!.RemoveChild(p); p.QueueFree(); }
        _secretPickups.Clear();
        foreach (var item in world.Floor)
        {
            var p = SpawnPickup(item.Def, item.Position, item.Ceremony);
            if (item.Secret != null) _secretPickups[p] = item.Secret;
        }

        if (_stage != null)
        {
            if (!_run.Defeated("ring-of-law")) ResetRing();
            _stage.ActivatedSwitches.Clear();
            _stage.ActivatedSwitches.UnionWith(world.Switches);
            foreach (string id in _stage.Released.Except(world.Released)) _stage.RestoreCloset(id);
            foreach (int guid in _stage.SourceEnemies.Keys.Except(world.Materialized).ToArray()) _stage.SourceEnemies.Remove(guid);
            foreach (var gate in world.Doors) gate.Door.Restore(gate.Open, gate.Locked);
        }
        _arenasLocked.Clear();
        HideBossBars();
        _tombRest = TombRestSeconds;
        var keep = world.Actors.Select(s => s.Actor).Where(GodotObject.IsInstanceValid).Where(e => !e.Dead).ToHashSet();
        foreach (var enemy in _enemies.Where(e => !keep.Contains(e)).ToArray()) RemoveEnemy(enemy);
        _arenas.RemoveAll(a => !keep.Contains(a.boss));
        for (int i = 0; i < world.Actors.Length; i++)
        {
            var s = world.Actors[i];
            var enemy = s.Actor;
            if (!keep.Contains(enemy))
            {
                if (s.Row.Archetype == EnemyArchetype.Boss)
                {
                    var encounter = _encounters[s.Row.Id];
                    var room = _episode!.Rooms.Single(r => r.Encounter == encounter.Key);
                    SpawnBoss(encounter, room, s.Home, s.Yaw, room.EncounterGuid != 0 ? _stage!.Spawn(room.EncounterGuid) : _stage!.SpawnOfEntry(encounter.PrimaryEntry));
                    enemy = _boss!;
                }
                else
                {
                    enemy = SpawnEnemyAt(s.Row, s.Home, s.Yaw, s.Seed);
                    if (s.Guid != 0) _stage!.TrackSource(s.Guid, enemy);
                }
                world.Actors[i] = s with { Actor = enemy };
            }
            enemy.Rewind(s.Position, s.Memory);
        }
        _campaignClock = 0;
        Message("Checkpoint", HudMessages.Info);
    }

    private void TickCampaign(float dt)
    {
        if ((_campaignClock -= dt) > 0 || EpisodeFinished) return;
        _campaignClock = .25f;
        var from = _body!.GlobalPosition;
        if (!_duelFixture) _stage!.Populate(from, SpawnEnemyAt);
        if (_doorways?.Refresh(_run!.HasKey) == true) _doorsChanged = true;
        if (_chest is not null) _chest.Visible = _run!.Defeated(_chestOwner);
        if (_actionMusic != null) _actionMusic.RequestedSection = MusicSectionAt(from);
        _nearby.Clear();
        foreach (var enemy in _enemies)
        {
            if (!GodotObject.IsInstanceValid(enemy) || enemy.Dead) continue;
            bool nearby = enemy.GlobalPosition.DistanceSquaredTo(from) < (_board is null ? 105 * 105 : 125 * 125);
            if (nearby) _nearby.Add(enemy);
            if (enemy.Visible != nearby)
            {
                enemy.Visible = nearby;
                enemy.ProcessMode = nearby ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            }
        }
        if (_ui?.Font("friz") is not {} font || _statusBar is null) return;
        if (_objective == null)
        {
            _objective = new Label { HorizontalAlignment = HorizontalAlignment.Right,
                MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1,.84f,.47f) };
            _objective.AddThemeFontOverride("font",font);
            _objective.AddThemeConstantOverride("outline_size",_board is null ? 5 : 8);
            if (_board is not null) _objective.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .92f)); // read against a noon sky, not a cellar
            _statusBar.GetParent().AddChild(_objective);
        }
        var screen = GetViewport().GetVisibleRect().Size;
        _objective.AddThemeFontSizeOverride("font_size", (int)Math.Clamp(screen.Y*.021,14,32));
        _objective.Position = new Vector2(screen.X * .55f, screen.Y * .026f);
        _objective.Size = new Vector2(screen.X * .43f, 70);
        if (_board is not null) { ShowObjectives(from); return; }
        var next = _episode!.Rooms.FirstOrDefault(r => r.Encounter != null && !_run!.Defeated(r.Encounter));
        if (next == null) { _objective.Hide(); return; }
        string key = next.Encounter!;
        string title = _encounters[key].Name;
        Vector3 to = _stage!.WorldToRegion(next.Waypoint);
        if (BossFor(key) is {} boss && GodotObject.IsInstanceValid(boss)) to = boss.GlobalPosition;
        if (key == "roccor" && !HasStaff && Pickups.FirstOrDefault(p => !p.Collected && p.Definition.WeaponId is "fire-staff" or "frost-staff") is {} staff)
        { to = staff.GlobalPosition; title = "Claim the staff"; }
        if (_ring?.State is RingState.Waves or RingState.Champion) title = "Survive the Ring";
        if (_tomb.Contains(key)) title = $"{title}   {Array.IndexOf(_tomb, key) + 1} / {_tomb.Length}";
        if (Pickups.FirstOrDefault(p => !p.Collected && p.Definition.KeyId == "shadowforge-key" && !_run!.HasKey("shadowforge-key")) is { } dropped)
        { to = dropped.GlobalPosition; title = $"Take the {dropped.Definition.Label}"; }
        if (key == "magmus" && LyceumTarget(from) is {} objective)
        {
            title = objective.action;
            to = objective.at;
        }
        Vector3[] path = GuidedRoute(next, from, to);
        float distance = 0;
        for (int i=1; i<path.Length; i++) distance += path[i-1].DistanceTo(path[i]);
        if (_doorways?.FirstShut(path) is { } shut) { title = $"Unlock the {shut.door.DisplayName}"; distance = shut.distance; to = shut.door.GlobalPosition; }
        Vector3 ahead = path.FirstOrDefault(p => p.DistanceTo(from) > 5, to);
        Vector3 local = _body.Camera.GlobalBasis.Inverse() * (ahead - from);
        string turn = local.Z > Math.Abs(local.X) ? "Turn around" :
            Math.Abs(local.X) < -local.Z * .38 ? "Ahead" : local.X < 0 ? "Left" : "Right";
        _objective.Text = $"{_run!.BossesDefeated} / {_encounters.Count}    {title}\n{turn}   {Math.Max(distance,from.DistanceTo(to)):F0} yd";
    }

    // Both source braziers light with the Flame Keeper's torch. Either order works.
    internal (Vector3 at,string action)? LyceumTarget(Vector3 from)
    {
        if (_stage == null || _run == null) return null;
        if (!_run.HasKey("shadowforge-torch"))
        {
            var dropped = Pickups.Where(p=>!p.Collected && p.Definition.KeyId=="shadowforge-torch")
                .MinBy(p=>from.DistanceSquaredTo(p.GlobalPosition));
            if (dropped != null) return (dropped.GlobalPosition,"Take the Shadowforge Torch");
            var keeper = _enemies.Where(e=>GodotObject.IsInstanceValid(e) && !e.Dead && e.Row.Entry==9956)
                .MinBy(e=>from.DistanceSquaredTo(e.GlobalPosition));
            return (keeper?.GlobalPosition ?? _stage.SpawnPosition(52017),"Find a Flame Keeper");
        }
        var unlit = _stage.Switches.Where(p=>p.Key.StartsWith("brazier-") && !_stage.ActivatedSwitches.Contains(p.Key))
            .OrderBy(p=>from.DistanceSquaredTo(p.Value.GlobalPosition)).ToArray();
        if (unlit.Length==0) return null;
        return (unlit[0].Value.GlobalPosition, $"Light brazier  {3-unlit.Length} / 2    [E]");
    }

    internal Vector3[] GuidedRoute(Fps.Core.Episode.Room room, Vector3 from, Vector3 to)
    {
        // LEVEL-01. Follow the outside of the catwalk bend before descending.
        // Recast's shortest path grazes a hole on the inside corner at running speed.
        if (room.Approach.Length > 1 && _stage != null)
        {
            var points = room.Approach.Select(_stage.WorldToRegion).ToArray();
            int i = Enumerable.Range(0,points.Length).MinBy(j=>from.DistanceSquaredTo(points[j]));
            if (i+1 < points.Length && from.DistanceTo(points[i]) < 6 && to.DistanceTo(points[^1]) < to.DistanceTo(points[0]))
                return [from, ..points.Skip(i+1), ..Route(points[^1],to)];
        }
        return Route(from,to);
    }

    internal Vector3[] Route(Vector3 from,Vector3 to)
    {
        Rid map = GetWorld3D().NavigationMap;
        if (!NavQuery.Ready(map)) return [];
        // LEVEL-01. Long detours through stacked floors can exhaust the default polygon search.
        var path = NavQuery.Path(map, from, to, tireless: true);
        if (path.Length > 0 && path[^1].DistanceTo(to) < 3) return path;
        // A point on the bar can snap to an isolated tabletop. Approach from the adjacent floor.
        var reverse = NavQuery.Path(map, to, from, tireless: true);
        if (reverse.Length == 0 || reverse[^1].DistanceTo(from) >= 3 || reverse[0].DistanceTo(to) >= 3) return path;
        Array.Reverse(reverse);
        return reverse;
    }
}
