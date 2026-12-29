using Arpg.Client.World;
using Fps.Client.Hud;
using Fps.Client.World;
using Fps.Core.Campaign;
using Fps.Core.Encounters;
using Fps.Core.Loot;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client;

/// <summary>DEC-106/108: what a campaign chapter asks for, what it pays, and how one leads to the next.</summary>
public partial class FpsGame
{
    private ObjectiveBoard? _board;
    private ObjectiveBoard.Snapshot? _boardSaved;
    private CampaignSave? _save;
    /// <summary>The save the reloaded scene goes on with; null starts the campaign afresh.</summary>
    private static CampaignSave? _carried;
    private bool _chapterWon, _chapterOver;
    private float _wonFor;

    public ObjectiveBoard? Board => _board;
    public CampaignDefinition? Campaign => _campaign;
    public CampaignSave? Saved => _save;
    private string SavePath => Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "_work", _fixture ? "qa-profiles" : "profiles", "campaign-alliance.json");

    /// <summary>What the title offers to continue.</summary>
    public CampaignSave? ReadSave() => File.Exists(SavePath) ? CampaignSave.Read(File.ReadAllText(SavePath)) : null;

    public void BeginCampaign()
    {
        // A new start never throws the old one away.
        if (File.Exists(SavePath)) File.Copy(SavePath, Path.ChangeExtension(SavePath, ".previous.json"), true);
        OpenChapter(new CampaignSave { Campaign = _campaign!.Id, Seed = (ulong)DateTime.UtcNow.Ticks, Chapter = _campaign.Chapters[0].Id, Entries = new() { [_campaign.Chapters[0].Id] = StartingKit() } });
    }
    public void ContinueCampaign() { if (ReadSave() is { } save) OpenChapter(save); }
    public void ReplayChapter(string id)
    {
        if (ReadSave() is not { } save || !save.Unlocked(id)) return;
        File.Copy(SavePath, Path.ChangeExtension(SavePath, ".previous.json"), true); // the place in the later chapter is kept beside it
        OpenChapter(save.Replay(id));
    }

    private Loadout StartingKit()
    {
        var fresh = new Arsenal(_table!);
        new RunState(1, _table!).EquipStartingLoadout(fresh);
        return Loadout.From(fresh.Save(), 100, 0, default);
    }

    private void OpenChapter(CampaignSave save)
    {
        _carried = save; _nextChapter = save.Chapter; _enterAtOnce = true;
        GetTree().Paused = false; GetTree().ReloadCurrentScene();
    }

    /// <summary>The chapter's stage. What this run already killed is not put back.</summary>
    private EpisodeStage ZoneStage(string repo)
    {
        _board = new ObjectiveBoard(_episode!.Objectives);
        _save = _carried is { } carried && carried.Chapter == _chapter!.Id ? carried
            : new CampaignSave { Campaign = _campaign!.Id, Seed = _run!.Seed, Chapter = _chapter!.Id, Entries = new() { [_chapter.Id] = DebugKit() } };
        _carried = null;
        _freshChapter = _save.Place is null;
        if (_save.Place is { } place) { _run!.Restore(place.Run); _board.Restore(place.Board); }
        _roster = new Fps.Core.Enemies.EnemyRoster { SchemaVersion = _roster!.SchemaVersion, Rows = _roster.Rows.Select(r => r with { DetectionRange = _campaign!.SightYards }).ToArray() };
        return new EpisodeStage(_episode, _roster, _coords!, repo, $"vmangos/{_chapter!.Snapshot}", $"campaign/{_chapter.Id}-spawns.json")
        { PopulateYards = 130, PopulateAtOnce = 5, Gone = guid => _run!.WasKilled($"spawn:{guid}") };
    }

    /// <summary>A chapter opened by name (a fixture, --chapter=) gets what a player would have collected on the way.</summary>
    private Loadout DebugKit()
    {
        var arsenal = new Arsenal(_table!);
        _run!.EquipStartingLoadout(arsenal);
        string repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
        foreach (Chapter earlier in _campaign!.Chapters.TakeWhile(c => c.Id != _chapter!.Id))
            foreach (string reward in Fps.Core.Episode.Episode.Load(File.ReadAllText(Path.Combine(repo, "data", "episodes", earlier.Level + ".json"))).Rewards.Values)
            {
                string[] part = reward.Split(':');
                if (part.Length == 1) arsenal.Give(part[0]); else arsenal.Upgrade(part[0], int.Parse(part[1]));
            }
        return Loadout.From(arsenal.Save(), 100, _chapter!.Id == _campaign.Chapters[0].Id ? 0 : 50, default);
    }

    private void ResumeSaved()
    {
        Loadout kit = _save!.Place?.Kit ?? _save.Entries[_save.Chapter];
        _rig!.Arsenal.Restore(kit.Arsenal());
        _vitals.ResetToCheckpoint(RoadSave.Health(kit.Health), kit.Armor, kit.Tier);
        if (_save.Place is not { } place) { _boardSaved = _board!.Save(); return; }
        EpisodeSeconds = (float)place.Seconds;
        _body!.Place(_coords!.FromWorld(place.Feet[0], place.Feet[1], place.Feet[2]) + Vector3.Up * .1f, place.Yaw, place.Pitch);
        _checkpointsTaken.UnionWith(place.Rooms);
        foreach (string id in place.Switches) _stage!.ActivateSwitch(id);
        foreach (var rule in _episode!.Rooms.SelectMany(r => r.Doors).Where(d => d.Opens == "defeat" && _run!.Defeated(d.Encounter!)))
            if (_stage!.Doors.TryGetValue(rule.Guid, out var gate)) { gate.Locked = false; gate.OpenDoor(); }
        foreach (Pickup p in Pickups.ToArray()) { _pickupRoot!.RemoveChild(p); p.QueueFree(); }
        _secretPickups.Clear();
        foreach (SavedItem item in place.Floor)
        {
            if (DefinitionOf(item.Id) is not { } def) continue;
            var p = SpawnPickup(def, _coords.FromWorld(item.At[0], item.At[1], item.At[2]), def.Kind == PickupKind.Weapon);
            if (item.Secret is not null) _secretPickups[p] = item.Secret;
        }
        GD.Print($"[campaign] {_save.Chapter} resumed: {_board!.Finished} objectives done, {_run!.Kills} kills, {place.Floor.Length} things on the floor");
    }

    private PickupDefinition? DefinitionOf(string id)
    {
        if (_pickups!.Find(id) is { } known) return known;
        foreach (var w in _table!.Weapons) foreach (var u in w.Upgrades) if (PickupTable.Upgrade(w, u) is { } def && def.Id == id) return def;
        return null;
    }

    private void WriteSave()
    {
        if (_save is null || _checkpoint is not { } cp || _worldState is not { } world || _boardSaved is null) return;
        Vector3 feet = _coords!.ToWorld(cp.Feet);
        _save = _save with
        {
            Place = new SavedPlace
            {
                Feet = [feet.X, feet.Y, feet.Z], Yaw = cp.Yaw, Pitch = world.Pitch, Kit = Loadout.From(cp.Arsenal, cp.Health, cp.Armor, cp.Tier), Run = world.Run, Board = _boardSaved,
                Switches = world.Switches, Rooms = world.Rooms, Seconds = EpisodeSeconds,
                Floor = world.Floor.Select(f => { Vector3 at = _coords.ToWorld(f.Position); return new SavedItem(f.Def.Id, [at.X, at.Y, at.Z], f.Secret); }).ToArray(),
            },
        };
        Store(_save);
    }
    private void Store(CampaignSave save)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            // Written beside and moved over, so a crash halfway never costs the player the last good save.
            File.WriteAllText(SavePath + ".new", save.ToJson());
            File.Move(SavePath + ".new", SavePath, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Message("Your progress could not be saved to disk.", HudMessages.Error); GD.PushWarning(ex.Message); }
    }

    // ── objectives ───────────────────────────────────────────────────────────

    /// <summary>What a boss or an objective pays: a weapon, or the later weapon for a slot ("bow:2824").</summary>
    private void Reward(string source, Vector3 at)
    {
        if (!_episode!.Rewards.TryGetValue(source, out string? reward)) return;
        string[] part = reward.Split(':');
        var weapon = _table!.Find(part[0])!;
        PickupDefinition def = part.Length == 1 ? _pickups!.Weapon(part[0]) : PickupTable.Upgrade(weapon, weapon.Upgrades.Single(u => u.ItemEntry == int.Parse(part[1])));
        SpawnPickup(def, OnFloor(at), ceremony: true);
        GD.Print($"[campaign] {source} pays {reward}");
    }

    private void ObjectiveDone(Objective won)
    {
        _audio?.Cue("shop-open");
        int left = _board!.All.Count - _board.Finished;
        Message(_board.Complete ? $"{_chapter!.Name} is yours." : left == 1 ? $"{won.Text}: done. {_board.All.First(o => !_board.Done(o.Id)).Text}" : $"{won.Text}: done.", HudMessages.Pickup);
        GD.Print($"[campaign] objective {won.Id} done at {EpisodeSeconds:F0} s, {left} left");
        if (_board.Complete) { _chapterWon = true; _wonFor = 0; }
    }

    private void ExplainObjective(Encounter encounter)
    {
        var due = _board!.For(encounter.Key)!.After.Where(id => !_board.Done(id)).Select(id => _board.All.First(o => o.Id == id).Text);
        Message($"{encounter.Name} will not face you yet. {string.Join(". ", due.Take(2))}.", HudMessages.Info);
    }

    private readonly Dictionary<string, (Vector3[] Path, ulong At)> _ways = [];
    private void ShowObjectives(Vector3 from)
    {
        _objective!.Show();
        var lines = new List<string> { $"{_chapter!.Name}   {_board!.Finished} / {_board.All.Count}" };
        // One way is looked up in a tick, the one asked for longest ago: the guide may lag a step, the frame may not.
        var open = _board.All.Where(_board.Open).ToArray();
        string? asked = open.MinBy(o => _ways.TryGetValue(o.Id, out var w) ? w.At : 0)?.Id;
        foreach (Objective o in open)
        {
            Vector3 to = ObjectivePlace(o, from), ahead = to; float far = from.DistanceTo(to);
            // A straight bearing out of doors; the path itself once it is close or underground.
            bool guided = _chapter.Map != 0 || far < 180;
            // In water whose bed leads nowhere (a canal) the way begins at the nearest place to climb out.
            guided |= _body!.Swimming;
            Vector3 foot = o.Id == asked && _body.Swimming && !NavQuery.Joined(from, to) && _liquids!.WaterOver(_body.GlobalPosition) is { } surface && NavQuery.Shore(from, surface, to) is { } shore ? shore : from;
            if (o.Id == asked) _ways[o.Id] = (foot != from ? [from, ..Route(foot, to)] : guided ? Route(from, to) : [], Time.GetTicksMsec());
            Vector3[]? path = guided && _ways.TryGetValue(o.Id, out var way) ? way.Path : null;
            if (path is { Length: > 1 } && path[^1].DistanceTo(to) < 8)
            {
                // The way may be a second old: go on from the piece of it the player stands on.
                int on = 0; float least = float.MaxValue;
                for (int i = 0; i + 1 < path.Length; i++) { float d = Geometry3D.GetClosestPointToSegment(from, path[i], path[i + 1]).DistanceSquaredTo(from); if (d < least) { least = d; on = i; } }
                ahead = path.Skip(on + 1).FirstOrDefault(p => p.DistanceTo(from) > 5, to);
                far = from.DistanceTo(path[on + 1]); for (int i = on + 2; i < path.Length; i++) far += path[i - 1].DistanceTo(path[i]);
            }
            Vector3 local = _body!.Camera.GlobalBasis.Inverse() * (ahead - from);
            string turn = local.Z > Math.Abs(local.X) ? "behind you" : Math.Abs(local.X) < -local.Z * .38 ? "ahead" : local.X < 0 ? "left" : "right";
            string count = o.Kind == ObjectiveKind.Kill ? $"   {_board.Progress(o)} / {o.Count}" : "";
            lines.Add($"{o.Text}{count}   {turn}, {far:F0} yd");
            if (path is not null && Barrier(path, to) is { } bar && !lines.Contains(bar.Text)) lines.Add(bar.Text);
        }
        if (_board.All.FirstOrDefault(o => !_board.Done(o.Id) && !_board.Open(o)) is { } later && _board.All.Count(_board.Open) > 1) lines.Add($"Then: {later.Text}");
        if (_board.Complete) lines.Add(_chapterOver ? "" : "Take what is left here; the road is open");
        var screen = GetViewport().GetVisibleRect().Size;
        _objective.Size = new Vector2(screen.X * .43f, 30 + lines.Count * 34);
        _objective.Text = string.Join('\n', lines);
    }

    private string KeyName(string key) => _pickups!.All.FirstOrDefault(p => p.KeyId == key)?.Label ?? key;

    /// <summary>The way stops at a door some machine opens: what to do about it, and where. The Defias cannon and its powder.</summary>
    internal (string Text, Vector3 At, string? Use)? Barrier(Vector3[] path, Vector3 to)
    {
        // Zone navigation runs through its doors (DEC-107), so the first shut one on the way is found by where it stands.
        if (path.Length < 2) return null;
        foreach (var rule in _episode!.Rooms.SelectMany(r => r.Doors).Where(d => d.Opens == "switch" && d.Switch is not null))
        {
            if (!_stage!.Doors.TryGetValue(rule.Guid, out var door) || door.Open || !path.Zip(path.Skip(1)).Any(s => Geometry3D.GetClosestPointToSegment(door.GlobalPosition, s.First, s.Second).DistanceTo(door.GlobalPosition) < 4) || !_stage.Switches.TryGetValue(rule.Switch!, out var machine)) continue;
            string? key = _episode.Rooms.SelectMany(r => r.Switches).First(s => s.Id == rule.Switch).Key;
            if (key is null || _run!.HasKey(key)) return ($"Fire the {machine.DisplayName} at the {door.DisplayName} (E)", machine.GlobalPosition, rule.Switch);
            var powder = Pickups.FirstOrDefault(p => !p.Collected && p.Definition.KeyId == key);
            return ($"The {door.DisplayName} is shut. Find {KeyName(key)}", powder?.GlobalPosition ?? machine.GlobalPosition, null);
        }
        return null;
    }

    /// <summary>Where an objective is now: a boss in person, or the nearest of the creatures it counts.</summary>
    internal Vector3 ObjectivePlace(Objective o, Vector3 from)
    {
        if (o.Encounter is not null && BossFor(o.Encounter) is { } boss && GodotObject.IsInstanceValid(boss)) return boss.GlobalPosition;
        if (o.Kind == ObjectiveKind.Kill && _stage!.Nearest(o.Entries, from, guid => _run!.WasKilled($"spawn:{guid}"), _stage.WorldToRegion(o.At), o.Within) is { } near) return near;
        return _stage!.WorldToRegion(o.At);
    }

    // ── the end of a chapter ─────────────────────────────────────────────────

    private void TickChapter(float dt)
    {
        if (_board is null || _chapterOver || _dead) return;
        if (_board.Reached(o => _stage!.WorldToRegion(o.At).DistanceTo(_body!.GlobalPosition)) is { } there) { Reward(there.Id, _body!.GlobalPosition); ObjectiveDone(there); RequestCheckpoint(); }
        if (_checkpoint is { } last && RoadSave.Due(last.Feet.DistanceTo(_body!.GlobalPosition), _checkpointPending)) RequestCheckpoint();
        TickEdge(dt);
        if (!_chapterWon) return;
        _wonFor += dt;
        // Time to pick up what the last boss left; a player who leaves it is taken on anyway.
        bool paid = !Pickups.Any(p => !p.Collected && p.Ceremony && p.GlobalPosition.DistanceTo(_body!.GlobalPosition) < 60);
        if (_wonFor > (paid ? 3.5f : 25f)) EndChapter();
    }

    private void EndChapter()
    {
        _chapterOver = true;
        var kit = Loadout.From(_rig!.Arsenal.Save(), _vitals.Health, _vitals.Armor, _vitals.Tier);
        int stood = _episode!.Rooms.Sum(r => r.Spawns.Length) + _episode.Rooms.Count(r => r.Encounter is not null);
        EpisodeTally = $"KILLS  {_run!.Kills} / {stood}\n\nTIME  {TimeSpan.FromSeconds(EpisodeSeconds):mm\\:ss}";
        _save = _save!.Advance(_campaign!, kit, _run.Kills, EpisodeSeconds);
        Store(_save);
        GD.Print($"[campaign] {_chapter!.Id} won in {EpisodeSeconds:F0} s with {_run.Kills} kills; next {_save.Chapter}");
        _body!.InputEnabled = false; _rig.Scripted = true; _rig.ScriptedInput = ArsenalInput.None;
        if (_chapter.Outro is { } film) { PlayFilm(film, ShowChapterEnd); return; }
        ShowChapterEnd();
    }

    private void ShowChapterEnd()
    {
        EpisodeFinished = true;
        if (IsFixture) return;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GetTree().Paused = true;
        _shell?.Show("chapter-end");
    }
    public string? NextChapterName => _save is { Finished: false } s ? _campaign?.Find(s.Chapter)?.Name : null;
    public void GoOn() => OpenChapter(_save!);

    private float _edgeQuiet;
    private void TickEdge(float dt)
    {
        _edgeQuiet -= dt;
        if (_edgeQuiet > 0) return;
        Rect2 area = PlayArea(_chapter!); Vector3 at = _body!.GlobalPosition;
        float left = Math.Min(Math.Min(at.X - area.Position.X, area.End.X - at.X), Math.Min(at.Z - area.Position.Y, area.End.Y - at.Z));
        if (left > 1.4f) return;
        _edgeQuiet = 6;
        Message("Your fight is behind you.", HudMessages.Info);
    }
}
