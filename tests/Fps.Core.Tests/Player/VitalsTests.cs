using Fps.Core.Player;
using Xunit;

namespace Fps.Core.Tests.Player;

public class VitalsTests
{
    [Fact]
    public void LightArmorAbsorbsAThirdAndHeavyTwoThirds()
    {
        var v = new Vitals();
        Assert.True(v.GiveArmor(ArmorTier.Light, 100));
        Assert.Equal(20, v.TakeDamage(30));
        Assert.Equal(80, v.Health);
        Assert.Equal(90, v.Armor);

        var h = new Vitals();
        Assert.True(h.GiveArmor(ArmorTier.Heavy, 200));
        Assert.Equal(10, h.TakeDamage(30));
        Assert.Equal(90, h.Health);
        Assert.Equal(180, h.Armor);
    }

    [Fact]
    public void ArmorRunsOutThenTierClears()
    {
        var v = new Vitals();
        v.GiveArmor(ArmorTier.Light, 10);
        v.TakeDamage(60); // saves 10 of the 20 it would absorb
        Assert.Equal(0, v.Armor);
        Assert.Equal(ArmorTier.None, v.Tier);
        Assert.Equal(50, v.Health);
    }

    [Fact]
    public void HealRefusesAtFullButOverhealGoesTo200AndRots()
    {
        var v = new Vitals();
        Assert.False(v.Heal(25, overheal: false));
        v.TakeDamage(30);
        Assert.True(v.Heal(25, overheal: false));
        Assert.Equal(95, v.Health);
        Assert.True(v.Heal(100, overheal: true));
        Assert.Equal(195, v.Health);
        Assert.True(v.Heal(100, overheal: true));
        Assert.Equal(200, v.Health);
        for (int i = 0; i < 330; i++) v.Tick(1f / 60f); // 5.5 s: five whole seconds of rot
        Assert.Equal(195, v.Health);
        for (int i = 0; i < 60 * 200; i++) v.Tick(1f / 60f);
        Assert.Equal(100, v.Health); // rot stops at the normal maximum
    }

    [Fact]
    public void WorseArmorIsLeftLyingAndBonusesStackToTheCap()
    {
        var v = new Vitals();
        v.GiveArmor(ArmorTier.Heavy, 200);
        Assert.False(v.GiveArmor(ArmorTier.Light, 100));
        Assert.False(v.ArmorBonus(1));
        var w = new Vitals();
        Assert.True(w.ArmorBonus(1));
        Assert.Equal(ArmorTier.Light, w.Tier);
        Assert.Equal(1, w.Armor);
    }

    [Fact]
    public void DeathIsAtZeroAndNoRegeneration()
    {
        var v = new Vitals();
        v.TakeDamage(99);
        for (int i = 0; i < 600; i++) v.Tick(1f / 60f);
        Assert.Equal(1, v.Health);
        v.TakeDamage(5);
        Assert.True(v.Dead);
        Assert.Equal(0, v.Health);
    }
}
