using System.Text.Json.Nodes;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Weapons;

public class WeaponTableTests
{
    private static JsonObject Shipped() => JsonNode.Parse(RepoData.Read("data/game/weapons.json"))!.AsObject();

    private static JsonObject Weapon(JsonObject table, string id) =>
        table["weapons"]!.AsArray().First(w => w!["id"]!.GetValue<string>() == id)!.AsObject();

    [Fact]
    public void ShippedTableLoadsAndSatisfiesTheLaw()
    {
        var table = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        Assert.Equal(9, table.Weapons.Length);
        Assert.Equal(20, table.Weapons.Sum(w => w.Modes.Length));
        Assert.Empty(table.Validate());
        Assert.Equal("starter-blunderbuss", table.BySlot(1)!.Id);
        Assert.Equal(0, table.Find("starter-blunderbuss")!.Mode(ModeSlot.Primary)!.AmmoCost);
        Assert.All(table.Weapons.SelectMany(w => w.Modes), m => Assert.True(m.KitSpellId > 0));
    }

    [Fact]
    public void DuplicatePlaystyleTripleIsRejected()
    {
        JsonObject json = Shipped();
        JsonObject gun = Weapon(json, "blunderbuss");
        JsonObject wand = Weapon(json, "starter-blunderbuss");
        gun["range"] = wand["range"]!.GetValue<string>();
        gun["shape"] = wand["shape"]!.GetValue<string>();
        gun["targets"] = wand["targets"]!.GetValue<int>();
        var ex = Assert.Throws<InvalidDataException>(() => WeaponTable.Load(json.ToJsonString()));
        Assert.Contains("WEAP-10", ex.Message);
    }

    [Fact]
    public void WandPrimaryMustBeFree()
    {
        JsonObject json = Shipped();
        Weapon(json, "starter-blunderbuss")["modes"]!.AsArray()[0]!["ammoCost"] = 1;
        var ex = Assert.Throws<InvalidDataException>(() => WeaponTable.Load(json.ToJsonString()));
        Assert.Contains("WEAP-04", ex.Message);
    }

    [Fact]
    public void RocketWithoutSelfDamageIsRejected()
    {
        JsonObject json = Shipped();
        Weapon(json, "fire-staff")["modes"]!.AsArray()[0]!["selfDamageFraction"] = 0;
        var ex = Assert.Throws<InvalidDataException>(() => WeaponTable.Load(json.ToJsonString()));
        Assert.Contains("WEAP-07", ex.Message);
    }
}
