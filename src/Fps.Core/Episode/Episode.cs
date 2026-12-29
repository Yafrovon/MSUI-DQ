using System.Text.Json;
using System.Text.Json.Serialization;
using Fps.Core.Enemies;
using Fps.Core.Loot;

namespace Fps.Core.Episode;

/// <summary>A creature standing in a room: the map-230 spawn guid gives position, facing <b>and identity</b>
/// (ENEMY-01 as Nico tightened it on 2026-09-08, DEC-042: the enemies are the same spawns as the MMO world). The
/// roster row is derived from the spawn's creature entry; <see cref="Row"/> may name it explicitly but must then be
/// a row of that same entry.</summary>
public sealed record RoomSpawn
{
    public int Guid { get; init; }
    /// <summary>Optional roster row id; when null the row is the roster's row for the spawn's entry.</summary>
    public string? Row { get; init; }
    /// <summary>Closet spawns wait for a trigger (a boss phase, a switch) instead of standing in the room.</summary>
    public string? Closet { get; init; }
}

/// <summary>A door gameobject on the route (ENC-03/04): the snapshot guid places it; the rule says how it opens.</summary>
public sealed record RoomDoor
{
    /// <summary>Snapshot gameobject guid; 0 for an authored placement of a real display (DEC-038: a doorway with no door gameobject).</summary>
    public int Guid { get; init; }
    /// <summary>Authored placement: the GameObjectDisplayInfo id of a real BRD door and its WoW-space position and facing.</summary>
    public int Display { get; init; }
    public float[] At { get; init; } = Array.Empty<float>();
    public float Facing { get; init; }
    public float Scale { get; init; } = 1f;
    public string? Closet { get; init; }
    public string? Name { get; init; }
    /// <summary>approach | key | switch | encounter</summary>
    public string Opens { get; init; } = "approach";
    public string? Key { get; init; }
    public string? Switch { get; init; }
    public string? SecondSwitch { get; init; }
    public string? Encounter { get; init; }
    /// <summary>DEC-093. An encounter door that stays shut until this later encounter falls (the tomb closes on the first of the Seven and opens for the last).</summary>
    public string? Until { get; init; }
    /// <summary>The door starts open (state 0 in the snapshot) and only closes for an encounter.</summary>
    public bool StartsOpen { get; init; }
}

/// <summary>A floor pickup authored for the room (ENC-07: the room's floor ammo plus drops must cover its fight).</summary>
public sealed record RoomPickup
{
    public string Id { get; init; } = "";
    /// <summary>WoW-space position (x, y, z); the runtime converts once (PIPE-05).</summary>
    public float[] At { get; init; } = Array.Empty<float>();
    public bool Secret { get; init; }
}

/// <summary>ENC-04: a real BRD button, optionally placed beside an episode door (DEC-048).</summary>
public sealed record RoomSwitch
{
    public string Id { get; init; } = "";
    public int SourceGuid { get; init; }
    public string? Key { get; init; }
    public float[] At { get; init; } = Array.Empty<float>();
    public float Facing { get; init; }
}

/// <summary>DEC-106. An open zone holds hundreds of source spawns; a fill takes every one of these creatures within a circle
/// (WoW-space x, y) instead of naming each guid. They are the same spawns, each still standing as its own creature.</summary>
public sealed record RoomFill
{
    public int[] Entries { get; init; } = [];
    public float[] At { get; init; } = [];
    public float Radius { get; init; } = 100f;
    /// <summary>Keep every n-th spawn, for camps the MMO filled for a hundred players.</summary>
    public int Every { get; init; } = 1;
}

