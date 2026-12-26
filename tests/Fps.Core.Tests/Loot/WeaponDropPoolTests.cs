using Fps.Core.Loot;
using Xunit;

namespace Fps.Core.Tests.Loot;

public class WeaponDropPoolTests
{
    private static readonly string[] Pool = { "blunderbuss", "bow", "fire-staff", "frost-staff" };

    [Fact]
    public void EveryRunEndsWithAllFourAndOrdersDifferBetweenSeeds()
    {
        var orders = new HashSet<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var order = WeaponDropPool.Order(seed, Pool);
            Assert.Equal(Pool.OrderBy(x => x), order.OrderBy(x => x)); // a permutation
            orders.Add(string.Join(",", order));
        }
        Assert.True(orders.Count >= 3, $"only {orders.Count} distinct orders over 8 seeds");
    }

    [Fact]
    public void BossIndexMapsToThePermutationAndIsStable()
    {
        var order = WeaponDropPool.Order(42, Pool);
        for (int i = 0; i < Pool.Length; i++)
            Assert.Equal(order[i], WeaponDropPool.DropFor(42, Pool, i));
        Assert.Null(WeaponDropPool.DropFor(42, Pool, 4));
        Assert.Equal(WeaponDropPool.Order(42, Pool), WeaponDropPool.Order(42, Pool));
    }

    [Fact]
    public void GerstahnAlwaysGivesAStaffWithoutLosingSeededUniqueDrops()
    {
        var table=Fps.Core.Weapons.WeaponTable.Load(RepoData.Read("data/game/weapons.json"));
        var firsts=new HashSet<string>();var orders=new HashSet<string>();
        for(ulong seed=0;seed<100;seed++)
        {
            var run=new Fps.Core.Run.RunState(seed,table);
            Assert.Equal("staff",table.Find(run.DropOrder[0])!.Family);
            Assert.Equal(Pool.Concat(new[] { "axe", "crossbow", "wand" }).OrderBy(x=>x),run.DropOrder.OrderBy(x=>x));
            Assert.Equal(run.DropOrder,new Fps.Core.Run.RunState(seed,table).DropOrder);
            firsts.Add(run.DropOrder[0]);orders.Add(string.Join(",",run.DropOrder));
        }
        Assert.Equal(2,firsts.Count);Assert.True(orders.Count>=6);
    }

    [Fact]
    public void DisplayVariantIsDeterministicPerSeedAndWeapon()
    {
        int[] candidates = { 13139, 11629, 13146 };
        int a = WeaponDropPool.DisplayFor(7, "blunderbuss", candidates);
        Assert.Contains(a, candidates);
        Assert.Equal(a, WeaponDropPool.DisplayFor(7, "blunderbuss", candidates));
        var seen = new HashSet<int>();
        for (ulong s = 1; s <= 20; s++) seen.Add(WeaponDropPool.DisplayFor(s, "blunderbuss", candidates));
        Assert.True(seen.Count >= 2);
    }
}
