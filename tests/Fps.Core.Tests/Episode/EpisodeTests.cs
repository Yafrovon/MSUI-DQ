using System.Text.Json.Nodes;
using Fps.Core.Enemies;
using Fps.Core.Episode;
using Fps.Core.Loot;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Episode;

public class EpisodeTests
{
    private static readonly Fps.Core.Episode.Episode Ep1 = Fps.Core.Episode.Episode.Load(RepoData.Read("data/episodes/ep1.json"));
    private static readonly EnemyRoster Roster = EnemyRoster.Load(RepoData.Read("data/game/roster.json"));
    private static readonly WeaponTable Weapons = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
    private static readonly PickupTable Pickups = PickupTable.Load(RepoData.Read("data/game/pickups.json"), Weapons);

    private static IReadOnlySet<int> Guids(string file) => JsonNode.Parse(RepoData.Read(file))!.AsArray().Select(n => n!["guid"]!.GetValue<int>()).ToHashSet();
    private static IReadOnlyDictionary<int, int> SpawnEntries() => JsonNode.Parse(RepoData.Read("data/vmangos/brd/spawns.json"))!.AsArray().ToDictionary(n => n!["guid"]!.GetValue<int>(), n => n!["entry"]!.GetValue<int>());
    private static IReadOnlySet<int> Objects() => Guids("data/vmangos/brd/objects.json");

    [Fact]
    public void OpeningHasOneWeaponBeyondTheRamp()
    {
        var hall = Ep1.Rooms.Single(r => r.Id == "entrance-hall");
        var blade = Assert.Single(hall.Pickups.Where(p => Pickups.Find(p.Id)?.Kind == PickupKind.Weapon));
        Assert.Equal("weapon-sword", blade.Id);
        Assert.InRange(blade.At[0], 490f, 500f);
        Assert.InRange(blade.At[1], -95f, -85f);
    }

    [Fact]
    public void ActiveEnemiesHaveUnrestrictedSightOutsideTheRing()
    {
        Assert.All(Roster.Rows, row => Assert.Equal(0f, row.DetectionRange));
        foreach (var room in Ep1.Rooms.Where(r => r.Encounter is not null and not "ring-of-law"))
            Assert.Equal(0f, Fps.Core.Encounters.Encounter.Load(RepoData.Read($"data/encounters/{room.Encounter}.json")).DetectionRange);
    }

    [Fact]
    public void MainHallContainsEveryHostileSnapshotSpawnInItsAuditedFootprint()
    {
        // DEC-071: completeness, not merely validating whichever guids an author happened to select.
        var source = JsonNode.Parse(RepoData.Read("data/vmangos/brd/spawns.json"))!.AsArray();
        var actual = Ep1.Rooms.SelectMany(r => r.Spawns).Select(s => s.Guid).ToArray();
        var expected = source.Where(p => p!["faction"]!.GetValue<int>() == 54 &&
            p["x"]!.GetValue<float>() is >= 440 and <= 555 &&
            p["y"]!.GetValue<float>() is >= -165 and <= 0 &&
            p["z"]!.GetValue<float>() is >= -70 and <= -58).ToArray();
        Assert.NotEmpty(expected);
        foreach (var p in expected) Assert.Single(actual.Where(g => g == p!["guid"]!.GetValue<int>()));
    }

    [Fact]
    public void ShippedRouteValidatesAgainstTheSnapshotRosterAndPickups()
    {
        // LEVEL-01: every spawn and door guid is in the map-230 export; ENEMY-01/DEC-042: every spawn stands as its own creature.
        var problems = Ep1.Validate(Roster, Pickups, SpawnEntries(), Objects());
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.Equal(230, Ep1.Map);
        Assert.Equal(1466, Ep1.StartTrigger);
        Assert.True(Ep1.Rooms[0].Checkpoint);
    }