public sealed record Room
{
    public RoomFill[] Fill { get; init; } = [];
    public string MusicSection { get; init; } = "";
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>WoW-space waypoint the route bot walks to (the room's centre of engagement).</summary>
    public float[] Waypoint { get; init; } = Array.Empty<float>();
    public RoomSpawn[] Spawns { get; init; } = Array.Empty<RoomSpawn>();
    public RoomDoor[] Doors { get; init; } = Array.Empty<RoomDoor>();
    public RoomSwitch[] Switches { get; init; } = Array.Empty<RoomSwitch>();
    public RoomPickup[] Pickups { get; init; } = Array.Empty<RoomPickup>();
    public bool Stream { get; init; }
    public bool Checkpoint { get; init; }
    /// <summary>An open boss chamber checkpoints at its approach without adding a door (DEC-061).</summary>
    public float[] CheckpointAt { get; init; } = Array.Empty<float>();
    /// <summary>DEC-093. Where the encounter's key is found, when the source gives it at a place rather than on the body.</summary>
    public float[] KeyAt { get; init; } = [];
    /// <summary>DEC-093. Source gameobjects that only stand here (the Monument of Franclorn).</summary>
    public int[] Scenery { get; init; } = [];
    /// <summary>DEC-093. The chest gameobject this encounter reveals.</summary>
    public int Chest { get; init; }
    /// <summary>LEVEL-01. Closely spaced walking samples through a hazardous bend, in WoW space.</summary>
    public float[][] Approach { get; init; } = [];
    public bool Secret { get; init; }
    /// <summary>A real BRD space beside the route whose spawns stand in the world (they wake by sight and sound like any
    /// other) but which the route does not pass through; the route bot does not walk it.</summary>
    public bool OffRoute { get; init; }
    /// <summary>The boss encounter that starts in this room (data/encounters/&lt;id&gt;.json).</summary>
    public string? Encounter { get; init; }
    /// <summary>DEC-106. Which source spawn the boss is, when his creature stands in several places (Hogger has five).</summary>
    public int EncounterGuid { get; init; }
    public string? Note { get; init; }
}

/// <summary>One room's spawn composition for the evidence table (ENEMY-03 is reported per room, not enforced, since
/// the rooms hold the MMO's own spawns; DEC-042).</summary>
public readonly record struct RoomComposition(string RoomId, int Standing, int Ranged, int Melee, int Closet, IReadOnlyList<string> Rows);

/// <summary>The episode route (FPS-LAW LEVEL-01/02, ENC-04/05/06): an ordered list of rooms from the entrance
/// trigger to the last boss, each with its spawns, doors, pickups and secrets; every identity is a snapshot guid.</summary>
public sealed class Episode
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public int SchemaVersion { get; init; }
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public int Map { get; init; }
    public int StartTrigger { get; init; }
    public Room[] Rooms { get; init; } = Array.Empty<Room>();
    /// <summary>DEC-106. What an open zone asks for; empty in the dungeon, whose route is its bosses in order.</summary>
    public Campaign.Objective[] Objectives { get; init; } = [];
    /// <summary>DEC-106. What a boss leaves: a weapon id, or a weapon id and the item that upgrades it ("wand:13004").</summary>
    public Dictionary<string, string> Rewards { get; init; } = [];
    public bool OpenZone => Objectives.Length > 0;

    /// <summary>DEC-110. Include weapons waiting on the ground when reconstructing a fully collected chapter kit.</summary>
    public IEnumerable<string> FloorWeapons(PickupTable pickups) => Rooms.SelectMany(r => r.Pickups)
        .Select(p => pickups.Find(p.Id)?.WeaponId).OfType<string>();

    /// <summary>One source spawn as a fill sees it.</summary>
    public readonly record struct SpawnPoint(int Guid, int Entry, float X, float Y);

    /// <summary>The level with every fill turned into the spawns it names. A spawn already placed by an earlier room stays there.</summary>
    public Episode Filled(IEnumerable<SpawnPoint> source)
    {
        if (Rooms.All(r => r.Fill.Length == 0)) return this;
        var spawns = source.OrderBy(s => s.Guid).ToArray();
        var used = Rooms.SelectMany(r => r.Spawns).Select(s => s.Guid).ToHashSet();
        return new Episode
        {
            SchemaVersion = SchemaVersion, Id = Id, Name = Name, Map = Map, StartTrigger = StartTrigger, Objectives = Objectives, Rewards = Rewards,
            Rooms = Rooms.Select(room => room.Fill.Length == 0 ? room : room with
            {
                Spawns = [.. room.Spawns, .. room.Fill.SelectMany(f => spawns
                    .Where(s => f.Entries.Contains(s.Entry) && (s.X - f.At[0]) * (s.X - f.At[0]) + (s.Y - f.At[1]) * (s.Y - f.At[1]) <= f.Radius * f.Radius)
                    .Where((_, i) => i % Math.Max(1, f.Every) == 0))
                    .Where(s => used.Add(s.Guid)).Select(s => new RoomSpawn { Guid = s.Guid })],
            }).ToArray(),
        };
    }

