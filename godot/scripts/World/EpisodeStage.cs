using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Fps.Core.Episode;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// Puts an episode's rooms into the world (FPS-LAW LEVEL-01, ENC-03/04/07, ENEMY-01/DEC-042): every spawn and
/// door is a map-230 snapshot guid, converted to region space once (PIPE-05); a spawn stands as its own creature
/// (the roster row for its entry) and a door follows the rule the episode file authored. Rooms, on and off the
/// route, are staged all at once (ENG-04: nothing loads during play); closets wait for their trigger and can be
/// taken back when an encounter resets (DEC-041). The game owns the nodes this creates.
/// </summary>
public sealed class EpisodeStage
{
    private Episode _episode;
    private readonly EnemyRoster _roster;
    private readonly RegionCoords _coords;
    private readonly Dictionary<int, JsonObject> _spawns = new();
    private readonly Dictionary<int, int> _entries = new();
    private readonly Dictionary<int, JsonObject> _objects = new();
    private readonly Dictionary<int, Door> _doors = new();
    private readonly JsonObject _movement;
    public Dictionary<int, Enemy> SourceEnemies {get;} = new();
    public Dictionary<string, Door> Switches { get; } = new();
    public HashSet<string> ActivatedSwitches { get; } = new();
    private readonly Dictionary<string, List<(Room room, RoomSpawn spawn)>> _closets = new();
    private readonly Dictionary<string, List<(Room room, RoomSpawn spawn)>> _released = new();

    /// <summary>DEC-106. Spawns come forward at this distance, and no more than a few in one look so a camp never arrives in one frame.</summary>
    public float PopulateYards { get; init; } = 85;
    public int PopulateAtOnce { get; init; } = int.MaxValue;
    /// <summary>Source spawns already killed in this run; they are not staged again.</summary>
    public Func<int, bool>? Gone { get; init; }

