using System.Numerics;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Xunit;
namespace Fps.Core.Tests.Enemies;

/// <summary>DEC-094/095. What the two reworked prison bosses ask of the feet.</summary>
public class AimTests
{
    private const float Run = 10.8f;
    private static Encounter Boss(string key) => Encounter.Load(RepoData.Read($"data/encounters/{key}.json"));

    [Fact]
    public void AFullLeadMeetsASteadyRunnerAndZeroLeadMissesHim()
    {
        Vector3 from = new(0, 3, 0), target = new(0, 1, -18), run = new(Run, 0, 0);
        Vector3 at = Aim.Lead(from, target, run, 17, 1);
        float flight = Vector3.Distance(from, at) / 17;
        Assert.InRange(Vector3.Distance(at, target + run * flight), 0, .4f);
        Assert.Equal(target, Aim.Lead(from, target, run, 17, 0));
        Assert.Equal(target, Aim.Lead(from, target, Vector3.Zero, 17, 1));
        // Reversing at launch beats it by far more than the splash.
        Assert.True(Vector3.Distance(at, target - run * flight) > 8);
    }

    [Fact]
    public void AJumpNeverLiftsTheAim()
    {
        Vector3 at = Aim.Lead(new(0, 3, 0), new(0, 1, -10), new(4, 7.4f, 0), 17, 1);
        Assert.Equal(1f, at.Y);
        Assert.Equal(0f, Aim.Mark(Vector3.Zero, new(4, 7.4f, 0), .9f, .5f).Y);
    }

    [Fact]
    public void StandingOrStrafingSteadilyIsHitByRoccorsLedFireButTurningIsNot()
    {
        var shot = Boss("roccor").Pattern("flame-shock")!.Attack;
        Assert.InRange(shot.LeadFactor, .5f, .9f); // short of perfect
        Vector3 from = new(0, 2.5f, 0), feet = new(0, 0, -15), run = new(Run, 0, 0);
        Vector3 at = Aim.Lead(from, feet, run, shot.ProjectileSpeed, shot.LeadFactor);
        float flight = Vector3.Distance(from, at) / shot.ProjectileSpeed;
        Assert.True(Vector3.Distance(at, feet + run * flight) < shot.SplashRadius, "a steady strafe is still inside the splash");
        Assert.True(Vector3.Distance(at, feet - run * flight) > shot.SplashRadius, "a reversal is clear of it");
    }

    [Theory]
    [InlineData("roccor", "magma-steps")]
    [InlineData("grebmar", "jaws-of-the-kennel")]
    public void MarksCanBeLeftFromTheCentreAtTheUnboostedRun(string key, string id)
    {
        var mark = Boss(key).Pattern(id)!.Attack;
        Assert.True(mark.IsMark);Assert.False(mark.IsMelee);
        Assert.InRange((mark.MarkRadius + .45f) / Run, .1f, mark.MarkSeconds * .6f);
        // Successive marks overlap in time: walking out of one has to be a run, not a step and a stop.
        Assert.True(mark.BurstInterval < mark.MarkSeconds);
    }

    [Fact]
    public void EveryPackRankLeavesAGapAndTheNextRankFillsIt()
    {
        var pattern = Boss("grebmar").Pattern("loose-the-pack")!;
        var a = pattern.Attack;
        float body = a.ProjectileRadius + .4f;
        float[] Rank(int rank) => Enumerable.Range(0, pattern.FanCount).Select(i => ProjectileFan.LaneOffset(i, pattern.FanCount, a.LaneSpacing, rank)).ToArray();
        float[] first = Rank(0), second = Rank(1);
        Assert.Contains(first, x => Math.Abs(x) < body); // standing still is hit
        float gap = a.LaneSpacing * .5f;
        Assert.All(first, x => Assert.True(Math.Abs(x - gap) > body)); // half a lane aside is not
        Assert.Contains(second, x => Math.Abs(x - gap) < body); // and it has to be left again
        Assert.True(a.GroundOnly); // or jumped
    }

    [Fact]
    public void ValidationRejectsAnInescapableMarkAndAWallWithoutGaps()
    {
        static void Reject(string id, string field, double value)
        {
            var json = System.Text.Json.Nodes.JsonNode.Parse(RepoData.Read("data/encounters/grebmar.json"))!;
            json["patterns"]!.AsArray().Single(p => p!["id"]!.GetValue<string>() == id)!["attack"]![field] = value;
            Assert.Throws<InvalidDataException>(() => Encounter.Load(json.ToJsonString()));
        }
        Assert.Empty(Boss("grebmar").Validate());
        Reject("jaws-of-the-kennel", "markRadius", 9);
        Reject("jaws-of-the-kennel", "markSeconds", .2);
        Reject("loose-the-pack", "laneSpacing", 1.5);
        Reject("loose-the-pack", "leadFactor", 1.4);
    }
}
