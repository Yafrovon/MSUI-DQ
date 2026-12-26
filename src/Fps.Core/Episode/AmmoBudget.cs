using Fps.Core.Enemies;
using Fps.Core.Loot;
using Fps.Core.Weapons;

namespace Fps.Core.Episode;

public readonly record struct RoomAmmoBudget(string Room, string Weapon, int Cost, int Floor, int Drops)
{
    public bool Covered => Floor + Drops >= Cost;
}

/// <summary>ENC-07 planning budget, not a measured clear. Direct primary damage only, 50% hit rate;
/// splash/fields/infighting are not credited. Wand costs zero. Closets are included.</summary>
public static class AmmoBudget
{
    public static RoomAmmoBudget Estimate(Room room, WeaponDefinition weapon, WeaponTable weapons,
        EnemyRoster roster, PickupTable pickups, IReadOnlyDictionary<int, int> entries)
    {
        var mode = weapon.Mode(ModeSlot.Primary)!;
        var rows = room.Spawns.Select(s => Episode.ResolveRow(s, roster, entries)!).ToArray();
        int Amount(string id)
        {
            var p = pickups.Find(id);
            if (p is null || p.Kind != PickupKind.Ammo || p.Ammo != weapon.Ammo || !weapons.Ammo.TryGetValue(p.Ammo, out var a)) return 0;
            return p.Size == "large" ? a.Large : a.Small;
        }
        float damage = mode.Damage * (mode.Archetype == ShotArchetype.Pellets ? mode.PelletCount : 1);
        int cost = mode.AmmoCost == 0 ? 0 : rows.Sum(r => (int)MathF.Ceiling(r.Health / Math.Max(1, damage)) * 2 * mode.AmmoCost);
        return new(room.Id, weapon.Id, cost, room.Pickups.Where(p => !p.Secret).Sum(p => Amount(p.Id)), rows.Sum(r => r.Drops.Sum(Amount)));
    }
}
