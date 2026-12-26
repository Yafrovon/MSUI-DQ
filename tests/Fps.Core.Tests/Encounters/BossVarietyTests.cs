using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Xunit;
namespace Fps.Core.Tests.Encounters;
public class BossVarietyTests
{
    [Fact]
    public void SpecialsDeclareFormsForWindupAndDashContact()
    {
        var forms = new HashSet<SpellForm>();
        var rooms = Fps.Core.Episode.Episode.Load(RepoData.Read("data/episodes/ep1.json")).Rooms;
        foreach (var room in rooms.Where(r => r.Encounter != null))
        {
            var encounter = Encounter.Load(RepoData.Read($"data/encounters/{room.Encounter}.json"));
            foreach (var boss in encounter.Champions.Prepend(encounter))
            foreach (var pattern in boss.Patterns)
            {
                for (EnemyAttack? a = pattern.Attack; a != null; a = a.AfterDash)
                {
                    Assert.True(a.Signature != SpellForm.None && Enum.IsDefined(a.Signature),
                        $"{boss.Name} {pattern.Id} missing signature");
                    forms.Add(a.Signature);
                }
            }
        }
        Assert.Equal(Enum.GetValues<SpellForm>().Length - 1, forms.Count);
    }

    [Fact]
    public void EveryVariantReleasesItsPatternsAndHasADistinctKitAndDelivery()
    {
        var rooms = Fps.Core.Episode.Episode.Load(RepoData.Read("data/episodes/ep1.json")).Rooms;
        var signatures = new HashSet<string>();
        foreach (var room in rooms.Where(r=>r.Encounter!=null))
        {
            var entry = Encounter.Load(RepoData.Read($"data/encounters/{room.Encounter}.json"));
            foreach (var boss in entry.Champions.Length>0 ? entry.Champions : new[]{entry})
            {
                Assert.Empty(boss.Validate());
                Assert.True(boss.Patterns.Length>=2,boss.Name);
                var signature = string.Join("|", boss.Patterns.Select(p=>
                    $"{p.Attack.SpellId}/{p.Attack.Shot}/{p.FanCount}/{p.FanDegrees}/{p.Attack.SweepDegrees}/{p.Attack.WaveSpeed}"));
                Assert.True(signatures.Add(signature),boss.Name);
                foreach (var pattern in boss.Patterns)
                {
                    Assert.Contains(boss.Phases,p=>p.Patterns.Contains(pattern.Id));
                    var brain = new EnemyBrain(new EnemyRow { Archetype=EnemyArchetype.Boss, Health=boss.Health, Attack=boss.Melee },7);
                    Assert.True(brain.BeginAttack(pattern.Attack));
                    var view = new Perception(10,true,true,null,true);
                    int shots = 0;
                    for(int i=0; i<600 && shots==0; i++)
                        if (brain.Step(view,Tick.Seconds).Contains(BrainEvent.Fired)) shots++;
                    Assert.True(shots>0,boss.Name+" "+pattern.Id);
                }
            }
        }
        Assert.Equal(34,signatures.Count);
    }

    [Fact]
    public void OpeningWingAndRingChampionsOpenWithTwoDifferentDodgeResponses()
    {
        var bosses=new[]{"gerstahn","roccor","grebmar"}.Select(id=>Encounter.Load(RepoData.Read($"data/encounters/{id}.json")))
            .Concat(Encounter.Load(RepoData.Read("data/encounters/ring-of-law.json")).Champions);
        foreach(var boss in bosses)
        {
            Assert.Empty(boss.Validate());
            var attacks=boss.Phases[0].Patterns.Select(id=>boss.Pattern(id)!.Attack).ToArray();
            Assert.True(attacks.Length>=2,boss.Name);
            Assert.True(attacks.Select(a=>(a.Shot,a.WaveSpeed>0)).Distinct().Count()>=2,boss.Name);
        }
    }
    [Fact]
    public void RoccorChargeStopsAndGivesFullStationaryEscapeCountdown()
    {
        var boss=Encounter.Load(RepoData.Read("data/encounters/roccor.json"));
        var attack=boss.Pattern("charge-detonation")!.Attack;
        var brain=new EnemyBrain(new EnemyRow{Archetype=EnemyArchetype.Boss,Health=boss.Health,SpeedFactor=boss.SpeedFactor,Attack=boss.Melee},1);
        Assert.True(brain.BeginAttack(attack));
        var perception=new Perception(20,true,true,null,true);
        for(int i=0;i<60 && brain.State!=BrainState.Dash;i++)
            Assert.DoesNotContain(BrainEvent.Fired,brain.Step(perception,Tick.Seconds));
        Assert.Equal(BrainState.Dash,brain.State);
        Assert.Contains(BrainEvent.TellStarted,brain.Step(perception with{DashArrived=true},Tick.Seconds));
        Assert.Equal(attack.AfterDash,brain.CurrentAttack);
        Assert.Equal(MoveMode.None,brain.Intent.Move);
        Assert.False(brain.BeginAttack(boss.Pattern("flame-shock")!.Attack));
        float time=0;
        while(time+Tick.Seconds<attack.AfterDash!.TellSeconds)
        {Assert.DoesNotContain(BrainEvent.Fired,brain.Step(perception,Tick.Seconds));time+=Tick.Seconds;Assert.Equal(MoveMode.None,brain.Intent.Move);}
        bool fired=false;for(int i=0;i<3;i++)fired|=brain.Step(perception,Tick.Seconds).Contains(BrainEvent.Fired);
        Assert.True(fired);
        // Even the0% setting clears radius+player capsule after turning on arrival.
        Assert.True(9*attack.AfterDash.TellSeconds>attack.AfterDash.Range+.45f);
        // Include actual Quake deceleration/reversal from running toward the boss.
        var movement=new Fps.Core.Movement.MovementState(new System.Numerics.Vector3(0,0,9),true);
        var position=System.Numerics.Vector3.Zero;
        for(int i=0;i<(int)(attack.AfterDash.TellSeconds*60);i++)
        {
            movement=Fps.Core.Movement.QuakeMovement.Step(movement,new(1,0,0,false),Tick.Seconds,Fps.Core.Movement.MovementTuning.Default);
            position+=movement.Velocity*Tick.Seconds;
        }
        Assert.True(-position.Z>attack.AfterDash.Range+.45f);
        Assert.True(attack.AfterDash.AffectsGroundState(false));
        brain.Reset();Assert.Equal(BrainState.Idle,brain.State);Assert.Equal(boss.Melee,brain.CurrentAttack);
    }
    [Fact]
    public void RoccorOpensWithThreeSecondFireballsAndSourceHeavySupport()
    {
        var boss=Encounter.Load(RepoData.Read("data/encounters/roccor.json"));
        var fire=boss.Pattern("flame-shock")!;
        Assert.Equal(3,fire.CadenceSeconds);Assert.Equal(ShotArchetype.Rocket,fire.Attack.Shot);
        Assert.True(fire.Attack.Range>=60);Assert.True(fire.Attack.SplashRadius>=4);
        var row=EnemyRoster.Load(RepoData.Read("data/game/roster.json")).Find("fireguard")!;
        Assert.InRange((int)Math.Ceiling(row.Health/30),8,10);
        Assert.Equal(15242,row.Attack.SpellId);Assert.True(row.Attack.HoldMin>=10);Assert.InRange(row.Attack.ProjectileSpeed,8,12);
    }
}
