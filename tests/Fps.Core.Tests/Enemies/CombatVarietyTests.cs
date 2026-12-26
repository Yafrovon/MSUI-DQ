using Fps.Core.Enemies;
using Xunit;
namespace Fps.Core.Tests.Enemies;
public class CombatVarietyTests
{
    [Fact]
    public void MovingFrontDoesNotHitTheWholeRadiusAtLaunch()
    {
        var wave=new RadialWave(10,20);wave.Step(.1f);
        Assert.False(wave.Crossed(8,8));
        for(int i=0;i<7;i++)wave.Step(.1f);
        Assert.True(wave.Crossed(8,8));
        wave.Step(.2f);wave.Step(.1f);Assert.False(wave.Crossed(8,8));
    }
    [Fact]
    public void BossWithCastingBandHoldsDistanceAndStopsToTell()
    {
        var b=new EnemyBrain(new EnemyRow{Health=400,SpeedFactor=.45f,DetectionRange=12,Archetype=EnemyArchetype.Boss,Attack=new EnemyAttack{Archetype="Burst",ArcDegrees=120,Range=2,HoldMin=8,HoldMax=13}},1);
        b.Alert();b.Step(new Perception(10,true,true,null,true),1f/60);
        Assert.Equal(MoveMode.None,b.Intent.Move);
        b.Step(new Perception(5,true,true,null,true),1f/60);Assert.Equal(MoveMode.Away,b.Intent.Move);
        b.BeginAttack(new EnemyAttack{Archetype="Bolt",TellSeconds=1,Damage=10,ProjectileSpeed=14,Range=30});
        Assert.Equal(MoveMode.None,b.Intent.Move);
    }
    [Fact]
    public void SecondaryProjectileIsTelegraphedAndPrimaryReturnsAfterward()
    {
        var primary=new EnemyAttack{Archetype="Burst",ArcDegrees=120,Range=2,TellSeconds=.8f};
        var extra=new EnemyAttack{Archetype="Bolt",SpellId=14030,Range=24,TellSeconds=.9f,CadenceSeconds=6};
        var b=new EnemyBrain(new EnemyRow{Health=140,SpeedFactor=.8f,Archetype=EnemyArchetype.Charger,Attack=primary,SecondaryAttack=extra},1);b.Alert();
        for(int i=0;i<305 && b.CurrentAttack!=extra;i++)b.Step(new Perception(10,true,true,null,true),1f/60);
        Assert.Equal(extra,b.CurrentAttack);Assert.Equal(BrainState.Tell,b.State);Assert.Equal(0,b.Shots);
        for(int i=0;i<80;i++)b.Step(new Perception(10,true,true,null,true),1f/60);
        Assert.Equal(primary,b.CurrentAttack);Assert.Equal(1,b.Shots);
    }
}
