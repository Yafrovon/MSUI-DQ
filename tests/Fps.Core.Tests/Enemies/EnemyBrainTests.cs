using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Enemies;

public class EnemyBrainTests
{
    private static readonly EnemyRoster Roster = EnemyRoster.Load(RepoData.Read("data/game/roster.json"));

    private static EnemyBrain Brain(string id, int seed = 1) => new(Roster.Find(id)!, seed);

    private static List<BrainEvent> Run(EnemyBrain b, Perception p, float seconds)
    {
        var events = new List<BrainEvent>();
        int ticks = (int)MathF.Round(seconds * Tick.Hz);
        for (int i = 0; i < ticks; i++) events.AddRange(b.Step(p, Tick.Seconds));
        return events;
    }

    private static Perception At(float distance, bool see = true, float? ally = null) => new(distance, see, true, ally, true);

    [Fact]
    public void OpeningGuardPursuesAcrossTheHallButNotThroughWalls()
    {
        var b = Brain("anvilrage-guardsman"); // DEC-089
        Run(b, At(120f, see: false), 0.5f);
        Assert.Equal(BrainState.Idle, b.State);
        Run(b, At(18f, see: false), .5f);
        Assert.Equal(BrainState.Idle, b.State);
        var events = b.Step(At(75f), Tick.Seconds);
        Assert.Contains(BrainEvent.Woke, events);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
        Assert.Equal("Run", b.Intent.Clip);
    }

    [Fact]
    public void AnExplicitEncounterSightRangeStillApplies()
    {
        var b = new EnemyBrain(Roster.Find("anvilrage-guardsman")! with { DetectionRange = 25 }, 1);
        Run(b, At(60), .5f);
        Assert.Equal(BrainState.Idle, b.State);
        Assert.Contains(BrainEvent.Woke, b.Step(At(24), Tick.Seconds));
    }

    [Fact]
    public void WakesBySound()
    {
        var b = Brain("anvilrage-reservist");
        Run(b, At(35f, see: false), 0.2f);
        Assert.Equal(BrainState.Idle, b.State);
        b.Alert();
        Assert.Equal(BrainState.Chase, b.State);
    }

    [Fact]
    public void MeleeTellPrecedesTheHitByTheRowsTell()
    {
        // ENEMY-03: the fire moment comes no sooner than tellSeconds after the tell starts.
        var b = Brain("anvilrage-guardsman");
        float tellAt = -1f, firedAt = -1f, t = 0f;
        for (int i = 0; i < 240; i++)
        {
            foreach (var e in b.Step(At(1.5f), Tick.Seconds))
            {
                if (e == BrainEvent.TellStarted && tellAt < 0f) tellAt = t;
                if (e == BrainEvent.Fired && firedAt < 0f) firedAt = t;
            }
            t += Tick.Seconds;
        }
        Assert.True(tellAt >= 0f && firedAt > tellAt);
        Assert.True(firedAt - tellAt >= 0.5f - Tick.Seconds, $"tell {tellAt:F3} fired {firedAt:F3}");
        Assert.True(b.Intent.Move == MoveMode.None || b.State == BrainState.Chase);
    }

    [Fact]
    public void MeleeClosesWhenOutOfReachAndStandsStillDuringTheTell()
    {
        var b = Brain("bloodhound");
        Run(b, At(10f), 0.1f);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
        Assert.Equal("Run", b.Intent.Clip);
        b.Step(At(1.0f), Tick.Seconds);
        Assert.Equal(BrainState.Tell, b.State);
        Assert.Equal(MoveMode.None, b.Intent.Move);
        Assert.True(b.Intent.Face);
    }

