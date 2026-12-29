using Fps.Core.Campaign;
using Fps.Core.Episode;
using Xunit;
namespace Fps.Core.Tests;

public class CampaignTests
{
    private static readonly Objective[] Three =
    [
        new() { Id = "kobolds", Kind = ObjectiveKind.Kill, Text = "Kill kobolds", Entries = [6, 257], Count = 3 },
        new() { Id = "vines", Kind = ObjectiveKind.Reach, Text = "Reach the vines", At = [1, 2, 3], Radius = 10 },
        new() { Id = "leader", Kind = ObjectiveKind.Boss, Text = "Kill the leader", Encounter = "garrick", After = ["kobolds", "vines"] },
    ];

    [Fact] public void TheFinaleWaitsForEveryOtherObjective()
    {
        var board = new ObjectiveBoard(Three);
        Assert.False(board.Ready("garrick"));
        Assert.True(board.Ready("someone-else"));
        Assert.Empty(board.Killed(6, "a")); Assert.Empty(board.Killed(257, "b")); Assert.Empty(board.Killed(99, "z"));
        Assert.Equal("kobolds", Assert.Single(board.Killed(6, "c")).Id);
        Assert.False(board.Ready("garrick"));
        Assert.Null(board.Reached(_ => 11)); Assert.Equal("vines", board.Reached(_ => 9)!.Id);
        Assert.True(board.Ready("garrick")); Assert.False(board.Complete);
        Assert.Equal("leader", board.Beaten("garrick")!.Id); Assert.Null(board.Beaten("garrick")); Assert.True(board.Complete);
    }

    [Fact] public void TheSameBodyCountsOnceAcrossACheckpoint()
    {
        var board = new ObjectiveBoard(Three);
        board.Killed(6, "a"); board.Killed(6, "a");
        Assert.Equal(1, board.Progress(Three[0]));
        var saved = board.Save();
        board.Killed(6, "b"); board.Restore(saved);
        Assert.Equal(1, board.Progress(Three[0]));
        Assert.Empty(board.Killed(6, "b")); Assert.Single(board.Killed(6, "c"));
    }

    [Fact] public void AFillTakesTheSourceSpawnsInItsCircleOnce()
    {
        var level = new Fps.Core.Episode.Episode { Rooms = [
            new Room { Id = "named", Spawns = [new RoomSpawn { Guid = 1 }] },
            new Room { Id = "camp", Fill = [new RoomFill { Entries = [6], At = [0, 0], Radius = 10 }] },
            new Room { Id = "wide", Fill = [new RoomFill { Entries = [6], At = [0, 0], Radius = 1000, Every = 2 }] } ] };
        var filled = level.Filled([new(1, 6, 0, 0), new(2, 6, 9, 0), new(3, 7, 1, 1), new(4, 6, 50, 0), new(5, 6, 60, 0)]);
        Assert.Equal([2], filled.Rooms[1].Spawns.Select(s => s.Guid));
        Assert.Equal([4], filled.Rooms[2].Spawns.Select(s => s.Guid));
    }

    [Fact] public void ChaptersFollowInOrder()
    {
        var c = new CampaignDefinition { Chapters = [new Chapter { Id = "a" }, new Chapter { Id = "b" }] };
        Assert.Equal("b", c.After("a")!.Id); Assert.Null(c.After("b")); Assert.Null(c.After("x"));
        Assert.Equal(6, CampaignDefinition.TileSet("31-32,47-48;35,50-51").Count);
    }

    [Fact] public void ASaveComesBackFromDiskAsItWas()
    {
        var kit = new Loadout { Held = ["sword", "bow"], Active = "bow", Ammo = new() { [Fps.Core.Weapons.AmmoKind.Arrows] = 12 }, Upgrades = new() { ["bow"] = 2824 }, Health = 41, Armor = 30 };
        var save = new CampaignSave { Campaign = "alliance", Seed = 7, Chapter = "a", Entries = new() { ["a"] = new() }, Place = new SavedPlace { Feet = [1, 2, 3], Yaw = .5f, Kit = kit,
            Run = new(1, 9, 0, ["k"], [], ["spawn:5"]), Board = new(["x"], new() { ["y"] = ["spawn:5"] }), Floor = [new("health-small", [4, 5, 6], null)] } };
        var back = CampaignSave.Read(save.ToJson())!;
        Assert.Equal(save.ToJson(), back.ToJson());
        Assert.Equal(12, back.Place!.Kit.Arsenal().Ammo.Single().Value); Assert.Equal(2824, back.Place.Kit.Arsenal().Upgrades.Single().Value);
        Assert.Null(CampaignSave.Read("{ not json")); Assert.Null(CampaignSave.Read("{\"SchemaVersion\":99}"));
    }

    [Fact] public void WinningAChapterOpensTheNextWithTheSameKit()
    {
        var campaign = new CampaignDefinition { Chapters = [new Chapter { Id = "a" }, new Chapter { Id = "b" }] };
        var save = new CampaignSave { Chapter = "a", Entries = new() { ["a"] = new() }, Place = new SavedPlace() };
        Assert.False(save.Unlocked("b"));
        var next = save.Advance(campaign, new Loadout { Held = ["bow"], Health = 12 }, 30, 60);
        Assert.Equal("b", next.Chapter); Assert.Null(next.Place); Assert.Equal(100, next.Entries["b"].Health); Assert.Equal(["bow"], next.Entries["b"].Held);
        Assert.False(next.Finished); Assert.True(next.Advance(campaign, new(), 1, 1).Finished);
        Assert.Equal("a", next.Replay("a").Chapter); Assert.Throws<ArgumentException>(() => save.Replay("b"));
    }

    [Fact]
    public void TheRoadSavesAndADeathComesBackFit()
    {
        Assert.False(RoadSave.Due(219, false)); Assert.True(RoadSave.Due(220, false)); Assert.False(RoadSave.Due(900, true));
        Assert.Equal(50, RoadSave.Health(3)); Assert.Equal(87, RoadSave.Health(87)); Assert.Equal(156, RoadSave.Health(156));
    }
}
