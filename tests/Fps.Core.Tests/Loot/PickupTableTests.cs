using Fps.Core.Loot;
using Fps.Core.Player;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Loot;

public class PickupTableTests
{
    private static readonly WeaponTable Weapons = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
    private static readonly PickupTable Table = PickupTable.Load(RepoData.Read("data/game/pickups.json"), Weapons);

    private static (Vitals v, Arsenal a, RunState r) Fresh()
    {
        var a = new Arsenal(Weapons);
        a.Give("starter-blunderbuss");
        return (new Vitals(), a, new RunState(3, Weapons));
    }

    [Fact]
    public void ShippedTableHasEveryKindWithRealItems()
    {
        Assert.All(Table.All.Where(p => p.Kind != PickupKind.Weapon), p => Assert.True(p.ItemEntry > 0, p.Id));
        Assert.Contains(Table.All, p => p.Kind == PickupKind.Health && p.Overheal);
        Assert.Contains(Table.All, p => p.Kind == PickupKind.Armor && p.Tier == ArmorTier.Heavy);
        foreach (AmmoKind kind in new[] { AmmoKind.Shot, AmmoKind.Arrows, AmmoKind.Mana })
            Assert.Contains(Table.All, p => p.Kind == PickupKind.Ammo && p.Ammo == kind); // WEAP-08: a source per kind
        Assert.Equal(9, Table.All.Count(p => p.Kind == PickupKind.Weapon));
    }

    [Theory]
    [InlineData(AmmoKind.Arrows, "bow", "arrows-small")]
    [InlineData(AmmoKind.Mana, "fire-staff", "mana-small")]
    public void AmmoUnlocksOnlyWithAnEarnedFiniteWeaponAndRelocksOnRollback(AmmoKind kind, string weapon, string pickup)
    {
        var (v, a, r) = Fresh();
        var checkpoint = a.Save();
        Assert.False(a.UsesAmmo(kind)); // Starter's paid RMB unlocks Shot only.
        Assert.False(Table.Collect(Table.Find(pickup)!, v, a, r).Consumed);
        Assert.Equal(0, a.Ammo(kind));
        a.Give(weapon);
        Assert.True(a.UsesAmmo(kind));
        Assert.True(Table.Collect(Table.Find(pickup)!, v, a, r).Consumed);
        a.Restore(checkpoint);
        Assert.False(a.UsesAmmo(kind));
        Assert.False(Table.Collect(Table.Find(pickup)!, v, a, r).Consumed);
    }

    [Fact]
    public void StarterAlternateUnlocksShellRefillsWithoutChargingPrimary()
    {
        var (v,a,r)=Fresh();r.EquipStartingLoadout(a);
        Assert.True(a.UsesAmmo(AmmoKind.Shot));
        Assert.True(Table.Collect(Table.Find("shot-small")!,v,a,r).Consumed);
        Assert.Equal(22,a.Ammo(AmmoKind.Shot));
        Assert.Equal(11,a.ShotsRemaining(a.Active!,a.Active!.Mode(ModeSlot.Secondary)!));
        Assert.False(Assert.Single(a.Tick(new(true,false,false),Tick.Seconds)).Empty);
        Assert.Equal(22,a.Ammo(AmmoKind.Shot));
    }

    [Fact]
    public void RecoveryAlternatesAcrossOrdinaryKillsAndRewinds()
    {
        var (_, _, r) = Fresh();
        for (int i = 1; i < 10; i++) Assert.Null(r.CountKill($"enemy:{i}"));
        Assert.Null(r.CountKill("boss:one"));
        r.BossDefeated();
        var checkpoint = r.Save();
        Assert.Equal("health-small", r.CountKill("enemy:10"));
        Assert.Null(r.CountKill("enemy:10"));
        r.Restore(checkpoint);
        Assert.Equal("health-small", r.CountKill("enemy:10"));
        for (int i = 11; i < 20; i++) Assert.Null(r.CountKill($"enemy:{i}"));
        Assert.Equal("armor-small", r.CountKill("enemy:20"));
    }

    [Fact]
    public void EarlyChaptersThinPotionsOnly()
    {
        var (_, _, run) = Fresh();
        var drops = Enumerable.Range(1, 50).Select(i => run.CountKill($"enemy:{i}", sparseHealing: true))
            .Where(drop => drop != null);
        Assert.Equal(new[] { "health-small", "armor-small", "armor-small", "health-small" }, drops);
    }