    [Fact]
    public void CasterHoldsTheBandAndFiresFromIt()
    {
        // ENEMY-06: 10–20 yd; closes when farther, backs off when nearer, fires when in band with sight.
        var b = Brain("fireguard");
        b.Alert(); // 30 yd is beyond its 20 yd detection range; a shot woke it
        Run(b, At(30f), 0.1f);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
        // Inside the band it backs off; it may still cast while doing so (a rushed caster is not helpless).
        bool backedOff = false;
        for (int i = 0; i < 90; i++) { b.Step(At(5f), Tick.Seconds); backedOff |= b.Intent.Move == MoveMode.Away; } // a cast (0.6 s) and its recovery (0.3 s) may come first
        Assert.True(backedOff);
        var events = Run(b, At(15f), b.Row.Attack.CadenceSeconds+b.Row.Attack.TellSeconds+.5f);
        Assert.Contains(BrainEvent.TellStarted, events);
        Assert.Contains(BrainEvent.Fired, events);
        Assert.True(b.Shots >= 2);
        // No sight: it repositions instead of casting.
        var b2 = Brain("fireguard");
        b2.Alert();
        var blind = Run(b2, At(15f, see: false), 1.5f);
        Assert.DoesNotContain(BrainEvent.Fired, blind);
        Assert.Equal(MoveMode.Toward, b2.Intent.Move);
    }

    [Fact]
    public void GunnerFiresABurstOfThreeAfterTheAimPose()
    {
        var b = Brain("anvilrage-officer");
        var events = Run(b, At(15f), 1.5f);
        Assert.Equal(3, events.Count(e => e == BrainEvent.Fired));
        Assert.Equal(1, events.Count(e => e == BrainEvent.TellStarted));
    }

    [Fact]
    public void PriorityFleesThePlayerAndHealsAHurtAlly()
    {
        var b = Brain("anvilrage-medic");
        Run(b, At(6f), 0.2f);
        Assert.Equal(BrainState.Flee, b.State);
        Assert.Equal(MoveMode.Away, b.Intent.Move);
        var events = Run(b, At(14f, ally: 8f), 1.0f);
        Assert.Contains(BrainEvent.TellStarted, events);
        Assert.Contains(BrainEvent.Fired, events); // the heal lands
        var noAlly = Run(Brain("anvilrage-medic", 2), At(14f), 2.0f);
        Assert.DoesNotContain(BrainEvent.Fired, noAlly); // no player attack (§5 Priority)
    }

    [Fact]
    public void ChargerDashesFromMidRangeThenSwings()
    {
        var b = Brain("anvilrage-warden");
        var events = Run(b, At(8f), 0.1f);
        Assert.Contains(BrainEvent.TellStarted,events);
        Assert.Equal(MoveMode.None,b.Intent.Move);
        events=Run(b,At(8f),.8f);
        Assert.Contains(BrainEvent.DashStarted, events);
        Assert.Equal(MoveMode.Dash, b.Intent.Move);
        Assert.Equal(2f, b.Intent.SpeedFactor, 3);
        var after = Run(b, At(1.5f), 1.0f);
        Assert.Contains(BrainEvent.TellStarted, after);
        Assert.Contains(BrainEvent.Fired, after);
        // The dash has a cooldown: at mid range again it walks instead.
        Run(b, At(8f), 0.5f);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
    }

    [Fact]
    public void ElementalDetonatesOnlyWhenTheTargetIsInsideTheBurst()
    {
        var b = Brain("twilight-emissary"); // range 6, tell 0.8
        Run(b, At(10f), 0.2f);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
        float t = 0f, tellAt = -1f, firedAt = -1f;
        for (int i = 0; i < 120; i++)
        {
            foreach (var e in b.Step(At(3f), Tick.Seconds)) { if (e == BrainEvent.TellStarted) tellAt = t; if (e == BrainEvent.Fired && firedAt < 0) firedAt = t; }
            t += Tick.Seconds;
        }
        Assert.True(firedAt - tellAt >= 0.8f - Tick.Seconds, $"{firedAt - tellAt:F3}");
    }

    [Fact]
    public void LightArchetypesFlinchOnThePainRollHeaviesOnlyToHeavyShots()
    {
        // ENEMY-04 with a pain chance of 1 to remove the roll from the check.
        var grunt = new EnemyBrain(Roster.Find("anvilrage-guardsman")! with { PainChance = 1f }, 1);
        grunt.Alert();
        Assert.False(grunt.Hit(10f, ShotArchetype.Hitscan));
        Assert.Equal(BrainState.Flinch, grunt.State);
        Assert.Equal("CombatWound", grunt.Step(At(5f), Tick.Seconds).Count == 0 ? grunt.Intent.Clip : grunt.Intent.Clip);
        var heavy = new EnemyBrain(Roster.Find("fireguard-destroyer")! with { PainChance = 1f }, 1);
        heavy.Alert();
        heavy.Hit(10f, ShotArchetype.Hitscan);
        Assert.NotEqual(BrainState.Flinch, heavy.State);
        heavy.Hit(10f, ShotArchetype.Rocket);
        Assert.Equal(BrainState.Flinch, heavy.State);
        var boss = new EnemyBrain(Roster.Find("anvilrage-marshal")! with { Archetype = EnemyArchetype.Boss, Health = 2000f, PainChance = 1f }, 1);
        boss.Alert();
        boss.Hit(10f, ShotArchetype.Rocket);
        Assert.NotEqual(BrainState.Flinch, boss.State);
    }

