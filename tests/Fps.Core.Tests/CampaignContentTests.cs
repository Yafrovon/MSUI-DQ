using System.Text.Json.Nodes;
using Fps.Core.Campaign;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Loot;
using Fps.Core.Weapons;
using Xunit;
using Level = Fps.Core.Episode.Episode;

namespace Fps.Core.Tests;

/// <summary>DEC-106..109: every shipped chapter against its own snapshot, roster, bosses and rewards.</summary>
public class CampaignContentTests
{
    private static readonly CampaignDefinition Campaign = CampaignDefinition.Load(RepoData.Read("data/campaign/alliance.json"));
    private static readonly EnemyRoster Roster = EnemyRoster.Load(RepoData.Read("data/game/roster-alliance.json"));
    private static readonly WeaponTable Weapons = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
    private static readonly PickupTable Pickups = PickupTable.Load(RepoData.Read("data/game/pickups.json"), Weapons);
    public static TheoryData<string> Chapters() { var all = new TheoryData<string>(); foreach (var c in Campaign.Chapters) all.Add(c.Id); return all; }

    private sealed record Stand(int Guid, int Entry, float X, float Y);
    private static Dictionary<int, Stand> Spawns(Chapter c)
    {
        var all = new Dictionary<int, Stand>();
        foreach (string file in new[] { $"data/vmangos/{c.Snapshot}/spawns.json", $"data/campaign/{c.Id}-spawns.json" })
        {
            string text; try { text = RepoData.Read(file); } catch (IOException) { continue; }
            foreach (JsonNode? o in JsonNode.Parse(text)!.AsArray()) all.Add(o!["guid"]!.GetValue<int>(), new(o["guid"]!.GetValue<int>(), o["entry"]!.GetValue<int>(), (float)o["x"]!.GetValue<double>(), (float)o["y"]!.GetValue<double>()));
        }
        return all;
    }
    private static Level Filled(Chapter c, Dictionary<int, Stand> spawns) => Level.Load(RepoData.Read($"data/episodes/{c.Level}.json")).Filled(spawns.Values.Select(s => new Level.SpawnPoint(s.Guid, s.Entry, s.X, s.Y)));

    // PIPE-03, DEC-106. One checkout must bake the floor and tiles for every playable chapter.
    [Fact]
    public void BuildRecipeCoversEveryChapter()
    {
        var worlds = JsonNode.Parse(RepoData.Read("data/build/worlds.json"))!["worlds"]!.AsArray();
        var baked = new List<string>();
        foreach (var world in worlds.Where(w => w!["tiles"] is not null))
        {
            string output = world!["output"]!.GetValue<string>();
            string tiles = world["tiles"]!.GetValue<string>();
            foreach (var id in world["chapters"]!.AsArray())
            {
                var chapter = Campaign.Find(id!.GetValue<string>());
                Assert.NotNull(chapter);
                baked.Add(chapter.Id);
                Assert.Equal(chapter.World, output);
                if (tiles != "all")
                    Assert.Subset(CampaignDefinition.TileSet(tiles), CampaignDefinition.TileSet(chapter.Tiles));
            }
        }
        Assert.Equal(Campaign.Chapters.Select(c => c.Id).Order(), baked.Order());
    }

    [Theory, MemberData(nameof(Chapters))]
    public void AChapterStandsOnItsSourceData(string id)
    {
        Chapter c = Campaign.Find(id)!; var spawns = Spawns(c); Level level = Filled(c, spawns);
        var objects = JsonNode.Parse(RepoData.Read($"data/vmangos/{c.Snapshot}/objects.json"))!.AsArray().Select(o => o!["guid"]!.GetValue<int>()).ToHashSet();
        var problems = level.Validate(Roster, Pickups, spawns.ToDictionary(s => s.Key, s => s.Value.Entry), objects);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.Equal(c.Map, level.Map);
        foreach (var room in level.Rooms.Where(r => r.Encounter is not null))
        {
            var boss = Encounter.Load(RepoData.Read($"data/encounters/campaign/{room.Encounter}.json"));
            Assert.Empty(boss.Validate());
            Assert.Equal(boss.PrimaryEntry, spawns[room.EncounterGuid].Entry); // ENEMY-01: the boss is his own spawn
            Assert.DoesNotContain(level.Rooms.SelectMany(r => r.Spawns), s => s.Guid == room.EncounterGuid);
        }
    }

