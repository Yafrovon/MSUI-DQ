using Fps.Core;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Weapons;

public class ArsenalTests
{
    private static readonly WeaponTable Table = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));

    private static Arsenal Fresh()
    {
        var a = new Arsenal(Table);
        new Fps.Core.Run.RunState(7,Table).EquipStartingLoadout(a);
        return a;
    }

    private static int Run(Arsenal a, ArsenalInput input, float seconds, Func<ShotEvent, bool>? count = null)
    {
        int n = 0;
        int ticks = (int)MathF.Round(seconds * Tick.Hz);
        for (int i = 0; i < ticks; i++)
        {
            foreach (var e in a.Tick(input, Tick.Seconds))
                if (count is null ? !e.Empty : count(e)) n++;
        }
        return n;
    }

    [Fact]
    public void StarterGunPrimaryFiresAtRefireRateForever()
    {
        var a = Fresh();
        Run(a, ArsenalInput.None, 0.2f); // let the raise finish
        int shots = Run(a, new ArsenalInput(true, false, false), 10f);
        Assert.Equal(14, shots); // DEC-067: 1.4/s over 10 seconds; no ammo cost.
    }

    [Fact]
    public void StarterGunSuperRecoverySurvivesSwitchingAndCannotPrecharge()
    {
        var a = Fresh();
        Assert.False(Assert.Single(a.Tick(new(false,true,false),Tick.Seconds)).Empty);
        Assert.Equal(1.6f, a.CooldownRemaining(ModeSlot.Secondary));
        a.Give("bow");
        Run(a, ArsenalInput.None, .25f);
        a.Select(1);
        Assert.InRange(a.CooldownRemaining(ModeSlot.Secondary), 1.34f, 1.36f);
        Assert.Equal(0, Run(a, new ArsenalInput(true, true, false), 1.5f)); // DEC-082 no recovery queue.
        Assert.Equal(0, a.ChargeFraction);
        Assert.Empty(a.Tick(ArsenalInput.None, Tick.Seconds));
        Run(a, ArsenalInput.None, 2.1f);
        Assert.Equal(0, a.CooldownRemaining(ModeSlot.Secondary));
        Assert.Equal(1, Run(a, new ArsenalInput(false, true, false), .9f));
        Assert.Empty(a.Tick(ArsenalInput.None, Tick.Seconds));
    }

    [Theory]
    [InlineData(15323)]
    public void StarterGunFiresOnFirstTickThenRecoversWithoutHeldRepeat(int item)
    {
        var a = new Arsenal(Table.ForItems(_ => item));
        new Fps.Core.Run.RunState(7,Table).EquipStartingLoadout(a);
        var shot=Assert.Single(a.Tick(new(false, true, false), Tick.Seconds));
        Assert.False(shot.Empty);Assert.True(shot.Definition.InstantHit);
        Assert.Equal(0,a.ChargeFraction);Assert.Equal(10,a.Ammo(AmmoKind.Shot));
        Assert.Equal(0, Run(a, new(false,true,false), 3f)); // Holding through recovery cannot spend another charge.
        a.Tick(ArsenalInput.None,Tick.Seconds);
        Assert.False(Assert.Single(a.Tick(new(false,true,false),Tick.Seconds)).Empty);
        Assert.False(Assert.Single(a.Tick(new(true,false,false),Tick.Seconds)).Empty); // LMB during RMB recovery.
        Assert.Equal(8,a.Ammo(AmmoKind.Shot));
    }

    [Fact]
    public void SwitchingCancelsAnAutomaticChargeAndAllowsANewClick()
    {
        var a = Fresh();
        a.Give("blunderbuss");a.Give("bow"); a.Select(2);
        a.Tick(new(false, true, false), Tick.Seconds);
        a.Select(3);
        Run(a, ArsenalInput.None, 1f);
        a.Select(2);
        Assert.Equal(0, Run(a, ArsenalInput.None, 1f));
        a.Tick(new(false, true, false), Tick.Seconds);
        Assert.Equal(1, Run(a, ArsenalInput.None, 1.1f)); // the Houndmaster's Rifle takes .9 s to charge
    }

    [Fact]
    public void SeededItemsUseTheirAuthoredProfilesAndPreservePrimaryBudgets()
    {
        var run = new Fps.Core.Run.RunState(7, Table);
        var selected = Table.ForItems(run.DisplayFor);
        foreach (var w in Table.Weapons)
        {
            var profile = Assert.Single(w.ItemProfiles.Where(p => p.ItemEntry == run.DisplayFor(w.Id)));
            Assert.Equal(profile.Modes, selected.Find(w.Id)!.Modes);
            Assert.Equal(w.DisplayCandidates.Length, w.ItemProfiles.Length);
            Assert.Equal(w.ItemProfiles.Length, w.ItemProfiles.Select(p => p.Description).Distinct().Count());
            foreach (var p in w.ItemProfiles)
                Assert.Equal(Budget(w.Modes[0]), Budget(p.Modes[0])); // DEC-101: items may look and sound different, never hit harder
        }
        Assert.Empty(selected.Validate());
        Assert.Single(Table.Find("starter-blunderbuss")!.ItemProfiles);
    }

    private static FireMode Budget(FireMode m) => m with { FireSoundKitId = 0, LayerSoundKitId = 0, ImpactSoundKitId = 0, Look = ShotLook.None, Tint = null, IconSpellId = 0 };

    [Fact]
    public void RaiseIsShortAndFiringCancelsIt()
    {
        var a = Fresh();
        a.Give("blunderbuss"); // auto-switch, raise starts
        Assert.True(a.Raising);
        var events = a.Tick(new ArsenalInput(true, false, false), Tick.Seconds);
        Assert.False(a.Raising);
        Assert.Single(events); // fired on the very tick the trigger was pulled (WEAP-03)
        Assert.Equal("blunderbuss", events[0].WeaponId);
        Assert.Equal(ShotArchetype.Pellets, events[0].Archetype);
    }

    [Fact]
    public void AmmoCountsDownAndClicksAtZero()
    {
        var a = Fresh();
        a.Give("blunderbuss"); // gives the large pickup: 25 Shot
        Run(a, ArsenalInput.None, 0.2f);
        Assert.Equal(37, a.Ammo(AmmoKind.Shot)); // Starting12 plus pickup25; shared reserve.
        int shots = Run(a, new ArsenalInput(true, false, false), 40f);
        Assert.Equal(37, shots);
        Assert.Equal(0, a.Ammo(AmmoKind.Shot));
        int clicks = Run(a, new ArsenalInput(true, false, false), 2f, e => e.Empty);
        Assert.True(clicks > 0);
    }

    [Fact]
    public void AmmoIsCappedAndRefusedWhenFull()
    {
        var a = Fresh();
        a.Give("bow"); // 50 arrows
        Assert.Equal(150, a.AddAmmo(AmmoKind.Arrows, 500));
        Assert.Equal(200, a.Ammo(AmmoKind.Arrows));
        Assert.Equal(0, a.AddAmmo(AmmoKind.Arrows, 25));
    }

    [Fact]
    public void ChargeFiresOnlyOnReleaseAfterFullHold()
    {
        // Grammar still supports hold/release, though shipped secondaries use AutoCharge.
        var table = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        int index = Array.FindIndex(table.Weapons,w=>w.Id=="blunderbuss");
        var weapon=table.Weapons[index];
        table.Weapons[index]=weapon with {Modes=weapon.Modes.Select(m=>m with {AutoCharge=false}).ToArray()};
        var a = new Arsenal(table);
        a.Give("blunderbuss");
        Run(a, ArsenalInput.None, 0.2f);
        // Short hold and release: nothing.
        Run(a, new ArsenalInput(false, true, false), 0.3f);
        var early = a.Tick(ArsenalInput.None, Tick.Seconds);
        Assert.Empty(early);
        // Full hold and release: one shell costing 2.
        int before = a.Ammo(AmmoKind.Shot);
        Run(a, new ArsenalInput(false, true, false), 1f);
        var released = a.Tick(ArsenalInput.None, Tick.Seconds);
        Assert.Single(released);
        Assert.Equal(ShotArchetype.Charge, released[0].Archetype);
        Assert.Equal(ShotArchetype.Rocket, released[0].Definition.Releases);
        Assert.Equal(before - 2, a.Ammo(AmmoKind.Shot));
    }

    [Fact]
    public void NumberKeysAndWheelSelectOnlyHeldWeapons()
    {
        var a = Fresh();
        a.Give("fire-staff");
        Assert.Equal("fire-staff", a.ActiveId);
        a.Tick(new ArsenalInput(false, false, false, SelectSlot: 3), Tick.Seconds); // bow not held
        Assert.Equal("fire-staff", a.ActiveId);
        a.Tick(new ArsenalInput(false, false, false, SelectSlot: 1), Tick.Seconds);
        Assert.Equal("starter-blunderbuss", a.ActiveId);
        a.Tick(new ArsenalInput(false, false, false, WheelDelta: 1), Tick.Seconds);
        Assert.Equal("fire-staff", a.ActiveId);
        a.Tick(new ArsenalInput(false, false, false, WheelDelta: 1), Tick.Seconds);
        Assert.Equal("starter-blunderbuss", a.ActiveId); // wraps
    }

    [Fact]
    public void SwitchingChangesNothingButTheWeapon()
    {
        var a = Fresh();
        a.Give("frost-staff");
        int mana = a.Ammo(AmmoKind.Mana);
        a.Tick(new ArsenalInput(false, false, false, SelectSlot: 1), Tick.Seconds);
        a.Tick(new ArsenalInput(false, false, false, SelectSlot: 5), Tick.Seconds);
        Assert.Equal(mana, a.Ammo(AmmoKind.Mana));
        Assert.Equal(2, a.Held.Count);
    }
}
