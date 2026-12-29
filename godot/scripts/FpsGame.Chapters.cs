using Arpg.Client.World;
using Fps.Client.Hud;
using Fps.Client.World;
using Fps.Core.Campaign;
using Fps.Core.Encounters;
using Fps.Core.Episode;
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
    private bool _chapterOver;
    private (Room Room, Encounter Boss)? _finale;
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
        {
            var level = Episode.Load(File.ReadAllText(Path.Combine(repo, "data", "episodes", earlier.Level + ".json")));
            foreach (string reward in level.FloorWeapons(_pickups!).Concat(level.Rewards.Values))
            {
                string[] part = reward.Split(':');
                if (part.Length == 1) arsenal.Give(part[0]); else arsenal.Upgrade(part[0], int.Parse(part[1]));
            }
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
        var feet = _chapter!.ResumeFeet(place.Feet);
        _body!.Place(_coords!.FromWorld(feet[0], feet[1], feet[2]) + Vector3.Up * .1f, place.Yaw, place.Pitch);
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
        // A save from before DEC-110 can have neither the Abbey bow nor the old vineyard drop.
        foreach (string id in _episode.FloorWeapons(_pickups!))
            if (!_rig.Arsenal.Held.Contains(id) && !place.Floor.Any(i => i.Id == $"weapon-{id}")) _rig.Arsenal.Give(id);
        foreach (var o in _board!.All.Where(o => _board.Done(o.Id) && !place.Board.Done.Contains(o.Id)))
            RewardGoal(o, _body.GlobalPosition);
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

    private void RewardGoal(Objective won, Vector3 at)
    {
        Reward(won.Id, at);
        if (won.Supply is { } id && _pickups!.Find(id) is { } ammo)
            SpawnPickup(ammo, OnFloor(at), ceremony: false);
    }

    private void ObjectiveDone(Objective won)
    {
        _audio?.Cue("shop-open");
        int left = _board!.All.Count - _board.Finished;
        Message(_board.Complete ? $"{_chapter!.Name} is yours." : left == 1 ? $"{won.Text}: done. {_board.All.First(o => !_board.Done(o.Id)).Text}" : $"{won.Text}: done.", HudMessages.Pickup);
        GD.Print($"[campaign] objective {won.Id} done at {EpisodeSeconds:F0} s, {left} left");
        _wonFor = 0;
    }

    private void ExplainObjective(Encounter encounter)
    {
        if (_board!.Current is { } next)
            Message($"First, {next.Text}", HudMessages.Info);
    }

    private Vector3 _guidePoint;
    private Label? _guideText;
    private TextureRect? _guideArrow;

    // DEC-110. Reuse the objective path query, but turn the source arrow with the camera every frame.
    private void SetGuide(Objective o, Vector3 ahead, float yards, string? action)
    {
        _guidePoint = ahead;
        if (DisplayServer.GetName() == "headless") return;
        if (_guideText is null)
        {
            _guideText = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
            _guideText.AddThemeFontOverride("font", _ui!.Font("friz"));
            _guideText.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .95f));
            _guideText.AddThemeConstantOverride("outline_size", 6);
            _guideArrow = new TextureRect { Texture = _ui.Texture("glue-right-up"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            _objective!.AddChild(_guideText);
            _guideText.AddChild(_guideArrow);
        }
        var screen = GetViewport().GetVisibleRect().Size;
        float size = Mathf.Clamp(screen.Y * .045f, 28, 58);
        _guideText.AddThemeFontSizeOverride("font_size", (int)(size * .48f));
        var room = _episode!.Rooms.FirstOrDefault(r => o.Encounter is null ? r.Id == o.Id : r.Encounter == o.Encounter);
        string label = action ?? (o.Encounter is { } key ? _encounters[key].Name : room?.Name ?? o.Text);
        _guideText.Text = $"{label}   {yards:F0} yd";
        _guideText.ResetSize();
        _guideArrow!.Size = Vector2.One * size;
        _guideArrow.PivotOffset = _guideArrow.Size * .5f;
        _guideArrow.Position = new Vector2((_guideText.Size.X - size) * .5f, _guideText.Size.Y);
        _guideText.SelfModulate = o == _board!.All.Last() ? new Color(1, .51f, .29f) : new Color(1, .89f, .54f);
        // Once the boss is in front of us its health bar is enough.
        _guideText.Visible = yards > 7 && !(yards < 32 && o.Encounter is not null && BossFor(o.Encounter) is { Encounter.Woke: true });
    }

    private void TurnGuide()
    {
        if (_guideText is not { Visible: true } || _filming || _body is null || _objective is null) return;
        var camera = _body.Camera;
        Vector3 local = camera.GlobalBasis.Inverse() * (_guidePoint - _body.GlobalPosition);
        Vector2 screen = GetViewport().GetVisibleRect().Size;
        float middle = screen.X * .5f;
        float x = local.Z < -.01f ? camera.UnprojectPosition(camera.GlobalPosition + camera.GlobalBasis * local).X
            : local.X < 0 ? 0 : screen.X;
        float margin = Mathf.Min(middle, _guideText.Size.X * .5f + 18);
        float centre = Mathf.Clamp(x, margin, screen.X - margin);
        _guideText.Position = new Vector2(centre - _guideText.Size.X * .5f, screen.Y * .285f) - _objective.Position;
        _guideArrow!.Rotation = x < margin ? Mathf.Pi : x > screen.X - margin ? 0 : Mathf.Pi * .5f;
    }
    private void ShowObjectives(Vector3 from)
    {
        _objective!.Show();
        var lines = new List<string> { $"{_chapter!.Name}   {_board!.Finished} / {_board.All.Count}" };
        if (_board.Current is { } o)
        {
            int remaining = o.ParSeconds - (int)_board.Elapsed;
            int seconds = Math.Abs(remaining);
            if (o.ParSeconds > 0)
                lines[0] += $"     Pace  {(remaining < 0 ? "+" : "")}{seconds / 60}:{seconds % 60:00}";
            Vector3 to = ObjectivePlace(o, from), ahead = to;
            float far = from.DistanceTo(to);
            bool guided = _chapter.Map != 0 || far < 180 || _body!.Swimming;
            Vector3 foot = _body!.Swimming && !NavQuery.Joined(from, to) && _liquids!.WaterOver(from) is { } surface && NavQuery.Shore(from, surface, to) is { } shore ? shore : from;
            Vector3[]? path = foot != from ? [from, ..Route(foot, to)] : guided ? Route(from, to) : null;
            if (path is { Length: > 1 } && path[^1].DistanceTo(to) < 8)
            {
                ahead = path.Skip(1).FirstOrDefault(p => p.DistanceTo(from) > 5, to);
                far = from.DistanceTo(path[1]);
                for (int i = 2; i < path.Length; i++) far += path[i - 1].DistanceTo(path[i]);
            }
            Vector3 local = _body!.Camera.GlobalBasis.Inverse() * (ahead - from);
            string turn = local.Z > Math.Abs(local.X) ? "behind you" : Math.Abs(local.X) < -local.Z * .38 ? "ahead" : local.X < 0 ? "left" : "right";
            string count = o.Kind == ObjectiveKind.Kill ? $"   {_board.Progress(o)} / {o.Count}" : "";
            lines.Add($"{o.Text}{count}   {turn}, {far:F0} yd");
            string? action = null;
            if (path is not null && Barrier(path, to) is { } bar)
            {
                if (!lines.Contains(bar.Text)) lines.Add(bar.Text);
                ahead = bar.At;
                far = from.DistanceTo(ahead);
                action = bar.Use is null ? "Powder" : "Cannon";
            }
            SetGuide(o, ahead, far, action);
        }
        else _guideText?.Hide();
        if (_board.Complete) lines.Add(_campaign!.After(_chapter.Id) is { } next ? $"Road open to {next.Name}" : "Campaign complete");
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
        _board.Tick(dt);
        if (_board.BankedKillGoal() is { } banked)
        {
            RewardGoal(banked, _body!.GlobalPosition);
            ObjectiveDone(banked);
            RequestCheckpoint();
        }
        if (_board.Reached(o => _stage!.WorldToRegion(o.At).DistanceTo(_body!.GlobalPosition)) is { } there) { Reward(there.Id, _body!.GlobalPosition); ObjectiveDone(there); RequestCheckpoint(); }
        if (_checkpoint is { } last && RoadSave.Due(last.Feet.DistanceTo(_body!.GlobalPosition), _checkpointPending)) RequestCheckpoint();
        TickEdge(dt);
        // DEC-110: the checkpoint owns the gate. Restoring an earlier fight also restores its light and victory clock.
        if (_finale is { } finale && _zoneSky is not null)
        {
            bool ready = _board.Ready(finale.Boss.Key);
            _zoneSky.Dusk = ready;
            if (ready && !_board.Complete && !_run!.Defeated(finale.Boss.Key) && BossFor(finale.Boss.Key) is null)
            {
                StageBoss(finale.Room, finale.Boss);
                Message($"{finale.Boss.Name} has appeared at {finale.Room.Name}!", HudMessages.Error);
                GD.Print($"[campaign] {finale.Boss.Key} revealed at {EpisodeSeconds:F1} s, scale {finale.Boss.RevealScale}");
            }
        }
        if (!_board.Complete) { _wonFor = 0; return; }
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
    public void GoOn()
    {
        if (_chapterOver && _board is { Complete: true } && _save is { Finished: false }) OpenChapter(_save);
    }

    private float _edgeQuiet;
    private void TickEdge(float dt)
    {
        _edgeQuiet -= dt;
        if (_edgeQuiet > 0) return;
        Rect2 area = PlayArea(_chapter!); Vector3 at = _body!.GlobalPosition;
        float left = Math.Min(Math.Min(at.X - area.Position.X, area.End.X - at.X), Math.Min(at.Z - area.Position.Y, area.End.Y - at.Z));
        if (left > 7f || _board!.Complete) return;
        _edgeQuiet = 6;
        string road = _campaign!.After(_chapter!.Id)?.Name ?? "The road";
        Message($"{road} is locked. Finish {_chapter.Name} first.", HudMessages.Info);
    }
}
