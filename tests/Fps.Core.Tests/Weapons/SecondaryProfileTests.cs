using Fps.Core.Weapons;
using Xunit;
namespace Fps.Core.Tests.Weapons;

public class SecondaryProfileTests
{
    [Fact]
    public void EveryShippedSecondaryRespondsToOneClickWithAvailablePower()
    {
        var source=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        foreach(var weapon in source.Weapons)
        foreach(var modes in new[]{weapon.Modes}.Concat(weapon.ItemProfiles.Select(p=>p.Modes)))
        {
            var table=new WeaponTable {Ammo=source.Ammo,Weapons=[weapon with {Modes=modes}]};
            var a=new Arsenal(table);a.Give(weapon.Id);
            foreach(var mode in modes)a.AddAmmo(weapon.AmmoFor(mode),1000);
            var secondary=a.Active!.Mode(ModeSlot.Secondary)!;
            var shots=new List<ShotEvent>();
            // Both buttons: RMB must win; primary cannot consume its reserved power.
            shots.AddRange(a.Tick(new(true,true,false),Tick.Seconds));
            for(int i=0;i<120;i++)shots.AddRange(a.Tick(ArsenalInput.None,Tick.Seconds));
            Assert.NotEmpty(shots);
            Assert.All(shots,s=>{Assert.False(s.Empty);Assert.Equal(ModeSlot.Secondary,s.Mode);});
            Assert.Single(shots);
            if(secondary.Archetype==ShotArchetype.Charge)Assert.True(secondary.AutoCharge);
        }
    }

    [Fact]
    public void SecondaryWinsLastSuperWorthOfManaOverSimultaneousPrimary()
    {
        var table=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        var a=new Arsenal(table);a.Give("fire-staff"); // exactly25Mana, one super
        var shot=Assert.Single(a.Tick(new(true,true,false),Tick.Seconds));
        Assert.False(shot.Empty);Assert.Equal(ModeSlot.Secondary,shot.Mode);
        Assert.Equal(0,a.Ammo(AmmoKind.Mana));
    }
}
