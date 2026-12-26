using Fps.Core.Enemies;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Episode;

public class CampaignRewindTests
{
    [Fact]
    public void RepeatDeathsRestoreBossIdentityNextDropSecretsAndKeys()
    {
        var run = new RunState(7, WeaponTable.Load(RepoData.Read("data/game/weapons.json")));
        run.CountKill("boss:gerstahn");
        run.BossDefeated();
        run.GiveKey("prison-cell-key");
        run.DiscoverSecret("first");
        var checkpoint = run.Save();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Assert.True(run.DiscoverSecret("second"));
            Assert.True(run.GiveKey("shadowforge-torch"));
            run.CountKill("boss:roccor");
            Assert.Equal(run.DropOrder[1], run.BossDefeated());
            run.Restore(checkpoint);
            Assert.True(run.Defeated("gerstahn"));
            Assert.False(run.Defeated("roccor"));
            Assert.Equal("prison-cell-key", Assert.Single(run.Keys));
            Assert.Equal(1, run.BossesDefeated);
            Assert.Equal(1, run.Kills);
            Assert.Equal(1, run.SecretsFound);
        }
    }

    [Fact]
    public void ArsenalRecoveryAndPaidShotRewindTogether()
    {
        var table = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        var run = new RunState(7, table);
        var arsenal = new Arsenal(table.ForItems(run.DisplayFor));
        run.EquipStartingLoadout(arsenal);
        var trigger = new ArsenalInput(false, true, false);
        Assert.False(Assert.Single(arsenal.Tick(trigger, Tick.Seconds)).Empty);
        float time = arsenal.CooldownRemaining(ModeSlot.Secondary);
        var checkpoint = arsenal.Save();
        for (int i = 0; i < 120; i++) arsenal.Tick(ArsenalInput.None, Tick.Seconds);
        arsenal.Give("axe");
        arsenal.Restore(checkpoint);
        Assert.Equal(time, arsenal.CooldownRemaining(ModeSlot.Secondary));
        Assert.Empty(arsenal.Tick(trigger, Tick.Seconds));
        Assert.Equal(10, arsenal.Ammo(AmmoKind.Shot));
        Assert.DoesNotContain("axe", arsenal.Held);
    }

    [Fact]
    public void RewoundWindupFiresOnSameTickAndCopiesDoNotShareState()
    {
        var roster = EnemyRoster.Load(RepoData.Read("data/game/roster.json"));
        var brain = new EnemyBrain(roster.Find("bloodhound")!, 42);
        var p = new Perception(1,true,true,null,true);
        for (int i=0; i<120 && brain.State!=BrainState.Tell; i++) brain.Step(p,Tick.Seconds);
        Assert.Equal(BrainState.Tell,brain.State);
        brain.Step(p, Tick.Seconds);
        var saved = brain.Copy();
        int FireTick(EnemyBrain actor)
        {
            for (int i=1; i<120; i++)
                if (actor.Step(p,Tick.Seconds).Contains(BrainEvent.Fired)) return i;
            return -1;
        }
        int expected = FireTick(brain);
        Assert.True(expected>0);
        brain.Hit(999,ShotArchetype.Burst);
        Assert.Equal(expected,FireTick(saved.Copy()));
        Assert.Equal(expected,FireTick(saved.Copy()));
        Assert.Equal(BrainState.Tell,saved.State);
    }

    [Fact]
    public void SteppedSweepIncludesBothEdgesAndCentersASingleShot()
    {
        Assert.Equal(0,ProjectileFan.SweepRadians(0,1,90));
        Assert.Equal(-MathF.PI/4,ProjectileFan.SweepRadians(0,5,90),5);
        Assert.Equal(0,ProjectileFan.SweepRadians(2,5,90));
        Assert.Equal(MathF.PI/4,ProjectileFan.SweepRadians(4,5,90),5);
    }
}