    public static Episode Load(string json) => JsonSerializer.Deserialize<Episode>(json, Options) ?? throw new InvalidDataException("episode is empty");

    public Room? Find(string id) => Array.Find(Rooms, r => r.Id == id);

    /// <summary>The roster row a room spawn stands as: the explicit row when named, else the roster's row for the spawn's
    /// entry. Null when the guid is unknown, the entry has no row, or the named row is a different creature (ENEMY-01).</summary>
    public static EnemyRow? ResolveRow(RoomSpawn spawn, EnemyRoster roster, IReadOnlyDictionary<int, int> spawnEntries)
    {
        if (!spawnEntries.TryGetValue(spawn.Guid, out int entry)) return null;
        if (spawn.Row is { Length: > 0 } id)
        {
            EnemyRow? named = roster.Find(id);
            return named is not null && named.Entry == entry ? named : null;
        }
        return roster.ByEntry(entry);
    }

    /// <summary>Executable LEVEL-01 (every guid in the snapshot), ENEMY-01 (identity is the spawn's own creature), ENC-04
    /// (doors name their key/switch/encounter), ENC-07 (pickups exist), ENC-08 (the first room is a checkpoint). Room
    /// composition (ENEMY-03's ratio, ENC-06's 3–8) is reported by <see cref="Composition"/>, not enforced (DEC-042).</summary>
    public IReadOnlyList<string> Validate(EnemyRoster roster, PickupTable pickups, IReadOnlyDictionary<int, int> spawnEntries, IReadOnlySet<int> objectGuids)
    {
        var problems = new List<string>();
        if (Rooms.Length == 0) problems.Add("no rooms");
        var ids = new HashSet<string>();
        var usedGuids = new HashSet<int>();
        var switches = Rooms.SelectMany(r => r.Switches).Select(s => s.Id).ToHashSet();
        if (switches.Count != Rooms.Sum(r => r.Switches.Length)) problems.Add("duplicate switch id (ENC-04)");
        foreach (var room in Rooms)
        {
            if (!ids.Add(room.Id)) problems.Add($"{room.Id}: duplicate room id");
            if (room.Approach.Length == 1 || room.Approach.Any(p=>p.Length!=3))
                problems.Add($"{room.Id}: approach needs at least two x,y,z samples");
            if (room.Waypoint.Length != 3) problems.Add($"{room.Id}: waypoint needs x,y,z");
            foreach (var s in room.Spawns)
            {
                if (!spawnEntries.TryGetValue(s.Guid, out int entry)) { problems.Add($"{room.Id}: spawn guid {s.Guid} is not in the map-230 snapshot (LEVEL-01)"); continue; }
                if (!usedGuids.Add(s.Guid)) problems.Add($"{room.Id}: spawn guid {s.Guid} used twice");
                if (s.Row is { Length: > 0 } id)
                {
                    EnemyRow? named = roster.Find(id);
                    if (named is null) problems.Add($"{room.Id}: roster row '{id}' does not exist");
                    else if (named.Entry != entry) problems.Add($"{room.Id}: guid {s.Guid} is creature {entry} in the snapshot but is authored as '{id}' (entry {named.Entry}); the enemy is the spawn's own creature (ENEMY-01, DEC-042)");
                }
                else if (roster.ByEntry(entry) is null) problems.Add($"{room.Id}: guid {s.Guid} is creature {entry}, which has no roster row (ENEMY-01: add the row, never a stand-in)");
            }
            foreach (var d in room.Doors)
            {
                if (d.Guid > 0 && !objectGuids.Contains(d.Guid)) problems.Add($"{room.Id}: door guid {d.Guid} is not in the map-230 snapshot (ENC-04)");
                if (d.Guid <= 0) problems.Add($"{room.Id}: a door must use its source gameobject guid; no copied arena fences (DEC-061 supersedes DEC-038)");
                switch (d.Opens)
                {
                    case "approach": break;
                    case "key": if (d.Key is null || pickups.All.All(p => p.KeyId != d.Key)) problems.Add($"{room.Id}: door {d.Guid} needs a key from pickups.json"); break;
                    case "switch": if (d.Switch is null || !switches.Contains(d.Switch) || (d.SecondSwitch != null && !switches.Contains(d.SecondSwitch))) problems.Add($"{room.Id}: door {d.Guid} needs an existing switch (ENC-04)"); break;
                    case "defeat":
                    case "encounter":
                        if (d.Encounter is null) problems.Add($"{room.Id}: door {d.Guid} needs an encounter");
                        if (d.Until is not null && Rooms.All(r => r.Encounter != d.Until)) problems.Add($"{room.Id}: door {d.Guid} waits for an unknown encounter {d.Until}");
                        break;
                    default: problems.Add($"{room.Id}: door {d.Guid} opens '{d.Opens}'?"); break;
                }
            }
            foreach (int guid in room.Scenery.Append(room.Chest).Where(g => g != 0))
                if (!objectGuids.Contains(guid)) problems.Add($"{room.Id}: gameobject {guid} is not in the map-230 snapshot (LEVEL-01)");
            if (room.KeyAt.Length is not (0 or 3)) problems.Add($"{room.Id}: keyAt needs x,y,z");
            foreach (var s in room.Switches)
            {
                if (s.Key != null && pickups.All.All(p => p.KeyId != s.Key)) problems.Add($"{room.Id}: missing key {s.Key}");
                if (!objectGuids.Contains(s.SourceGuid)) problems.Add($"{room.Id}: switch {s.Id} source is not in the snapshot (ENC-04)");
                if (s.At.Length != 0 && s.At.Length != 3) problems.Add($"{room.Id}: switch {s.Id} needs x,y,z");
            }
            foreach (var p in room.Pickups)
            {
                if (pickups.Find(p.Id) is null) problems.Add($"{room.Id}: pickup '{p.Id}' is not in pickups.json");
                if (p.At.Length != 3) problems.Add($"{room.Id}: pickup {p.Id} needs x,y,z");
            }
        }
        problems.AddRange(Campaign.ObjectiveBoard.Validate(Objectives, key => Rooms.Any(r => r.Encounter == key)));
        foreach (var o in Objectives)
            if (o.Supply is { } supply && (o.Kind != Campaign.ObjectiveKind.Kill || pickups.Find(supply)?.Kind != PickupKind.Ammo))
                problems.Add($"{o.Id}: supply must name an ammo pickup for a kill objective");
        foreach (var f in Rooms.SelectMany(r => r.Fill))
            if (f.At.Length != 2 || f.Radius <= 0 || f.Entries.Length == 0 || f.Every < 1) problems.Add("a fill needs creatures, x,y and a radius");
        if (Rooms.Length > 0 && !Rooms[0].Checkpoint) problems.Add("the first room is the episode-start checkpoint (ENC-08)");
        return problems;
    }

