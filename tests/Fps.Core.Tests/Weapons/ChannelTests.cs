using Fps.Core.Weapons;
using Xunit;
namespace Fps.Core.Tests.Weapons;
public class ChannelTests
{
    [Fact]
    public void HoldingEmptyLightningDoesNotAccrueDebtAgainstFuturePickups()
    {
        var source=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        foreach(var item in source.Find("frost-staff")!.DisplayCandidates)
        {
            var a=new Arsenal(source.ForItems(_=>item));a.Give("frost-staff");
            for(int i=0;i<1200;i++)a.Tick(new(false,true,false),1f/60);
            Assert.Equal(0,a.Ammo(AmmoKind.Mana));
            a.AddAmmo(AmmoKind.Mana,1);
            var shot=Assert.Single(a.Tick(new(false,true,false),1f/60));
            Assert.False(shot.Empty);Assert.True(shot.IsBeamTick);
            Assert.Empty(a.Tick(ArsenalInput.None,1f/60));
        }
    }

    [Fact]
    public void ChannelConsumesPowerWhileHeldAndStopsOnRelease()
    {
        var table=WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        var a=new Arsenal(table);a.Give("frost-staff");
        // Explicit test mode until the new data is authored.
        var mode=new FireMode {Slot=ModeSlot.Secondary,Archetype=ShotArchetype.Beam,KitSpellId=403,AmmoCost=25,Damage=180};
        var w=table.Find("frost-staff")!;
        table.Weapons[Array.FindIndex(table.Weapons,x=>x.Id==w.Id)]=w with {Modes=[w.Modes[0],mode,w.Modes[2]]};
        float damage=0;
        for(int i=0;i<60;i++) foreach(var shot in a.Tick(new(false,true,false),1f/60)) if(!shot.Empty) damage+=shot.Definition.Damage*shot.DurationSeconds;
        Assert.InRange(damage,179.9f,180.1f);Assert.Equal(0,a.Ammo(AmmoKind.Mana));
        Assert.Empty(a.Tick(ArsenalInput.None,1f/60));
        Assert.All(a.Tick(new(false,true,false),1f/60),s=>Assert.True(s.Empty));
    }
}
