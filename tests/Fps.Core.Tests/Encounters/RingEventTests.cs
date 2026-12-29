using Fps.Core.Encounters;
using Xunit;
namespace Fps.Core.Tests.Encounters;
public class RingEventTests
{
    private static readonly int[] Entries={8925,8926,8927,8928,8933,8932};

    [Fact]
    public void EightOwnSummonsMustDieBeforeBothChampionsAndResetReplaysSeed()
    {
        var r=new RingEvent(7,Entries,6);r.Begin();
        var waves=r.Step(31,0,0);
        var summons=waves.Where(c=>c.Action==RingAction.Summon).Select(c=>c.Value).ToArray();
        Assert.Equal(8,summons.Length);Assert.All(summons,e=>Assert.Contains(e,Entries));
        Assert.DoesNotContain(r.Step(20,1,0),c=>c.Action==RingAction.SummonChampion);
        var first=Assert.Single(r.Step(8.1f,0,0),c=>c.Action==RingAction.SummonChampion);
        Assert.Equal(r.Champions[0],first.Value);
        Assert.Empty(r.Step(1,0,0));
        var second=Assert.Single(r.Step(RingEvent.SecondChampionSeconds,0,0),c=>c.Action==RingAction.SummonChampion);
        Assert.Equal(r.Champions[1],second.Value);
        // One death is not the victory.
        Assert.Empty(r.Step(1,0,1));
        Assert.Equal(RingState.Champion,r.State);
        Assert.Contains(r.Step(1,0,2),c=>c.Action==RingAction.Complete);
        var champions=r.Champions.ToArray();r.Reset();r.Begin();
        Assert.Equal(champions,r.Champions);
        Assert.Equal(summons,r.Step(31,0,0).Where(c=>c.Action==RingAction.Summon).Select(c=>c.Value));
    }

    [Fact]
    public void KillingTheFirstChampionInsideTheStaggerNeverSkipsTheSecond()
    {
        var r=new RingEvent(3,Entries,6);r.Begin();r.Step(31,0,0);r.Step(8.1f,0,0);
        var cues=new List<RingCue>();
        for(int i=0;i<600 && r.State!=RingState.Complete;i++)cues.AddRange(r.Step(Tick.Seconds,0,1));
        Assert.Single(cues,c=>c.Action==RingAction.SummonChampion);
        Assert.Equal(RingState.Champion,r.State);
    }

    [Fact]
    public void EverySeedDrawsTwoDifferentChampionsAndAllSixAppear()
    {
        var seen=new HashSet<int>();
        for(ulong seed=0;seed<400;seed++)
        {
            var pair=new RingEvent(seed,Entries,6).Champions;
            Assert.Equal(2,pair.Count);Assert.NotEqual(pair[0],pair[1]);
            Assert.All(pair,i=>Assert.InRange(i,0,5));
            seen.UnionWith(pair);
        }
        Assert.Equal(6,seen.Count);
    }
}