    public EpisodeStage(Episode episode, EnemyRoster roster, RegionCoords coords, string repo, string snapshot = "vmangos/brd", string extra = "game/summons.json")
    {
        _episode = episode;
        _roster = roster;
        _coords = coords;
        foreach (string path in new[] { $"{snapshot}/spawns.json", extra })
        if (File.Exists(Path.Combine(repo, "data", path)))
        foreach (JsonNode? n in JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "data", path)))!.AsArray())
        {
            var o = n!.AsObject();
            int guid = o["guid"]!.GetValue<int>();
            _spawns[guid] = o;
            _entries[guid] = o["entry"]?.GetValue<int>() ?? 0;
        }
        foreach (JsonNode? n in JsonNode.Parse(File.ReadAllText(Path.Combine(repo, "data", snapshot, "objects.json")))!.AsArray()) _objects[n!["guid"]!.GetValue<int>()] = n.AsObject();
        _movement=JsonNode.Parse(File.ReadAllText(Path.Combine(repo,"data",snapshot,"movement.json")))!.AsObject();
        _episode = episode.Filled(_spawns.Values.Select(o => new Episode.SpawnPoint(o["guid"]!.GetValue<int>(), o["entry"]?.GetValue<int>() ?? 0, (float)o["x"]!.GetValue<double>(), (float)o["y"]!.GetValue<double>())));
    }

    /// <summary>DEC-063: source idle motion, never a roster-wide invented patrol.</summary>
    public Enemy TrackSource(int guid,Enemy enemy)
    {
        SourceEnemies[guid]=enemy;enemy.SourceGuid=guid;
        var source=_spawns[guid];
        enemy.SourceWalkSpeed=2.5f*(source["speed_walk"]?.GetValue<float>()??1f);
        int type=source["movement_type"]!.GetValue<int>();
        var path=_movement["by_guid"]?[guid.ToString()]?.AsArray()??_movement["by_entry"]?[enemy.Row.Entry.ToString()]?.AsArray();
        if(type==2 && path is {Count:>0})
            enemy.Patrol=new Fps.Core.Movement.Patrol(path.OrderBy(p=>p!["point"]!.GetValue<int>()).Select(p=>
            {
                var at=_coords.FromWorld(p!["position_x"]!.GetValue<float>(),p["position_y"]!.GetValue<float>(),p["position_z"]!.GetValue<float>());
                float facing=p["orientation"]!.GetValue<float>();
                return new Fps.Core.Movement.PatrolPoint(new System.Numerics.Vector3(at.X,at.Y,at.Z),p["waittime"]!.GetValue<float>()/1000f,facing<100?RegionCoords.YawFromFacing(facing):null);
            }).ToArray());
        else if(type==1 && source["wander_distance"]!.GetValue<float>() is >0 and var radius)
            enemy.Wander=new Fps.Core.Movement.Wander(radius,guid);
        foreach(var group in _movement["groups"]!.AsArray())
        {
            int leader=group!["leader_guid"]!.GetValue<int>(),member=group["member_guid"]!.GetValue<int>(),flags=group["flags"]!.GetValue<int>();
            if(member==guid && leader!=guid && (flags&1)!=0)
            {
                enemy.FormationLeader=()=>SourceEnemies.GetValueOrDefault(leader);
                enemy.FormationDistance=group["dist"]!.GetValue<float>();enemy.FormationAngle=group["angle"]!.GetValue<float>();
            }
        }
        enemy.Woke+=WakeGroup;enemy.BossWoke+=WakeGroup;
        return enemy;
    }

    private void WakeGroup(Enemy source)
    {
        var groups=_movement["groups"]!.AsArray();
        var leaders=groups.Where(g=>(g!["flags"]!.GetValue<int>()&2)!=0 && (g["member_guid"]!.GetValue<int>()==source.SourceGuid || g["leader_guid"]!.GetValue<int>()==source.SourceGuid))
            .Select(g=>g!["leader_guid"]!.GetValue<int>()).ToHashSet();
        foreach(var group in groups.Where(g=>(g!["flags"]!.GetValue<int>()&2)!=0 && leaders.Contains(g["leader_guid"]!.GetValue<int>())))
            foreach(int guid in new[]{group!["leader_guid"]!.GetValue<int>(),group["member_guid"]!.GetValue<int>()})
                if(SourceEnemies.TryGetValue(guid,out var ally)&&GodotObject.IsInstanceValid(ally))ally.AlertFromGroup();
    }

    public Episode Episode => _episode;
    public IReadOnlyDictionary<int, Door> Doors => _doors;
    /// <summary>Snapshot guid → creature entry (for the episode validator and the composition report).</summary>
    public IReadOnlyDictionary<int, int> SpawnEntries => _entries;

    public Vector3 Position(JsonObject o) => _coords.FromWorld((float)o["x"]!.GetValue<double>(), (float)o["y"]!.GetValue<double>(), (float)o["z"]!.GetValue<double>());
    public float Yaw(JsonObject o) => RegionCoords.YawFromFacing((float)o["facing"]!.GetValue<double>());
    public Vector3 SpawnPosition(int guid) => Position(_spawns[guid]);
    public Vector3 WorldToRegion(float[] wow) => _coords.FromWorld(wow[0], wow[1], wow[2]);

    /// <summary>Every source standing place of the snapshot, in region space.</summary>
    public IEnumerable<Vector3> SpawnPlaces() => _spawns.Values.Select(Position);
    public JsonObject? Spawn(int guid) => _spawns.GetValueOrDefault(guid);
    public JsonObject? SpawnOfEntry(int entry) => _spawns.Values.FirstOrDefault(o => o["entry"]?.GetValue<int>() == entry);

    /// <summary>The roster row a room spawn stands as (ENEMY-01: the spawn's own creature), or null with a printed reason.</summary>
    private EnemyRow? RowOf(Room room, RoomSpawn s)
    {
        EnemyRow? row = Episode.ResolveRow(s, _roster, _entries);
        if (row is null) GD.PrintErr($"[episode] {room.Id}: guid {s.Guid} (entry {_entries.GetValueOrDefault(s.Guid)}) has no matching roster row; not staged");
        return row;
    }

    /// <summary>Stage every room: standing spawns, doors, floor pickups. Closet spawns are kept for <see cref="ReleaseCloset"/>.</summary>
    public void Stage(Func<EnemyRow, Vector3, float, int, Enemy> spawnEnemy, Func<RoomDoor, int, Vector3, float, Door?> placeDoor, Action<string, Vector3, bool> placePickup)
    {
        int seed = 1000;
        int authored = -1;
        foreach (Room room in _episode.Rooms)
        {
            foreach (RoomSpawn s in room.Spawns)
            {
                if (s.Closet is not null) { if (!_closets.TryGetValue(s.Closet, out var list)) _closets[s.Closet] = list = new(); list.Add((room, s)); continue; }
                if (Gone?.Invoke(s.Guid) == true) { seed++; continue; }
                if (!_spawns.TryGetValue(s.Guid, out JsonObject? o) || RowOf(room, s) is not { } row) continue;
                row = row with { DisplayIds = new[] { o["model"]!.GetValue<int>() }, SourceEquipmentId = o["equipment_id"]?.GetValue<int>() };
                Vector3 feet = Position(o) + Vector3.Up * .2f;
                if (room.Stream) _distant.Add(s.Guid, (row, feet, Yaw(o), seed++));
                else TrackSource(s.Guid, spawnEnemy(row, feet, Yaw(o), seed++));
            }
            foreach (RoomDoor d in room.Doors)
            {
                int display; Vector3 at; float yaw;
                if (d.Guid > 0)
                {
                    if (!_objects.TryGetValue(d.Guid, out JsonObject? o)) continue;
                    display = o["display_id"]!.GetValue<int>(); at = Position(o); yaw = Yaw(o);
                }
                else { display = d.Display; at = WorldToRegion(d.At); yaw = RegionCoords.YawFromFacing(d.Facing); }
                Door? door = placeDoor(d, display, at, yaw);
                if (door is null) continue;
                float scale = d.Guid > 0 ? _objects[d.Guid]["size"]?.GetValue<float>() ?? 1f : d.Scale;
                door.Scale = Vector3.One * Math.Max(0.01f, scale);
                door.Locked = d.Opens is "switch" or "encounter" or "defeat";
                if (d.Closet is not null) door.Locked = true;
                if (d.StartsOpen) door.OpenDoor();
                _doors[d.Guid > 0 ? d.Guid : authored--] = door;
            }
            foreach (RoomSwitch s in room.Switches)
            {
                JsonObject source = _objects[s.SourceGuid];
                var rule = new RoomDoor { Name = source["name"]!.GetValue<string>() };
                Door? button = placeDoor(rule, source["display_id"]!.GetValue<int>(), s.At.Length == 3 ? WorldToRegion(s.At) : Position(source), s.At.Length == 3 ? RegionCoords.YawFromFacing(s.Facing) : Yaw(source));
                if (button is not null) { button.Locked = true; Switches.Add(s.Id, button); }
            }
            foreach (RoomPickup p in room.Pickups) placePickup(p.Id, WorldToRegion(p.At), p.Secret);
        }
    }

    // ENG-04. Only instantiate the next part of the dungeon as it comes within range.
    private readonly Dictionary<int, (EnemyRow row, Vector3 feet, float yaw, int seed)> _distant = new();
    public void Populate(Vector3 player, Func<EnemyRow, Vector3, float, int, Enemy> spawn)
    {
        var near = _distant.Where(d => !SourceEnemies.ContainsKey(d.Key) && player.DistanceSquaredTo(d.Value.feet) <= PopulateYards * PopulateYards);
        if (PopulateAtOnce != int.MaxValue) near = near.OrderBy(d => player.DistanceSquaredTo(d.Value.feet)).Take(PopulateAtOnce);
        foreach (var (guid, actor) in near.ToArray()) TrackSource(guid, spawn(actor.row, actor.feet, actor.yaw, actor.seed));
    }

    /// <summary>Spawns this project placed itself (data/campaign/*-spawns.json) are numbered from here; everything below is the world's own.</summary>
    private const int Authored = 9_000_000;
    /// <summary>DEC-107. Who stands where nobody can walk to, on roofs, upper floors and in cellars, would draw the guide to a wall and
    /// could leave a count short. The world's own are left out (ENEMY-01: they are never moved); our own go to the nearest place within
    /// reach. Returns both numbers.</summary>
    public (int Left, int Moved) SettleStranded(Func<Vector3, bool> reached, Func<Vector3, Vector3> nearest)
    {
        int left = 0, moved = 0;
        foreach (var (guid, d) in _distant.Where(d => !reached(d.Value.feet)).ToArray())
        {
            Vector3 at = nearest(d.feet);
            if (guid >= Authored && at.DistanceTo(d.feet) < 30) { _distant[guid] = d with { feet = at + Vector3.Up * .2f }; moved++; }
            else { _distant.Remove(guid); left++; GD.Print($"[zone] nobody can walk to {d.row.Id} {guid} at {_coords.ToWorld(d.feet)}; left out"); }
        }
        return (left, moved);
    }

    /// <summary>One of every kind still to come forward: each look with each set of arms.</summary>
    public IEnumerable<EnemyRow> Kinds() => _distant.Values.Select(d => d.row).DistinctBy(r => (r.DisplayIds[0], r.SourceEquipmentId, r.Entry));

    /// <summary>The nearest spawn of these creatures still to be fought, standing or yet to come forward (the objective's guide).</summary>
    public Vector3? Nearest(int[] entries, Vector3 from, Func<int, bool> dead, Vector3 place = default, float within = 0)
    {
        Vector3? best = null; float least = float.MaxValue;
        void Try(Vector3 at, Vector3 post) { if (within > 0 && new Vector2(post.X - place.X, post.Z - place.Z).Length() > within) return; float d = at.DistanceSquaredTo(from); if (d < least) { least = d; best = at; } }
        foreach (var enemy in SourceEnemies.Values)
            if (GodotObject.IsInstanceValid(enemy) && !enemy.Dead && entries.Contains(enemy.Row.Entry)) Try(enemy.GlobalPosition, enemy.SpawnPoint);
        foreach (var (guid, actor) in _distant)
            if (!SourceEnemies.ContainsKey(guid) && !dead(guid) && entries.Contains(actor.row.Entry)) Try(actor.feet, actor.feet);
        return best;
    }

    public string[] Released => _released.Keys.ToArray();

    public bool ActivateSwitch(string id)
    {
        if (!Switches.TryGetValue(id, out Door? button) || !ActivatedSwitches.Add(id)) return false;
        button.OpenDoor();
        foreach (Room room in _episode.Rooms)
            foreach (RoomDoor rule in room.Doors.Where(d => d.Opens == "switch" &&
                (d.Switch == id || d.SecondSwitch == id) && d.Switch != null && ActivatedSwitches.Contains(d.Switch)
                && (d.SecondSwitch == null || ActivatedSwitches.Contains(d.SecondSwitch))))
                foreach (Door door in _doors.Values.Where(d => rule.Guid > 0 ? d.Guid == rule.Guid : d.DisplayName == rule.Name))
                { door.Locked = false; door.OpenDoor(); }
        return true;
    }

    /// <summary>Boss phases and switches release closets by name (ENEMY-08: closets open on triggers). Returns the enemies
    /// that stepped out, so the game can take them back if the encounter resets.</summary>
    public List<Enemy> ReleaseCloset(string name, Func<EnemyRow, Vector3, float, int, Enemy> spawnEnemy)
    {
        var released = new List<Enemy>();
        if (!_closets.TryGetValue(name, out var list)) return released;
        int seed = 2000 + (int)(name.Aggregate(2166136261u,(hash,c)=>unchecked((hash ^ c)*16777619u)) % 1000000u);
        foreach ((Room room, RoomSpawn s) in list)
        {
            if (!_spawns.TryGetValue(s.Guid, out JsonObject? o) || RowOf(room, s) is not { } row) continue;
            released.Add(TrackSource(s.Guid,spawnEnemy(row with{DisplayIds=new[]{o["model"]!.GetValue<int>()},SourceEquipmentId=o["equipment_id"]?.GetValue<int>()}, Position(o) + Vector3.Up * 0.2f, Yaw(o), seed++)));
        }
        _closets.Remove(name);
        _released[name] = list;
        SetClosetGate(name, true);
        return released;
    }

    /// <summary>DEC-041: an encounter that resets after the player's death takes its released closets back, so the phases open them again.</summary>
    public bool RestoreCloset(string name)
    {
        if (!_released.TryGetValue(name, out var list)) return false;
        _released.Remove(name);
        _closets[name] = list;
        SetClosetGate(name, false);
        return true;
    }

    private void SetClosetGate(string name, bool open)
    {
        foreach (RoomDoor rule in _episode.Rooms.SelectMany(r => r.Doors).Where(d => d.Closet == name))
            foreach (Door door in _doors.Values.Where(d => rule.Guid > 0 ? d.Guid == rule.Guid : d.DisplayName == rule.Name))
            { door.Locked = true; if (open) door.OpenDoor(); else door.CloseDoor(); }
    }

    public JsonObject? Object(int guid) => _objects.GetValueOrDefault(guid);
}
