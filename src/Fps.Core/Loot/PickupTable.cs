using System.Text.Json;
using System.Text.Json.Serialization;
using Fps.Core.Player;
using Fps.Core.Run;
using Fps.Core.Weapons;

namespace Fps.Core.Loot;

public enum PickupKind { Health, Armor, ArmorBonus, Ammo, Weapon, Key }

/// <summary>One pickup row (data/game/pickups.json), or a weapon synthesised from the weapon table.</summary>
public sealed record PickupDefinition
{
    public string Id { get; init; } = "";
    public PickupKind Kind { get; init; }
    public int Amount { get; init; }
    public bool Overheal { get; init; }
    public ArmorTier Tier { get; init; }
    public AmmoKind Ammo { get; init; }
    public string Size { get; init; } = "";
    public int ItemEntry { get; init; }
    public string Label { get; init; } = "";
    public string? KeyId { get; init; }
    public string? WeaponId { get; init; }
    /// <summary>DEC-100: a later boss's weapon. ItemEntry names the tier; it comes to the player and takes the slot.</summary>
    public bool Upgrade { get; init; }
}

/// <summary>What collecting did, for the HUD line (HUD-07) and the fixtures.</summary>
public readonly record struct PickupResult(bool Consumed, string Message);

/// <summary>
/// The pickup rules of FPS-LAW ENC-07/09 as one engine-free function: touch to collect; ordinary
/// health is refused at full, overheal is not; worse armor is left lying; full ammo is left lying;
/// a weapon is always taken (a second copy gives its large ammo, Quake style); keys are unique.
/// </summary>
public sealed class PickupTable
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record Document(int SchemaVersion, PickupDefinition[] Pickups);

    private readonly Dictionary<string, PickupDefinition> _byId = new();
    private readonly WeaponTable _weapons;

    public PickupTable(WeaponTable weapons, IEnumerable<PickupDefinition> rows)
    {
        _weapons = weapons;
        foreach (var r in rows) _byId[r.Id] = r;
        foreach (var w in weapons.Weapons)
            _byId[$"weapon-{w.Id}"] = new PickupDefinition { Id = $"weapon-{w.Id}", Kind = PickupKind.Weapon, WeaponId = w.Id, Label = w.Name, ItemEntry = w.DisplayCandidates.FirstOrDefault() };
    }

    public static PickupTable Load(string json, WeaponTable weapons)
    {
        var doc = JsonSerializer.Deserialize<Document>(json, Options) ?? throw new InvalidDataException("pickups.json is empty");
        return new PickupTable(weapons, doc.Pickups);
    }

    /// <summary>The name of the item a slot holds now. The run draws it, so the presentation supplies it.</summary>
    public Func<string, string>? ItemName { get; set; }
    public IReadOnlyCollection<PickupDefinition> All => _byId.Values;
    public PickupDefinition? Find(string id) => _byId.GetValueOrDefault(id);
    public PickupDefinition Weapon(string weaponId) => _byId[$"weapon-{weaponId}"];
    public static PickupDefinition Upgrade(WeaponDefinition weapon, WeaponUpgrade upgrade) => new()
    { Id = $"upgrade-{weapon.Id}-{upgrade.ItemEntry}", Kind = PickupKind.Weapon, WeaponId = weapon.Id, ItemEntry = upgrade.ItemEntry, Label = upgrade.Name, Upgrade = true };

    public PickupResult Collect(PickupDefinition p, Vitals vitals, Arsenal arsenal, RunState run)
    {
        switch (p.Kind)
        {
            case PickupKind.Health:
                int health = vitals.Health;
                return vitals.Heal(p.Amount, p.Overheal) ? new(true, $"{p.Label}: +{vitals.Health - health} health") : new(false, "");
            case PickupKind.Armor:
                return vitals.GiveArmor(p.Tier, p.Amount) ? new(true, $"{p.Label}: armor {p.Amount}") : new(false, "");
            case PickupKind.ArmorBonus:
                int armor = vitals.Armor;
                return vitals.ArmorBonus(p.Amount) ? new(true, $"{p.Label}: +{vitals.Armor - armor} armor") : new(false, "");
            case PickupKind.Ammo:
            {
                if (!arsenal.UsesAmmo(p.Ammo)) return new(false, "");
                if (!_weapons.Ammo.TryGetValue(p.Ammo, out var def)) return new(false, "");
                int amount = p.Size == "large" ? def.Large : def.Small;
                int added = arsenal.AddAmmo(p.Ammo, amount);
                return added > 0 ? new(true, $"{p.Label}: +{added} {p.Ammo}") : new(false, "");
            }
            case PickupKind.Weapon:
            {
                if (p.WeaponId is null || _weapons.Find(p.WeaponId) is not { } w) return new(false, "");
                if (p.Upgrade)
                {
                    string? before = arsenal.Held.Contains(p.WeaponId) ? ItemName?.Invoke(p.WeaponId) ?? arsenal.Definition(p.WeaponId)!.Name : null;
                    if (!arsenal.Upgrade(p.WeaponId, p.ItemEntry)) return new(true, $"{p.Label}: ammo");
                    return new(true, before is null ? $"You got the {p.Label}!" : $"{p.Label} replaces {before}!");
                }
                bool isNew = arsenal.Give(p.WeaponId);
                return new(true, isNew ? $"You got the {w.Name}!" : $"{w.Name}: ammo");
            }
            case PickupKind.Key:
                return p.KeyId is not null && run.GiveKey(p.KeyId) ? new(true, $"You picked up the {p.Label}.") : new(false, "");
            default:
                return new(false, "");
        }
    }
}
