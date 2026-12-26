namespace Fps.Core.Player;

/// <summary>Armor tiers of ENC-07: Light absorbs a third of each hit, Heavy two thirds
/// (Quake's green 30 % / red 80 % collapsed to two tiers, DEC-009).</summary>
public enum ArmorTier { None, Light, Heavy }

/// <summary>
/// Health and armor as Quake shaped them (ENC-07, ENC-08): 100 health, overheal to 200 that rots
/// back to 100 at one point per second (Quake megahealth), armor to 200 that absorbs a tier fraction
/// of every hit until it is gone. No regeneration (DEF-02). All integers, like the HUD digits.
/// </summary>
public sealed class Vitals
{
    public const int HealthNormalMax = 100;
    public const int HealthOverhealMax = 200;
    public const int ArmorMax = 200;

    private float _rot;

    public int Health { get; private set; } = HealthNormalMax;
    public int Armor { get; private set; }
    public ArmorTier Tier { get; private set; } = ArmorTier.None;
    public bool Dead => Health <= 0;

    public static float Absorb(ArmorTier tier) => tier switch
    {
        ArmorTier.Light => 1f / 3f,
        ArmorTier.Heavy => 2f / 3f,
        _ => 0f,
    };

    /// <summary>Quake megahealth rot: above the normal maximum, lose one point per second.</summary>
    public void Tick(float dt)
    {
        if (Health <= HealthNormalMax) { _rot = 0f; return; }
        _rot += dt;
        while (_rot >= 1f && Health > HealthNormalMax) { Health--; _rot -= 1f; }
    }

    /// <summary>Applies a hit. Returns the health actually lost. Armor saves ceil(damage × absorb),
    /// never more than it has (Quake T_Damage).</summary>
    public int TakeDamage(int damage)
    {
        if (damage <= 0 || Dead) return 0;
        int save = Math.Min(Armor, (int)MathF.Ceiling(damage * Absorb(Tier)));
        Armor -= save;
        if (Armor <= 0) { Armor = 0; Tier = ArmorTier.None; }
        int lost = Math.Min(Health, damage - save);
        Health -= lost;
        return lost;
    }

    /// <summary>Health pickup. Ordinary pickups are refused at 100 (leave it lying); overheal
    /// pickups always apply and cap at 200. Returns whether it was consumed.</summary>
    public bool Heal(int amount, bool overheal)
    {
        if (amount <= 0 || Dead) return false;
        int cap = overheal ? HealthOverhealMax : HealthNormalMax;
        if (Health >= cap) return false;
        Health = Math.Min(cap, Health + amount);
        return true;
    }

    /// <summary>Armor pickup: taken only when it is worth more than what is worn
    /// (value × absorb, the Quake rule). Returns whether it was consumed.</summary>
    public bool GiveArmor(ArmorTier tier, int value)
    {
        if (tier == ArmorTier.None || value <= 0) return false;
        if (Armor * Absorb(Tier) >= value * Absorb(tier)) return false;
        Tier = tier;
        Armor = Math.Min(ArmorMax, value);
        return true;
    }

    /// <summary>Armor bonus (+1 style): adds to the worn armor up to the cap; bare skin becomes Light.</summary>
    public bool ArmorBonus(int amount)
    {
        if (amount <= 0 || Armor >= ArmorMax) return false;
        if (Tier == ArmorTier.None) Tier = ArmorTier.Light;
        Armor = Math.Min(ArmorMax, Armor + amount);
        return true;
    }

    public void ResetToCheckpoint(int health, int armor, ArmorTier tier)
    {
        Health = Math.Clamp(health, 1, HealthOverhealMax);
        Armor = Math.Clamp(armor, 0, ArmorMax);
        Tier = Armor > 0 ? tier : ArmorTier.None;
        _rot = 0f;
    }
}
