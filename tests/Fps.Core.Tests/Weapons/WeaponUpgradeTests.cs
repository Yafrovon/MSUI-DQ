using System.Text.Json;
using System.Text.Json.Nodes;
using Fps.Core.Loot;
using Fps.Core.Player;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Xunit;

namespace Fps.Core.Tests.Weapons;

/// <summary>DEC-100: a later boss's weapon takes the slot. ENC-08: a rewind gives the old one back.</summary>
public class WeaponUpgradeTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Json = File.ReadAllText(Path.Combine(Root, "data", "game", "weapons.json"));
    private static readonly WeaponTable Table = WeaponTable.Load(Json);

    private static string FindRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "data", "game", "weapons.json"))) return d.FullName;
        throw new DirectoryNotFoundException("repository root");
    }

    [Fact]
    public void EverySlotIsUpgradedOnceAndTheAxeTwice()
    {
        Assert.All(Table.Weapons, w => Assert.Equal(w.Id == "axe" ? 2 : 1, w.Upgrades.Length));
        var bosses = Table.Weapons.SelectMany(w => w.Upgrades).Select(u => u.Boss).ToArray();
        Assert.Equal(bosses.Length, bosses.Distinct().Count());
        foreach (string boss in bosses)
            Assert.True(File.Exists(Path.Combine(Root, "data", "encounters", boss + ".json")), boss);
        Assert.Null(Table.UpgradeFrom("gerstahn"));
        Assert.Equal("Angerforge's Battle Axe", Table.UpgradeFrom("angerforge")!.Value.Upgrade.Name);
    }

    [Fact]
    public void UpgradesAreRealItemsThatBlackrockDepthsCanDrop()
    {
        using var items = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "vmangos", "brd", "items.json")));
        using var loot = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "data", "vmangos", "brd", "creature-loot.json")));
        var names = items.RootElement.EnumerateArray().GroupBy(i => i.GetProperty("entry").GetInt32()).ToDictionary(g => g.Key, g => g.First().GetProperty("name").GetString());
        var dropped = loot.RootElement.EnumerateArray().Select(r => r.GetProperty("item")).Where(i => i.ValueKind == JsonValueKind.Number).Select(i => i.GetInt32()).ToHashSet();
        foreach (var up in Table.Weapons.SelectMany(w => w.Upgrades))
        {
            Assert.Equal(names[up.ItemEntry], up.Name);
            Assert.Contains(up.ItemEntry, dropped);
        }
    }

    [Fact]
    public void ItReplacesTheHeldWeaponInTheSameSlotAndComesToHand()
    {
        var a = new Arsenal(Table);
        a.Give("axe"); a.Give("bow");
        Assert.Equal("bow", a.ActiveId);
        float before = a.Definition("axe")!.Mode(ModeSlot.Primary)!.Damage;
        Assert.True(a.Upgrade("axe", 11816));
        Assert.Equal("axe", a.ActiveId);
        Assert.Equal("Angerforge's Battle Axe", a.Active!.Name);
        Assert.Equal(9, a.Active.Slot);
        Assert.True(a.Active.Mode(ModeSlot.Primary)!.Damage > before);
        Assert.Equal(2, a.Held.Count);
        var shot = a.Tick(new ArsenalInput(true, false, false), Fps.Core.Tick.Seconds).Single();
        Assert.Equal(a.Active.Mode(ModeSlot.Primary)!.Damage, shot.Definition.Damage);
    }

    [Fact]
    public void ItNeverStepsBackAndTheOldWeaponLeftOnTheFloorIsOnlyAmmunition()
    {
        var a = new Arsenal(Table);
        Assert.True(a.Upgrade("bow", 2824)); // the first bow was never picked up
        int arrows = a.Ammo(AmmoKind.Arrows);
        Assert.False(a.Give("bow"));
        Assert.Equal(2824, a.UpgradeOf("bow"));
        Assert.True(a.Ammo(AmmoKind.Arrows) > arrows);
        Assert.True(a.Upgrade("axe", 11920));
        Assert.False(a.Upgrade("axe", 11816));
        Assert.Equal("Wraith Scythe", a.Definition("axe")!.Name);
        Assert.Throws<ArgumentException>(() => a.Upgrade("axe", 1));
    }

    [Fact]
    public void ARewindGivesTheOldWeaponBack()
    {
        var a = new Arsenal(Table);
        a.Give("axe");
        var saved = a.Save();
        a.Upgrade("axe", 11816);
        var after = a.Save();
        a.Restore(saved);
        Assert.Null(a.UpgradeOf("axe"));
        Assert.Equal("Executioner's Cleaver", a.Active!.Name);
        a.Restore(after);
        Assert.Equal(11816, a.UpgradeOf("axe"));
    }

    [Fact]
    public void ThePickupNamesWhatItReplaces()
    {
        var pickups = new PickupTable(Table, []);
        var a = new Arsenal(Table);
        var run = new RunState(7, Table);
        var (weapon, up) = Table.UpgradeFrom("flamelash")!.Value;
        a.Give(weapon.Id);
        Assert.Equal("Flame Wrath replaces Fire Staff!", pickups.Collect(PickupTable.Upgrade(weapon, up), new Vitals(), a, run).Message);
        Assert.Equal("Flame Wrath: ammo", pickups.Collect(PickupTable.Upgrade(weapon, up), new Vitals(), a, run).Message);
    }

    [Theory]
    [InlineData("damage", 1)]
    [InlineData("ammoCost", 9)]
    public void AForcedLossDoesNotLoad(string field, int value)
    {
        JsonNode json = JsonNode.Parse(Json)!;
        JsonNode bow = json["weapons"]!.AsArray().Single(w => (string)w!["id"]! == "bow")!;
        bow["upgrades"]![0]!["modes"]![0]![field] = value;
        Assert.Throws<InvalidDataException>(() => WeaponTable.Load(json.ToJsonString()));
    }

    // DEC-110. Long staged effects are unsuitable for repeated fire.
    [Fact]
    public void GunsNeverPlayTheKegSequenceOrTheMortarTeamScene()
    {
        foreach (var w in Table.Weapons.Where(w => w.Family == "gun"))
            foreach (var m in w.Modes.Concat(w.ItemProfiles.SelectMany(p => p.Modes)).Concat(w.Upgrades.SelectMany(u => u.Modes)))
                Assert.DoesNotContain(new[] { m.FireSoundKitId, m.LayerSoundKitId, m.ImpactSoundKitId }, k => k is 6489 or 6266);
    }

    // DEC-101. Nico: "Basically, variety." Two weapons never share the whole of a sound and a look.
    [Fact]
    public void EveryGunCarriesItsOwnMagicBullet()
    {
        var guns = Table.Weapons.Where(w => w.Id is "starter-blunderbuss" or "blunderbuss")
            .SelectMany(w => w.ItemProfiles.Select(p => p.Modes).Concat(w.Upgrades.Select(u => u.Modes))).Select(m => m[1]).ToArray();
        Assert.Equal(5, guns.Length);
        Assert.DoesNotContain(ShotLook.None, guns.Select(g => g.Look));
        Assert.Equal(guns.Length, guns.Select(g => g.Look).Distinct().Count());
        Assert.Equal(guns.Length, guns.Select(g => (g.FireSoundKitId, g.LayerSoundKitId, g.ImpactSoundKitId)).Distinct().Count());
        Assert.All(guns, g => Assert.True(g.Physical && g.AmmoCost >= 2, "a bullet this strong finds heads and costs double"));
    }

    [Fact]
    public void AnUpgradeNeverLooksAndSoundsLikeTheWeaponItReplaces()
    {
        foreach (var w in Table.Weapons)
            foreach (var u in w.Upgrades)
                foreach (var old in w.ItemProfiles)
                    for (int i = 0; i < u.Modes.Length; i++)
                    {
                        static (int, int, int, ShotLook, string?) Feel(FireMode m) => (m.FireSoundKitId, m.LayerSoundKitId, m.ImpactSoundKitId, m.Look, m.Tint);
                        Assert.True(Feel(u.Modes[i]) != Feel(old.Modes[i]), $"{u.Name} {u.Modes[i].Slot} is the old one again");
                    }
    }

    [Fact]
    public void AChainingRoundMustBeInstantAndTintsMustBeColours()
    {
        var table = WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        int at = Array.FindIndex(table.Weapons, w => w.Id == "bow");
        var bow = table.Weapons[at];
        table.Weapons[at] = bow with { Modes = bow.Modes.Select(m => m with { ChainYards = 8, InstantHit = false, Tint = "blue" }).ToArray() };
        string all = string.Join("\n", table.Validate());
        Assert.Contains("chainYards", all);
        Assert.Contains("#rrggbb", all);
    }

    // DEC-101. The first ending run died to its own forced Hand Cannon. A stronger shot must not cost its owner more.
    [Fact]
    public void AForcedUpgradeNeverHurtsItsOwnerMoreThanTheOldWeaponsDid()
    {
        static float Own(FireMode m) => m.SplashDamage * m.SelfDamageFraction * Math.Max(1, m.ReleaseCount);
        foreach (var w in Table.Weapons)
        {
            float before = Math.Max(20f, w.ItemProfiles.SelectMany(p => p.Modes).Max(Own));
            Assert.All(w.Upgrades.SelectMany(u => u.Modes), m => Assert.True(Own(m) <= before + .5f, $"{w.Id} costs its owner {Own(m)}, was {before}"));
        }
    }
}
