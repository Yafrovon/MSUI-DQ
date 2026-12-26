using Fps.Core.Encounters;
using Xunit;
namespace Fps.Core.Tests.Encounters;
public class RingEventTests
{
    [Fact]
    public void EightOwnSummonsMustDieBeforeChampionAndResetReplaysSeed()
    {
        int[] entries={8925,8926,8927,8928,8933,8932};
        var r=new RingEvent(7,entries,6);r.Begin();
        var waves=r.Step(31,0,false);
        var summons=waves.Where(c=>c.Action==RingAction.Summon).Select(c=>c.Value).ToArray();
        Assert.Equal(8,summons.Length);Assert.All(summons,e=>Assert.Contains(e,entries));
        Assert.Empty(r.Step(20,1,false).Where(c=>c.Action==RingAction.SummonChampion));
        Assert.Single(r.Step(8.1f,0,false).Where(c=>c.Action==RingAction.SummonChampion));
        Assert.Empty(r.Step(1,0,false));
        Assert.Contains(r.Step(1,0,true),c=>c.Action==RingAction.Complete);
        int champion=r.ChampionIndex;r.Reset();r.Begin();
        Assert.Equal(champion,r.ChampionIndex);
        Assert.Equal(summons,r.Step(31,0,false).Where(c=>c.Action==RingAction.Summon).Select(c=>c.Value));
    }
}
