using System.Numerics;
using Fps.Core.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Encounters;
using Xunit;
namespace Fps.Core.Tests.Weapons;
public class HeadshotTests
{
    [Fact] public void BothHoundsUseAnimatedMuzzleCoverageAndKeepTheirBodyDamageBudget()
    {
        var roster=EnemyRoster.Load(RepoData.Read("data/game/roster.json"));
        foreach(int entry in new[]{8921,8922})
        {
            var row=roster.ByEntry(entry)!;
            Assert.Equal(17,row.HeadAttachment);Assert.NotNull(row.HeadOffset);
            Assert.InRange(row.HeadRadius,.35f,.5f);
            Assert.True(Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,Vector3.One,row.HeadRadius,true,true)>=row.Health);
            Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new Vector3(0,1,0),row.HeadRadius,true));
        }
        Assert.Equal(60,roster.ByEntry(8921)!.Health);
        Assert.Equal(30,roster.ByEntry(8922)!.Health);
    }
    [Fact] public void OpeningRowsTakeTwoFullBodyBlastsOrOneHeadBlast()
    {
        var roster=EnemyRoster.Load(RepoData.Read("data/game/roster.json"));
        var gun=WeaponTable.Load(RepoData.Read("data/game/weapons.json")).Find("starter-blunderbuss")!.Mode(ModeSlot.Primary)!;
        Assert.True(gun.CenterPellets);
        float blast=gun.DirectDamage;
        foreach(int entry in new[]{8889,8890,8891,8892,8912,8921})
        {
            var row=roster.ByEntry(entry)!;
            float head=Headshot.Damage(blast,Vector3.Zero,Vector3.UnitZ,Vector3.UnitZ*.4f,row.HeadRadius,true);
            Assert.Equal(2,MathF.Ceiling(row.Health/blast));Assert.Equal(1,MathF.Ceiling(row.Health/head));
        }
    }
    [Fact] public void ChestMissMagicDisabledAndDistantContinuationDoNotCrit()
    {
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,.5f,.4f),.38f,true));
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,0,.4f),.38f,false));
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,0,.4f),0,true));
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,0,2),.38f,true));
    }
    [Fact] public void PhysicalHeadContactSurvivesAnimationMovementButDoesNotGrantMagicOrBossCrits()
    {
        Assert.Equal(60,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,1,0),.28f,true,true));
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,1,0),.28f,false,true));
        Assert.Equal(30,Headshot.Damage(30,Vector3.Zero,Vector3.UnitZ,new(0,1,0),0,true,true));
    }
    [Fact] public void RoccorSchedulesAllThreeAtFullHealth()
    {
        var e=Encounter.Load(RepoData.Read("data/encounters/roccor.json"));var r=new EncounterRunner(e);r.Wake();
        var casts=new HashSet<string>();
        for(int i=0;i<600;i++)foreach(var c in r.Step(Tick.Seconds))if(c.Event==EncounterEvent.Cast)casts.Add(c.Pattern!);
        Assert.Equal(e.Health,r.Health);Assert.Equal("p1",r.PhaseId);
        Assert.Contains("flame-shock",casts);Assert.Contains("charge-detonation",casts);Assert.Contains("ground-tremor",casts);
    }
    [Fact] public void SwordArcsWaitAfterIdleAndHaveAVisibleDodgeWindow()
    {
        var row=EnemyRoster.Load(RepoData.Read("data/game/roster.json")).Find("anvilrage-overseer")!;
        var secondary=row.SecondaryAttack!;Assert.True(secondary.GroundOnly);Assert.True(secondary.WaveSpeed>0);Assert.True(secondary.TellSeconds>=.8f);
        var castTicks=new HashSet<int>();
        for(int seed=0;seed<8;seed++)
        {
            var b=new EnemyBrain(row,seed);
            for(int i=0;i<1200;i++)b.Step(new Perception(15,false,true,null,true),Tick.Seconds);
            int fired=-1;
            for(int i=0;i<600;i++)if(b.Step(new Perception(15,true,true,null,true),Tick.Seconds).Contains(BrainEvent.Fired)&&b.CurrentAttack==secondary){fired=i;break;}
            Assert.InRange(fired,180,400);castTicks.Add(fired);
        }
        Assert.True(castTicks.Count>1);
    }
}
