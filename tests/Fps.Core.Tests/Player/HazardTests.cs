using Fps.Core.Enemies;
using Fps.Core.Player;
using Xunit;
namespace Fps.Core.Tests.Player;
public class HazardTests
{
    [Fact]
    public void LavaDealsThirtyPerSecondWithoutTickRoundingAndStopsOnExit()
    {
        var lava=new LavaContact();
        Assert.Equal(90,Enumerable.Range(0,180).Sum(_=>lava.Step(true,1f/60)));
        Assert.Equal(0,lava.Step(false,1));
        Assert.Equal(0,lava.Step(true,1f/60));
    }
    [Fact]
    public void GroundTremorCanBeJumpedAndOrdinaryBurstCannot()
    {
        var tremor=new EnemyAttack { Archetype="Burst",GroundOnly=true };
        Assert.False(tremor.AffectsGroundState(false));
        Assert.True(tremor.AffectsGroundState(true));
        Assert.True((tremor with { GroundOnly=false }).AffectsGroundState(false));
    }
}