    [Fact]
    public void RecoveryShowsActualGainAndKeepsTheArmorTier()
    {
        var (v, a, r) = Fresh();
        var scroll = Table.Find("armor-small")!;
        Assert.True(Table.Collect(scroll, v, a, r).Consumed);
        Assert.Equal(5, v.Armor);
        Assert.Equal(ArmorTier.Light, v.Tier);
        v.ResetToCheckpoint(96, 198, ArmorTier.Heavy);
        Assert.EndsWith("+4 health", Table.Collect(Table.Find("health-small")!, v, a, r).Message);
        Assert.EndsWith("+2 armor", Table.Collect(scroll, v, a, r).Message);
        Assert.Equal(ArmorTier.Heavy, v.Tier);
        Assert.False(Table.Collect(scroll, v, a, r).Consumed);
    }

    [Fact]
    public void HealthIsRefusedAtFullButOverhealIsNot()
    {
        var (v, a, r) = Fresh();
        Assert.False(Table.Collect(Table.Find("health-small")!, v, a, r).Consumed);
        Assert.True(Table.Collect(Table.Find("health-mega")!, v, a, r).Consumed);
        Assert.Equal(200, v.Health);
    }

    [Fact]
    public void WeaponPickupGivesWeaponThenAmmoOnly()
    {
        var (v, a, r) = Fresh();
        var gun = Table.Weapon("blunderbuss");
        var first = Table.Collect(gun, v, a, r);
        Assert.True(first.Consumed);
        Assert.Contains("You got the Blunderbuss", first.Message);
        Assert.Equal("blunderbuss", a.ActiveId);
        Assert.Equal(25, a.Ammo(AmmoKind.Shot));
        var second = Table.Collect(gun, v, a, r);
        Assert.True(second.Consumed);
        Assert.Equal(50, a.Ammo(AmmoKind.Shot));
    }

    [Fact]
    public void AmmoIsLeftLyingWhenFullAndKeysAreUnique()
    {
        var (v, a, r) = Fresh();
        a.Give("bow");
        a.AddAmmo(AmmoKind.Arrows, 500);
        Assert.False(Table.Collect(Table.Find("arrows-large")!, v, a, r).Consumed);
        Assert.True(Table.Collect(Table.Find("key-prison-cell")!, v, a, r).Consumed);
        Assert.False(Table.Collect(Table.Find("key-prison-cell")!, v, a, r).Consumed);
        Assert.True(r.HasKey("prison-cell-key"));
    }

    [Fact]
    public void ArmorFollowsTheQuakeRule()
    {
        var (v, a, r) = Fresh();
        Assert.True(Table.Collect(Table.Find("armor-heavy")!, v, a, r).Consumed);
        Assert.False(Table.Collect(Table.Find("armor-light")!, v, a, r).Consumed);
        Assert.Equal(200, v.Armor);
    }
}

public class RunStateTests
{
    private static readonly WeaponTable Weapons = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));

    [Fact]
    public void DropOrderExcludesTheStartWeaponAndCoversThePool()
    {
        var run = new RunState(11, Weapons);
        Assert.Equal(7, run.DropOrder.Count);
        Assert.DoesNotContain("starter-blunderbuss", run.DropOrder);
        Assert.Equal(new[] { "axe", "blunderbuss", "bow", "crossbow", "fire-staff", "frost-staff", "wand" }, run.DropOrder.OrderBy(x => x));
        Assert.Equal(run.DropOrder[0], run.BossDefeated());
        Assert.Equal(run.DropOrder[1], run.NextBossDrop());
    }

    [Fact]
    public void DisplaysComeFromTheWeaponCandidatesAndAreStable()
    {
        var a = new RunState(5, Weapons);
        var b = new RunState(5, Weapons);
        foreach (var w in Weapons.Weapons)
        {
            Assert.Contains(a.DisplayFor(w.Id), w.DisplayCandidates);
            Assert.Equal(a.DisplayFor(w.Id), b.DisplayFor(w.Id));
        }
    }

    [Fact]
    public void ArsenalCheckpointRoundTrips()
    {
        var a = new Arsenal(Weapons);
        a.Give("starter-blunderbuss");
        a.Give("fire-staff");
        a.AddAmmo(AmmoKind.Mana, 30);
        var snap = a.Save();
        a.Give("bow");
        a.AddAmmo(AmmoKind.Mana, 50);
        a.Restore(snap);
        Assert.Equal(new[] { "fire-staff", "starter-blunderbuss" }, a.Held.OrderBy(x => x));
        Assert.Equal(55, a.Ammo(AmmoKind.Mana));
        Assert.Equal("fire-staff", a.ActiveId);
    }
}
