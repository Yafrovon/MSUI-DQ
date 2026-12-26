using Fps.Core.Encounters;
using Xunit;

namespace Fps.Core.Tests.Encounters;

public class EncounterTests
{
    private static readonly Encounter Gerstahn = Encounter.Load(RepoData.Read("data/encounters/gerstahn.json"));

    private static List<EncounterCue> Run(EncounterRunner r, float seconds)
    {
        var cues = new List<EncounterCue>();
        int ticks = (int)MathF.Round(seconds * Tick.Hz);
        for (int i = 0; i < ticks; i++) cues.AddRange(r.Step(Tick.Seconds));
        return cues;
    }

    [Fact]
    public void GerstahnLoadsWithThreePhasesAndHerFourRealSpells()
    {
        // ENC-01: the source script is named; every pattern uses a spell the template lists (14032, 14033, 13704, 12040).
        Assert.Equal(9018, Gerstahn.PrimaryEntry);
        Assert.Equal(3, Gerstahn.Phases.Length);
        var spells = Gerstahn.Patterns.Select(p => p.Attack.SpellId).ToHashSet();
        Assert.Subset(new HashSet<int> { 14032, 14033, 13704, 12040 }, spells);
        Assert.Contains("boss_high_interrogator_gerstahn", Gerstahn.Source.Script);
        Assert.NotEmpty(Gerstahn.Source.Timers);
    }

    [Fact]
    public void PhasesFollowHealthAndEachAddsOnePattern()
    {
        // ENC-02: P1 on wake, P2 below 66 % adds the scream, P3 below 33 % shields and speeds up.
        var r = new EncounterRunner(Gerstahn);
        r.Wake();
        var first = Run(r, 2f);
        Assert.Contains(first, c => c.Event == EncounterEvent.Woke);
        Assert.Contains(first, c => c.Event == EncounterEvent.PhaseStarted && c.Phase == "p1");
        Assert.Contains(first, c => c.Event == EncounterEvent.Cast && c.Pattern == "mana-burn-fan"); // initial delay 1.5 s
        Assert.DoesNotContain(first, c => c.Event == EncounterEvent.Cast && c.Pattern == "psychic-scream");
        r.Hit(Gerstahn.Health * 0.4f);
        var second = Run(r, 4f);
        Assert.Contains(second, c => c.Event == EncounterEvent.PhaseStarted && c.Phase == "p2" && c.Say is not null);
        Assert.Contains(second, c => c.Event == EncounterEvent.Cast && c.Pattern == "psychic-scream");
        Assert.DoesNotContain(second, c => c.Event == EncounterEvent.ClosetReleased);
        r.Hit(Gerstahn.Health * 0.35f);
        var third = Run(r, 0.5f);
        Assert.Contains(third, c => c.Event == EncounterEvent.PhaseStarted && c.Phase == "p3");
        Assert.DoesNotContain(third, c => c.Event == EncounterEvent.InvulnerabilityStarted);
        Assert.DoesNotContain(third, c => c.Event == EncounterEvent.ClosetReleased);
        Assert.False(r.Invulnerable);
        Assert.Equal(3, r.PhaseLog.Count);
    }

    [Fact]
    public void FirstBossTakesFortyLandedStartingWandShotsWithoutAForcedWait()
    {
        var r=new EncounterRunner(Gerstahn);r.Wake();
        for(int shot=1;shot<=40;shot++)
        {Assert.Equal(shot==40,r.Hit(10));Run(r,.4f);Assert.False(r.Invulnerable);}
        Assert.True(r.Dead);
    }

    [Fact]
    public void CadenceMultiplierSpeedsUpTheLastPhase()
    {
        var r1 = new EncounterRunner(Gerstahn);
        r1.Wake();
        int castsP1 = Run(r1, 30f).Count(c => c.Event == EncounterEvent.Cast && c.Pattern == "mana-burn-fan");
        var r3 = new EncounterRunner(Gerstahn);
        r3.Wake();
        r3.Hit(Gerstahn.Health * 0.7f);
        Run(r3, 6.5f); // through the shield
        int castsP3 = Run(r3, 30f).Count(c => c.Event == EncounterEvent.Cast && c.Pattern == "mana-burn-fan");
        Assert.True(castsP3 > castsP1, $"{castsP3} vs {castsP1}");
    }

    [Fact]
    public void ResetAfterADeathInsideStartsTheFightOver()
    {
        // ENC-08 / DEC-041: dying inside the arena resets the encounter: full health, asleep, no phase, timers cleared; the log stays for the evidence.
        var r = new EncounterRunner(Gerstahn);
        r.Wake();
        r.Hit(Gerstahn.Health * 0.5f);
        Run(r, 5f);
        Assert.Equal("p2", r.PhaseId);
        r.Reset();
        Assert.False(r.Woke);
        Assert.Equal(Gerstahn.Health, r.Health);
        Assert.Null(r.PhaseId);
        Assert.False(r.Invulnerable);
        Assert.Equal(1, r.Resets);
        Assert.Empty(Run(r, 3f)); // asleep: no cues until woken again
        r.Wake();
        var again = Run(r, 2.5f);
        Assert.Contains(again, c => c.Event == EncounterEvent.PhaseStarted && c.Phase == "p1");
        Assert.Contains(again, c => c.Event == EncounterEvent.Cast && c.Pattern == "mana-burn-fan");
        Assert.Equal(3, r.PhaseLog.Count); // p1, p2, then p1 again after the reset: the log is the evidence trail
    }

    [Fact]
    public void DiesOnceAndNeverFlinches()
    {
        var r = new EncounterRunner(Gerstahn);
        r.Wake();
        Assert.False(r.Hit(10f));
        Assert.True(r.Hit(10000f));
        Assert.True(r.Dead);
        Assert.Contains(r.Step(Tick.Seconds), c => c.Event == EncounterEvent.Died);
        Assert.False(r.Hit(10f));
        Assert.Empty(Run(r, 1f));
    }

    [Fact]
    public void ValidatorRejectsAOnePhaseBossAndAnUntelegraphedPattern()
    {
        var one = new Encounter { Key = "x", PrimaryEntry = 1, Health = 3000, Source = new EncounterSource { Script = "s", Path = "p" }, Phases = new[] { new EncounterPhase { Id = "p1" } } };
        Assert.Contains(one.Validate(), p => p.Contains("ENC-02"));
        var fast = Gerstahn.Patterns[0] with { Attack = Gerstahn.Patterns[0].Attack with { TellSeconds = 0.2f } };
        var bad = new Encounter { Key = "x", PrimaryEntry = 9018, Health = 3000, Source = Gerstahn.Source, Patterns = new[] { fast }, Phases = Gerstahn.Phases };
        Assert.Contains(bad.Validate(), p => p.Contains("tell"));
    }
}
