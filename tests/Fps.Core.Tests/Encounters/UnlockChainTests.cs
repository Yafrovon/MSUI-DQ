using Fps.Core.Encounters;
using Fps.Core.Episode;
using Xunit;
namespace Fps.Core.Tests.Encounters;

/// <summary>DEC-093. BRD's own cycle: prison, Ring, up to the Monument for the key, back to the doors by the entrance,
/// the city, and the Seven one at a time.</summary>
public class UnlockChainTests
{
    private static readonly Room[] Rooms = Fps.Core.Episode.Episode.Load(RepoData.Read("data/episodes/ep1.json")).Rooms;
    private static readonly string[] Tomb = { "hate", "anger", "vile", "gloom", "seeth", "dope", "doom" };
    private static Encounter Boss(string key) => Encounter.Load(RepoData.Read($"data/encounters/{key}.json"));

    [Fact]
    public void RingAloneOpensTheWayUpAndTheKeyWaitsAtTheMonument()
    {
        Assert.Equal("ring-of-law", Boss("loregrain").ActivateAfterEncounter);
        var court = Rooms.Single(r => r.Encounter == "loregrain");
        Assert.Equal(3, court.KeyAt.Length);
        Assert.NotEmpty(court.Scenery);
        Assert.Contains("key-shadowforge", Boss("loregrain").DeathDrops);
        // No other boss hands out the same key.
        Assert.Single(Rooms.Where(r => r.Encounter != null), r => Boss(r.Encounter!).DeathDrops.Contains("key-shadowforge"));
    }

    [Fact]
    public void EveryDoorOfThatLockNeedsThatKeyAndNoSwitchOpensThem()
    {
        var hall = Rooms.Single(r => r.Doors.Any(d => d.Guid == 15617));
        foreach (int guid in new[] { 15617, 35821, 15664, 15576 })
        {
            var door = Assert.Single(hall.Doors, d => d.Guid == guid);
            Assert.Equal("key", door.Opens);Assert.Equal("shadowforge-key", door.Key);
            Assert.True(string.IsNullOrEmpty(door.Switch));
            Assert.DoesNotContain(Rooms.Where(r => r != hall).SelectMany(r => r.Doors), d => d.Guid == guid);
        }
    }

    [Fact]
    public void AfterTheRingEachBossUnlocksExactlyTheNext()
    {
        string[] order = Rooms.Select(r => r.Encounter).OfType<string>().ToArray();
        int ring = Array.IndexOf(order, "ring-of-law");
        for (int i = ring + 1; i < order.Length - 1; i++) Assert.Equal(order[i - 1], Boss(order[i]).ActivateAfterEncounter);
        Assert.Equal(Tomb, order.SkipWhile(k => k != "hate").Take(7));
    }

    [Fact]
    public void TheSevenGrowInHealthAndTempo()
    {
        var seven = Tomb.Select(Boss).ToArray();
        for (int i = 1; i < seven.Length; i++)
        {
            Assert.True(seven[i].Health > seven[i - 1].Health, seven[i].Name);
            for (int p = 0; p < Math.Min(seven[i].Phases.Length, seven[i - 1].Phases.Length); p++)
                Assert.True(seven[i].Phases[p].CadenceMultiplier > seven[i - 1].Phases[p].CadenceMultiplier, $"{seven[i].Name} phase {p}");
        }
    }

    [Fact]
    public void TheTombClosesOnTheFirstAndOpensForTheLast()
    {
        var entry = Assert.Single(Rooms.SelectMany(r => r.Doors), d => d.Until is not null);
        Assert.Equal((15551, "hate", "doom"), (entry.Guid, entry.Encounter, entry.Until));
        Assert.True(entry.StartsOpen);
        var last = Rooms.Single(r => r.Encounter == "doom");
        Assert.NotEqual(0, last.Chest);
        Assert.Contains(last.Doors, d => d.Guid == 15334 && d.Encounter == "doom");
    }
}