    [Theory, MemberData(nameof(Chapters))]
    public void EveryObjectiveCanBeFinished(string id)
    {
        Chapter c = Campaign.Find(id)!; var spawns = Spawns(c); Level level = Filled(c, spawns);
        var standing = level.Rooms.SelectMany(r => r.Spawns).Where(s => s.Closet is null).Select(s => spawns[s.Guid]).ToArray();
        Assert.NotEmpty(level.Objectives);
        foreach (var o in level.Objectives.Where(o => o.Kind == ObjectiveKind.Kill))
        {
            int there = standing.Count(s => o.Entries.Contains(s.Entry) && (o.Within <= 0 || MathF.Sqrt((s.X - o.At[0]) * (s.X - o.At[0]) + (s.Y - o.At[1]) * (s.Y - o.At[1])) <= o.Within));
            // A few to spare: nobody should have to hunt for the last one.
            Assert.True(there >= o.Count * 1.2f, $"{id}/{o.Id}: {there} stand there, {o.Count} are asked for");
        }
        // The last objective waits for all the others, so a chapter ends on its boss.
        var last = Assert.Single(level.Objectives.Where(o => level.Objectives.All(x => !x.After.Contains(o.Id))));
        Assert.Equal(ObjectiveKind.Boss, last.Kind);
        Assert.InRange(standing.Length, 100, 800);
    }

    [Fact]
    public void TheNineSlotsAreFullBeforeTheDeadmines()
    {
        var arsenal = new Arsenal(Weapons); new Fps.Core.Run.RunState(1, Weapons).EquipStartingLoadout(arsenal);
        foreach (Chapter c in Campaign.Chapters)
        {
            if (c.Id == "deadmines") Assert.Equal(Weapons.Weapons.Length, arsenal.Held.Count);
            var level = Level.Load(RepoData.Read($"data/episodes/{c.Level}.json"));
            foreach (var (source, reward) in level.Rewards)
            {
                Assert.True(level.Objectives.Any(o => o.Id == source || o.Encounter == source), $"{c.Id}: nothing pays '{source}'");
                string[] part = reward.Split(':');
                Assert.True(part.Length == 1 ? arsenal.Give(part[0]) : arsenal.Upgrade(part[0], int.Parse(part[1])), $"{c.Id}: {reward} is no better than what is already held");
            }
        }
    }

    [Fact]
    public void AKillCountsOnlyInItsOwnQuarter()
    {
        var board = new ObjectiveBoard([new Objective { Id = "q", Kind = ObjectiveKind.Kill, Entries = [1], Count = 1, At = [100, 100, 0], Within = 50 }]);
        Assert.Empty(board.Killed(1, "a", 200, 100));
        Assert.Single(board.Killed(1, "b", 140, 100));
    }

    [Fact]
    public void TheFilmsAreNamedAndExist()
    {
        Assert.Equal("vancleef-falls", Campaign.Find("deadmines")!.Outro); Assert.Equal("the-scourge-comes", Campaign.Find("stormwind")!.Intro);
        string player = RepoData.Read("godot/scripts/FpsGame.Films.cs");
        foreach (string film in Campaign.Chapters.SelectMany(c => new[] { c.Intro, c.Outro }).OfType<string>()) Assert.Contains($"case \"{film}\"", player);
    }

    [Fact]
    public void SightInTheCampaignIsCappedAtAHundredYards() => Assert.Equal(100, Campaign.SightYards);
}