    /// <summary>Per-room composition for VERIFICATION (ENEMY-03 ratio and ENC-06 count as observations of the MMO's spawns).</summary>
    public IReadOnlyList<RoomComposition> Composition(EnemyRoster roster, IReadOnlyDictionary<int, int> spawnEntries)
    {
        var result = new List<RoomComposition>();
        foreach (var room in Rooms)
        {
            int standing = 0, ranged = 0, melee = 0, closet = 0;
            var rows = new List<string>();
            foreach (var s in room.Spawns)
            {
                EnemyRow? row = ResolveRow(s, roster, spawnEntries);
                if (row is null) continue;
                rows.Add(row.Id);
                if (s.Closet is not null) { closet++; continue; }
                standing++;
                if (row.Attack.IsMelee) melee++; else ranged++;
            }
            result.Add(new RoomComposition(room.Id, standing, ranged, melee, closet, rows));
        }
        return result;
    }

    /// <summary>What the full episode must reach by its last milestone; reported, not enforced, while legs are still being authored.</summary>
    public (int keyDoors, int switchDoors, int secrets) Gates(PickupTable pickups)
    {
        int keys = Rooms.Sum(r => r.Doors.Count(d => d.Opens == "key"));
        int switches = Rooms.Sum(r => r.Doors.Count(d => d.Opens == "switch"));
        int secrets = Rooms.Count(r => r.Secret) + Rooms.Sum(r => r.Pickups.Count(p => p.Secret));
        return (keys, switches, secrets);
    }
}