    [Fact]
    public void EverySpawnIsTheSnapshotsOwnCreature()
    {
        // DEC-042 (Nico: "the enemies need to be the same spawns we have in the MMO world"): the row of every room spawn has the spawn's entry.
        var entries = SpawnEntries();
        foreach (var room in Ep1.Rooms)
            foreach (var s in room.Spawns)
            {
                EnemyRow? row = Fps.Core.Episode.Episode.ResolveRow(s, Roster, entries);
                Assert.NotNull(row);
                Assert.Equal(entries[s.Guid], row!.Entry);
            }
    }

    [Fact]
    public void CompositionIsReportedPerRoom()
    {
        // ENEMY-03's ratio and ENC-06's count are observations of the MMO's rooms now, not gates (DEC-042); the report exists for VERIFICATION.
        var report = Ep1.Composition(Roster, SpawnEntries());
        Assert.Equal(Ep1.Rooms.Length, report.Count);
        Assert.All(report, r => Assert.Equal(Ep1.Find(r.RoomId)!.Spawns.Count(s => s.Closet is null), r.Standing));
        Assert.Contains(report, r => r.RoomId == "gerstahn-arena" && r.Standing == 4 && r.Closet == 0);
    }

    [Fact]
    public void GerstahnPreservesHerOpenSourceChamberAndStandingGroup()
    {
        var arena = Ep1.Find("gerstahn-arena")!;
        Assert.Equal("gerstahn", arena.Encounter);
        Assert.True(arena.Checkpoint);
        Assert.Equal(new[]{47251,47252,47253,47254},arena.Spawns.Select(s=>s.Guid).OrderBy(g=>g));
        Assert.All(arena.Spawns,s=>Assert.Null(s.Closet));
        Assert.Empty(arena.Doors);
        Assert.Equal(3,arena.CheckpointAt.Length);
    }

    [Fact]
    public void OrdinaryRouteRoomsHaveAnAuthoredSupplyPickup()
    {
        // DEC-066: sparse authored supplies; finite-only funding is deliberately not guaranteed.
        foreach (var room in Ep1.Rooms.Where(r => r.Encounter is null && !r.OffRoute))
            Assert.True(room.Pickups.Length > 0, room.Id);
    }

    [Fact]
    public void ValidatorRejectsAStandInIdentityAnUnknownGuidAndACreatureWithoutARow()
    {
        var entries = SpawnEntries();
        // A Guardsman row authored onto a Bloodhound guid is a stand-in: ENEMY-01 forbids it.
        var standIn = new Room { Id = "x", Waypoint = new[] { 0f, 0f, 0f }, Spawns = new[] { new RoomSpawn { Guid = 91032, Row = "anvilrage-guardsman" } } };
        var ep = new Fps.Core.Episode.Episode { Rooms = new[] { Ep1.Rooms[0], standIn } };
        Assert.Contains(ep.Validate(Roster, Pickups, entries, Objects()), p => p.Contains("ENEMY-01") && p.Contains("91032"));
        // The same guid without a row resolves to the Bloodhound itself.
        Assert.Equal("bloodhound", Fps.Core.Episode.Episode.ResolveRow(new RoomSpawn { Guid = 91032 }, Roster, entries)!.Id);
        // A guid outside the snapshot.
        var ghost = new Room { Id = "y", Waypoint = new[] { 0f, 0f, 0f }, Spawns = new[] { new RoomSpawn { Guid = 1 } } };
        var ep2 = new Fps.Core.Episode.Episode { Rooms = new[] { Ep1.Rooms[0], ghost } };
        Assert.Contains(ep2.Validate(Roster, Pickups, entries, Objects()), p => p.Contains("snapshot"));
        // A real spawn whose creature has no roster row (a Slave, entry 10116) is an error, never silently skipped.
        int slave = entries.First(kv => kv.Value == 10116).Key;
        var rowless = new Room { Id = "z", Waypoint = new[] { 0f, 0f, 0f }, Spawns = new[] { new RoomSpawn { Guid = slave } } };
        var ep3 = new Fps.Core.Episode.Episode { Rooms = new[] { Ep1.Rooms[0], rowless } };
        Assert.Contains(ep3.Validate(Roster, Pickups, entries, Objects()), p => p.Contains("no roster row"));
    }
}