    [Fact]
    public void PainRollFlinchesAboutAsOftenAsThePainChance()
    {
        int flinches = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var b = new EnemyBrain(Roster.Find("bloodhound")! with { Health = 10000f }, seed); // pain 0.6
            b.Alert();
            b.Hit(1f, ShotArchetype.Hitscan);
            if (b.State == BrainState.Flinch) flinches++;
        }
        Assert.InRange(flinches, 95, 145);
    }

    [Fact]
    public void FlinchInterruptsTheTell()
    {
        var b = new EnemyBrain(Roster.Find("anvilrage-guardsman")! with { PainChance = 1f }, 1);
        Run(b, At(1.5f), 0.2f);
        Assert.Equal(BrainState.Tell, b.State);
        b.Hit(5f, ShotArchetype.Hitscan);
        Assert.Equal(BrainState.Flinch, b.State);
        var events = Run(b, At(1.5f), 0.3f);
        Assert.DoesNotContain(BrainEvent.Fired, events);
    }

    [Fact]
    public void DiesOnceAndStaysDead()
    {
        var b = Brain("anvilrage-reservist");
        Assert.True(b.Hit(100f, ShotArchetype.Hitscan));
        Assert.True(b.Dead);
        Assert.False(b.Hit(100f, ShotArchetype.Hitscan));
        var events = Run(b, At(1f), 0.5f);
        Assert.DoesNotContain(BrainEvent.Fired, events);
        Assert.Equal(MoveMode.None, b.Intent.Move);
    }

    [Fact]
    public void EnemyDamageNeverHurtsWakesFlinchesOrRetargetsAnyRole()
    {
        foreach(var row in Roster.Rows.Append(Roster.Rows[0] with {Archetype=EnemyArchetype.Boss,Health=3000}))
        foreach(var shot in new[]{ShotArchetype.Bolt,ShotArchetype.Rocket,ShotArchetype.Burst,ShotArchetype.Lob,ShotArchetype.Hitscan})
        {
            var brain=new EnemyBrain(row,1);float hp=brain.Health;
            Assert.False(brain.Hit(99999,shot,attackerId:42));
            Assert.Equal(hp,brain.Health);Assert.Equal(0,brain.TargetId);Assert.Equal(BrainState.Idle,brain.State);Assert.Equal(0,brain.Flinches);
            brain.Alert();brain.Hit(20,shot,attackerId:7);
            Assert.Equal(hp,brain.Health);Assert.Equal(0,brain.TargetId);
            brain.Hit(1,shot);Assert.Equal(hp-1,brain.Health); // player damage still works
        }
    }

    [Fact]
    public void FrostStatusesSlowAndFreezeStopsEverything()
    {
        // DEC-007: enemies only.
        var b = Brain("bloodhound");
        b.Alert();
        b.ApplyStatus(new StatusEffect { Kind = "Slow", Seconds = 2f, Factor = 0.5f });
        b.Step(At(10f), Tick.Seconds);
        Assert.Equal(1.1f * 0.5f, b.Intent.SpeedFactor, 3);
        b.ApplyStatus(new StatusEffect { Kind = "Freeze", Seconds = 1f, Factor = 0f });
        var events = Run(b, At(1f), 0.9f);
        Assert.Equal(MoveMode.None, b.Intent.Move);
        Assert.DoesNotContain(BrainEvent.Fired, events);
        Run(b, At(10f), 1.5f);
        Assert.Equal(1.1f, b.Intent.SpeedFactor, 3);
        Assert.Equal(MoveMode.Toward, b.Intent.Move);
    }
}
