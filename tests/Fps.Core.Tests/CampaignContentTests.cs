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

    [Theory]
    [InlineData("northshire", "echo-ridge,vineyards")]
    [InlineData("elwynn", "fargodeep,jasperlode,crystal-lake,forests-edge")]
    public void EachOpeningFightHasBothRecoveryTypes(string chapter, string rooms)
    {
        var level = Level.Load(RepoData.Read($"data/episodes/campaign/{chapter}.json"));
        foreach (string id in rooms.Split(','))
        {
            var room = level.Rooms.Single(r => r.Id == id);
            Assert.Contains(room.Pickups, p => p.Id == "health-small");
            Assert.Contains(room.Pickups, p => p.Id == "armor-small");
        }
    }

    // DEC-112. Check the filled level so a future spawn filter cannot eat the forest additions.
    [Fact]
    public void JasperlodeApproachHasWildlifeAndArrows()
    {
        var c = Campaign.Find("elwynn")!;
        var spawns = Spawns(c);
        var level = Filled(c, spawns);
        var road = level.Rooms.Single(r => r.Id == "road");
        var forest = road.Spawns.Where(s => s.Guid is >= 9200201 and <= 9200205).Select(s => spawns[s.Guid]).ToList();
        Assert.Equal(3, forest.Count(s => s.Entry == 822));
        Assert.Contains(forest, s => s.Entry == 118);
        Assert.Contains(forest, s => s.Entry == 30);
        Assert.Equal(5, forest.Select(s => (s.X, s.Y)).Distinct().Count());
        // Battered Chest 30782 is on the mine route. Other supplies can be over a wall.
        Assert.Contains(road.Pickups, p => p.Id == "arrows-large" &&
            Math.Abs(p.At[0] + 9074.04f) < .1f && Math.Abs(p.At[1] + 584.79f) < .1f);
    }

    [Fact]
    public void EveryStartingBowUsesOneArrowAtFourShotsPerSecond()
    {
        var bow = Weapons.Find("bow")!;
        foreach (var modes in bow.ItemProfiles.Select(p => p.Modes).Append(bow.Modes))
        {
            var primary = modes.Single(m => m.Slot == ModeSlot.Primary);
            Assert.Equal(AmmoKind.Arrows, bow.AmmoFor(primary));
            Assert.Equal(1, primary.AmmoCost);
            Assert.Equal(4f, primary.RefirePerSecond);
        }
    }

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
        if (id == "northshire") Assert.InRange(standing.Length, 40, 75);
        else Assert.InRange(standing.Length, 100, 800);
    }

    [Fact]
    public void NorthshireOffersAnImmediateAlternativeAndTwoMixedFights()
    {
        var c = Campaign.Find("northshire")!;
        var spawns = Spawns(c);
        var level = Filled(c, spawns);
        Assert.Contains(level.Rooms[0].Pickups, p => p.Id == "weapon-bow" && p.At.SequenceEqual(c.Start));
        Assert.Equal(22, level.Objectives.Where(o => o.Kind == ObjectiveKind.Kill).Sum(o => o.Count));
        foreach (var (room, caster) in new[] { ("echo-ridge", 476), ("vineyards", 474) })
        {
            var here = level.Rooms.Single(r => r.Id == room).Spawns.Select(s => spawns[s.Guid]).ToArray();
            Assert.InRange(here.Count(s => s.Entry == caster), 4, 8);
            Assert.Contains(caster, level.Objectives.Single(o => o.Id == room).Entries);
            Assert.All(here, s => { Assert.InRange(s.X, c.Play[0], c.Play[1]); Assert.InRange(s.Y, c.Play[2], c.Play[3]); });
        }
    }

    [Fact]
    public void ReinforcementsUseTheirOwnKitAndVacatedPosts()
    {
        var c = Campaign.Find("northshire")!;
        var level = Filled(c, Spawns(c));
        var used = level.Rooms.SelectMany(r => r.Spawns).Select(s => s.Guid).ToHashSet();
        var source = JsonNode.Parse(RepoData.Read("data/vmangos/elwynn/spawns.json"))!.AsArray()
            .ToDictionary(row => row!["guid"]!.GetValue<int>(), row => row!);
        var posts = new HashSet<int>();
        foreach (var row in JsonNode.Parse(RepoData.Read("data/campaign/northshire-spawns.json"))!.AsArray())
        {
            int post = row!["postGuid"]!.GetValue<int>();
            var caster = source[row["casterGuid"]!.GetValue<int>()];
            Assert.True(posts.Add(post));
            Assert.DoesNotContain(post, used);
            Assert.Contains(row["guid"]!.GetValue<int>(), used);
            foreach (string key in new[] { "entry", "name", "model", "equipment_id", "spells" })
                Assert.True(JsonNode.DeepEquals(caster[key], row[key]), key);
            foreach (string key in new[] { "x", "y", "z", "facing" })
                Assert.True(JsonNode.DeepEquals(source[post][key], row[key]), key);
        }
    }

    [Theory]
    [InlineData("northshire", "garrick-padfoot")]
    [InlineData("elwynn", "hogger")]
    public void FinaleAndExitStayLockedUntilTheLastTaskEvenAcrossARewind(string id, string key)
    {
        var c = Campaign.Find(id)!;
        var next = Campaign.After(id)!;
        Assert.False(next.Start[0] >= c.Play[0] && next.Start[0] <= c.Play[1] && next.Start[1] >= c.Play[2] && next.Start[1] <= c.Play[3]);
        var level = Filled(c, Spawns(c));
        var board = new ObjectiveBoard(level.Objectives);
        var boss = Encounter.Load(RepoData.Read($"data/encounters/campaign/{key}.json"));
        Assert.True(boss.RevealScale > 1);
        var saved = board.Save();
        foreach (var task in board.All.Where(o => o.Encounter != key))
        {
            Assert.False(board.Ready(key));
            Assert.Null(board.Beaten(key));
            saved = board.Save();
            if (task.Encounter is { } other) Assert.Equal(task, board.Beaten(other));
            else for (int i = 0; i < task.Count; i++) board.Killed(task.Entries[0], $"{task.Id}-{i}");
        }
        Assert.True(board.Ready(key));
        Assert.False(board.Complete);
        Assert.NotNull(board.Beaten(key));
        Assert.True(board.Complete);
        board.Restore(saved);
        Assert.False(board.Ready(key));
        Assert.False(board.Complete);
    }

    [Fact]
    public void GuideKeepsOneDestinationAndBanksEarlyKillsAcrossRewinds()
    {
        var board = new ObjectiveBoard(Level.Load(RepoData.Read("data/episodes/campaign/elwynn.json")).Objectives);
        for (int i = 0; i < 12; i++) Assert.Empty(board.Killed(285, $"lake-{i}"));
        Assert.Equal("jasperlode", board.Current?.Id);
        Assert.Null(board.Beaten("narg-the-taskmaster"));
        board.Tick(29);
        var save = board.Save();
        board.Tick(150);
        Assert.False(board.Complete);
        board.Restore(save);
        Assert.Equal(29, board.Elapsed);
        Assert.NotNull(board.Beaten("mother-fang"));
        Assert.Equal(0, board.Elapsed);
        Assert.Equal("crystal-lake", board.BankedKillGoal()?.Id);
        Assert.Null(board.BankedKillGoal());
        Assert.Equal("fargodeep", board.Current?.Id);
    }

    [Theory, MemberData(nameof(Chapters))]
    public void OneTimedDestinationAtATime(string id)
    {
        var board = new ObjectiveBoard(Level.Load(RepoData.Read($"data/episodes/campaign/{id}.json")).Objectives);
        foreach (var goal in board.All)
        {
            Assert.Same(goal, Assert.Single(board.All.Where(board.Open)));
            Assert.True(goal.ParSeconds > 0);
            if (goal.Encounter is { } boss) board.Beaten(boss);
            else for (int i = 0; i < goal.Count; i++)
                board.Killed(goal.Entries[0], $"{goal.Id}-{i}", goal.At[0], goal.At[1]);
        }
        Assert.True(board.Complete);
    }

    [Fact]
    public void ACheckpointBeyondTheOldAbbeyRoadResumesInsideTheGate()
    {
        var north = Campaign.Find("northshire")!;
        Assert.Equal(north.Start, north.ResumeFeet(Campaign.Find("elwynn")!.Start));
        float[] mine = [-8690, -130, 89];
        Assert.Equal(mine, north.ResumeFeet(mine));
    }

    [Fact]
    public void OlderKillsSatisfyTheShortenedQuotas()
    {
        var board = new ObjectiveBoard(Level.Load(RepoData.Read("data/episodes/campaign/northshire.json")).Objectives);
        string[] prior = Enumerable.Range(1, 17).Select(i => $"spawn:{i}").ToArray();
        board.Restore(new([], new() { ["echo-ridge"] = prior, ["vineyards"] = prior }));
        Assert.True(board.Ready("garrick-padfoot"));
        Assert.False(board.Complete);
    }

    [Fact]
    public void TheNineSlotsAreFullBeforeTheDeadmines()
    {
        var arsenal = new Arsenal(Weapons); new Fps.Core.Run.RunState(1, Weapons).EquipStartingLoadout(arsenal);
        foreach (Chapter c in Campaign.Chapters)
        {
            if (c.Id == "deadmines") Assert.Equal(Weapons.Weapons.Length, arsenal.Held.Count);
            var level = Level.Load(RepoData.Read($"data/episodes/{c.Level}.json"));
            foreach (string weapon in level.FloorWeapons(Pickups)) Assert.True(arsenal.Give(weapon));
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
