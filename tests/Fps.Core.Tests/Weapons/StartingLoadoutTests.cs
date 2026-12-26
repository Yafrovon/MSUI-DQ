using Fps.Core.Run;
using Fps.Core.Weapons;
using Xunit;
namespace Fps.Core.Tests.Weapons;
public class StartingLoadoutTests
{
    [Fact] public void StarterHasSixPaidMultishotsAndUnlimitedPrimaryThenCheckpointRestoresReserve()
    {
        var table=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));var run=new RunState(7,table);
        var chosen=table.ForItems(run.DisplayFor);var arsenal=new Arsenal(chosen);run.EquipStartingLoadout(arsenal);
        Assert.Equal(new[]{"starter-blunderbuss"},arsenal.Held);
        Assert.Equal("starter-blunderbuss",arsenal.ActiveId);Assert.Equal(12,arsenal.Ammo(AmmoKind.Shot));
        Assert.Contains("blunderbuss",run.DropOrder);
        var checkpoint=arsenal.Save();var weapon=arsenal.Active!;
        var alt=weapon.Mode(ModeSlot.Secondary)!;
        Assert.Equal(65,alt.Damage);Assert.Equal(3,alt.PierceCount);
        Assert.Equal(AmmoKind.Shot,weapon.AmmoFor(alt));Assert.Equal(6,arsenal.ShotsRemaining(weapon,alt));
        for(int shot=0;shot<7;shot++)
        {
            var events=new List<ShotEvent>();events.AddRange(arsenal.Tick(new(false,true,false),Tick.Seconds));
            for(int i=0;i<100;i++)events.AddRange(arsenal.Tick(ArsenalInput.None,Tick.Seconds));
            Assert.Equal(shot==6,Assert.Single(events).Empty);
            Assert.Equal(Math.Max(0,5-shot),arsenal.ShotsRemaining(weapon,alt));
        }
        Assert.Equal(0,arsenal.Ammo(AmmoKind.Shot));
        Assert.False(Assert.Single(arsenal.Tick(new(true,false,false),Tick.Seconds)).Empty);
        Assert.Equal(0,arsenal.Ammo(AmmoKind.Shot));
        Assert.Equal(4,arsenal.AddAmmo(AmmoKind.Shot,4));Assert.Equal(2,arsenal.ShotsRemaining(weapon,alt));
        arsenal.Give("bow");arsenal.Restore(checkpoint);
        Assert.Equal(12,arsenal.Ammo(AmmoKind.Shot));Assert.Equal(0,arsenal.Ammo(AmmoKind.Arrows));Assert.DoesNotContain("bow",arsenal.Held);
        Assert.Equal(6,arsenal.ShotsRemaining(weapon,alt));Assert.Single(arsenal.Held);
    }
    [Fact] public void RejectsInvalidStartingWeaponAmmoAndSourceItem()
    {
        var t=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        foreach(var bad in new[]{new StartingWeapon{WeaponId="missing"},new StartingWeapon{WeaponId="blunderbuss",Ammo=101},new StartingWeapon{WeaponId="blunderbuss",ItemEntry=1}})
            Assert.NotEmpty(new WeaponTable{Weapons=t.Weapons,Ammo=t.Ammo,StartingLoadout=new[]{bad}}.Validate());
    }
}
