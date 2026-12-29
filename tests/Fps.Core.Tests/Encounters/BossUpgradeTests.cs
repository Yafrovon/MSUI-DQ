using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Xunit;
namespace Fps.Core.Tests.Encounters;

public class BossUpgradeTests
{
    [Fact]
    public void RadialVolleyHas24DistinctDirectionsAndFixed15SecondCadenceAcrossPhases()
    {
        var e=Encounter.Load(RepoData.Read("data/encounters/roccor.json"));
        var p=e.Pattern("boulder-burst")!;
        Assert.Equal(24,p.FanCount);Assert.Equal(360,p.FanDegrees);
        var angles=Enumerable.Range(0,24).Select(i=>ProjectileFan.YawRadians(i,24,360)).ToArray();
        Assert.Equal(24,angles.Distinct().Count());
        for(int i=1;i<24;i++)Assert.InRange(angles[i]-angles[i-1],.2617f,.2619f);
        foreach(float damage in new[]{0f,e.Health*.5f,e.Health*.8f})
        {
            var runner=new EncounterRunner(e);runner.Wake();if(damage>0)runner.Hit(damage);
            var times=new List<float>();
            for(int i=0;i<60*61;i++)foreach(var cue in runner.Step(Tick.Seconds))
                if(cue.Event==EncounterEvent.Cast && cue.Pattern==p.Id)times.Add(runner.Elapsed);
            Assert.Equal(4,times.Count);Assert.InRange(times[0],14.99f,15.05f);
            for(int i=1;i<times.Count;i++)Assert.InRange(times[i]-times[i-1],14.99f,15.04f);
        }
    }
    [Fact]
    public void RoccorRequiresBothKillAndStaff()
    {
        var e=Encounter.Load(RepoData.Read("data/encounters/roccor.json"));
        Assert.Equal("gerstahn",e.ActivateAfterEncounter);
        foreach (bool kill in new[]{false,true})
        foreach (bool staff in new[]{false,true})
            Assert.Equal(kill && staff, e.Unlocked(key => key=="gerstahn" && kill, [],staff));
    }

    [Fact]
    public void EveryEncounterIsReachableAndIndividuallyRequiredBeforeDagran()
    {
        var rooms = Fps.Core.Episode.Episode.Load(RepoData.Read("data/episodes/ep1.json")).Rooms;
        var bosses = rooms.Where(r => r.Encounter != null).Select(r => r.Encounter!).ToArray();
        Assert.Equal(29,bosses.Distinct().Count());
        Assert.Equal("dagran",bosses.Last());
        var defeated = new HashSet<string>();
        foreach (string key in bosses)
        {
            var e=Encounter.Load(RepoData.Read($"data/encounters/{key}.json"));
            Assert.Equal(key,e.Key);
            Assert.True(e.Unlocked(defeated.Contains,bosses,true),key);
            if (key == "dagran")
                foreach (string missing in defeated)
                    Assert.False(e.Unlocked(k => k!=missing,bosses,true),missing);
            defeated.Add(key);
        }
    }
    [Fact]
    public void WhirlwindHasFullTellSixPulsesMovementAndCannotBeInterruptedByVolley()
    {
        var e=Encounter.Load(RepoData.Read("data/encounters/grebmar.json"));
        var spin=e.Pattern("whirlwind")!.Attack;
        var brain=new EnemyBrain(new EnemyRow{Health=e.Health,Archetype=EnemyArchetype.Boss,Attack=e.Melee},7);
        var view=new Perception(10,true,true,null,true);
        Assert.True(brain.BeginAttack(spin));
        var fired=new List<float>();bool moved=false;
        for(int i=1;i<240;i++)
        {
            var events=brain.Step(view,Tick.Seconds);
            if(events.Contains(BrainEvent.Fired))fired.Add(i*Tick.Seconds);
            if(brain.State==BrainState.Fire){Assert.False(brain.BeginAttack(e.Pattern("loose-the-pack")!.Attack));moved|=brain.Intent.Move==MoveMode.Toward;}
        }
        Assert.Equal(6,fired.Count);Assert.InRange(fired[0],1f,1.04f);Assert.True(moved);
        Assert.InRange(fired[^1]-fired[0],1.74f,1.86f);
        brain.Reset();Assert.Equal(e.Melee,brain.CurrentAttack);Assert.Equal(BrainState.Idle,brain.State);
    }
}
