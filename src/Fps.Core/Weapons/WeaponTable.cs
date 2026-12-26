using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fps.Core.Weapons;

public enum AmmoKind { None, Shot, Arrows, Mana }

/// <summary>The closed shot vocabulary of FPS-LAW §4 (DEF-05).</summary>
public enum ShotArchetype { Hitscan, Pellets, Bolt, Rocket, Lob, Beam, Pierce, Burst, Charge }

public enum ModeSlot { Primary, Secondary, Tertiary }

public sealed record StatusEffect
{
    public string Kind { get; init; } = "";
    public float Seconds { get; init; }
    public float Factor { get; init; }
}

/// <summary>One fire mode row. Fields not used by an archetype stay at their defaults.</summary>
public sealed record FireMode
{
    public ModeSlot Slot { get; init; }
    public ShotArchetype Archetype { get; init; }
    public int KitSpellId { get; init; }
    /// <summary>DEC-069: source SoundEntries firing cue, independent of visual phases.</summary>
    public int FireSoundKitId { get; init; }
    /// <summary>Inspected ARPG accent accompanying the source kit (DEC-049): arcane-orb or lightning.</summary>
    public string? Accent { get; init; }
    public float RefirePerSecond { get; init; }
    /// <summary>Explicit super recovery after firing; ordinary shots use refire (DEC-060).</summary>
    public float CooldownSeconds { get; init; }
    public float Damage { get; init; }
    /// <summary>Per shot; for Beam, per second of channel.</summary>
    public int AmmoCost { get; init; }
    /// <summary>DEC-081: a finite alternate mode may use ammo while primary remains unlimited.</summary>
    public AmmoKind? AmmoType {get;init;}
    public int PelletCount { get; init; } = 1;
    /// <summary>DEC-083: an aimed centre hit carries the whole blast; misses retain glancing spread.</summary>
    public bool CenterPellets { get; init; }
    public float DirectDamage => Damage * (Archetype == ShotArchetype.Pellets ? PelletCount : 1);
    public float SpreadDegrees { get; init; }
    public float ProjectileSpeed { get; init; }
    public float SplashRadius { get; init; }
    public float SplashDamage { get; init; }
    public float SelfDamageFraction { get; init; }
    public int PierceCount { get; init; }
    public float ChargeSeconds { get; init; }
    /// <summary>DEC-066: a press starts a charge that fires once when full, even after release.</summary>
    public bool AutoCharge { get; init; }
    /// <summary>DEC-082: fire once on a fresh press; presses during recovery do not queue.</summary>
    public bool PressOnly { get; init; }
    /// <summary>DEC-082: Pierce damage resolves on a ray immediately; travel is cosmetic.</summary>
    public bool InstantHit { get; init; }
    public float VisualScale { get; init; } = 1f;
    /// <summary>DEC-084: staff shots keep missiles/impacts, without hand-cast shapes on the viewmodel.</summary>
    public bool ShowCastVisual { get; init; } = true;
    public int? HiddenTravelEmitter { get; init; }
    public float TravelParticleScale { get; init; } = 1f;
    public float VisualSeconds { get; init; } = 1.2f;
    /// <summary>For Charge: the archetype fired on release.</summary>
    public ShotArchetype? Releases { get; init; }
    public int ReleaseCount { get; init; } = 1;
    public float FieldRadius { get; init; }
    public float FieldSeconds { get; init; }
    public float FieldDamagePerSecond { get; init; }
    public StatusEffect? EnemyStatus { get; init; }

    public float RefireSeconds => RefirePerSecond > 0f ? 1f / RefirePerSecond : 0f;
}

public sealed record WeaponDefinition
{
    public string Id { get; init; } = "";
    public int Slot { get; init; }
    public string Name { get; init; } = "";
    public bool FloorOnly { get; init; }
    public string Family { get; init; } = "";
    public AmmoKind Ammo { get; init; }
    public string Range { get; init; } = "";
    public string Shape { get; init; } = "";
    public int Targets { get; init; }
    public string Rewards { get; init; } = "";
    public int[] DisplayCandidates { get; init; } = Array.Empty<int>();
    public FireMode[] Modes { get; init; } = Array.Empty<FireMode>();
    public ItemFireProfile[] ItemProfiles { get; init; } = Array.Empty<ItemFireProfile>();

    public AmmoKind AmmoFor(FireMode mode)=>mode.AmmoType??Ammo;
    public FireMode? Mode(ModeSlot slot) => Array.Find(Modes, m => m.Slot == slot);
}

/// <summary>A fixed authored spell profile for a source item, selected with the run's item seed.</summary>
public sealed record ItemFireProfile
{
    public int ItemEntry { get; init; }
    public string Description { get; init; } = "";
    public FireMode[] Modes { get; init; } = Array.Empty<FireMode>();
}

public sealed record AmmoDefinition
{
    public int Cap { get; init; }
    public int Small { get; init; }
    public int Large { get; init; }
}

/// <summary>The shipped weapon table (data/game/weapons.json) and its validator. The validator is
/// the executable form of WEAP-01/03/04/08/10: a table that violates them does not load.</summary>
public sealed record StartingWeapon
{
    public string WeaponId {get;init;}="";
    public int Ammo {get;init;}
    public AmmoKind? AmmoType {get;init;}
    public int? ItemEntry {get;init;}
}

public sealed class WeaponTable
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public int SchemaVersion { get; init; }
    public StartingWeapon[] StartingLoadout {get;init;}=Array.Empty<StartingWeapon>();
    public Dictionary<AmmoKind, AmmoDefinition> Ammo { get; init; } = new();
    public WeaponDefinition[] Weapons { get; init; } = Array.Empty<WeaponDefinition>();

    public static WeaponTable Load(string json)
    {
        WeaponTable table = JsonSerializer.Deserialize<WeaponTable>(json, Options)
                            ?? throw new InvalidDataException("weapons.json is empty");
        var problems = table.Validate();
        if (problems.Count > 0)
            throw new InvalidDataException("weapons.json violates FPS-LAW:\n  " + string.Join("\n  ", problems));
        return table;
    }

    public WeaponDefinition? Find(string id) => Array.Find(Weapons, w => w.Id == id);
    public WeaponDefinition? BySlot(int slot) => Array.Find(Weapons, w => w.Slot == slot);

    public WeaponTable ForItems(Func<string, int> itemFor) => new()
    {
        SchemaVersion = SchemaVersion, Ammo = Ammo, StartingLoadout = StartingLoadout,
        Weapons = Weapons.Select(w => w.ItemProfiles.FirstOrDefault(p => p.ItemEntry == itemFor(w.Id)) is { } profile
            ? w with { Modes = profile.Modes } : w).ToArray(),
    };

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        var startingIds=new HashSet<string>();
        foreach(var start in StartingLoadout)
        {
            var weapon=Find(start.WeaponId);
            if(weapon is null || !startingIds.Add(start.WeaponId)){problems.Add("Invalid/duplicate starting weapon: "+start.WeaponId);continue;}
            AmmoKind kind=start.AmmoType??weapon.Ammo;
            int cap=Ammo.GetValueOrDefault(kind)?.Cap??0;
            if(start.Ammo>0 && !weapon.Modes.Any(m=>weapon.AmmoFor(m)==kind))problems.Add("Starting weapon cannot use supplied ammo: "+start.WeaponId);
            if(start.Ammo<0 || start.Ammo>cap)problems.Add("Starting ammo exceeds cap: "+start.WeaponId);
            if(start.ItemEntry is {} item && !weapon.DisplayCandidates.Contains(item))problems.Add("Starting item is not an authored candidate: "+item);
        }
        var slots = new HashSet<int>();
        var triples = new Dictionary<(string, string, int), string>();
        foreach (var w in Weapons)
        {
            if (string.IsNullOrWhiteSpace(w.Id)) problems.Add("weapon without id");
            if (!slots.Add(w.Slot) || w.Slot < 1 || w.Slot > 9) problems.Add($"{w.Id}: slot {w.Slot} must be unique and 1..9 (WEAP-03)");
            if (w.Modes.Length < 2 || w.Modes.Length > 3) problems.Add($"{w.Id}: {w.Modes.Length} modes; a weapon has 2–3 (P2)");
            var seen = new HashSet<ModeSlot>();
            for (int i = 0; i < w.Modes.Length; i++)
            {
                var m = w.Modes[i];
                if(!float.IsFinite(m.TravelParticleScale)||m.TravelParticleScale<=0||m.HiddenTravelEmitter<0)
                    problems.Add($"{w.Id}/{m.Slot}: invalid travel particle presentation (DEC-084)");
                if (m.CenterPellets && m.Archetype != ShotArchetype.Pellets)
                    problems.Add($"{w.Id}/{m.Slot}: CenterPellets requires Pellets (DEC-083)");
                if (m.InstantHit && m.Archetype != ShotArchetype.Pierce)
                    problems.Add($"{w.Id}/{m.Slot}: InstantHit requires Pierce (DEC-082)");
                if (!float.IsFinite(m.CooldownSeconds) || m.CooldownSeconds < 0 || (m.Slot == ModeSlot.Primary && m.CooldownSeconds > 0))
                    problems.Add($"{w.Id}/{m.Slot}: cooldown must be finite, nonnegative, and only on alternate supers (DEC-060)");
                if (!seen.Add(m.Slot) || (int)m.Slot != i) problems.Add($"{w.Id}: mode slots must be Primary, Secondary, Tertiary in order");
                if (m.KitSpellId <= 0) problems.Add($"{w.Id}/{m.Slot}: needs a source kit spell id (WEAP-05)");
                if (m.Archetype is ShotArchetype.Charge)
                {
                    if (m.ChargeSeconds <= 0f || m.Releases is null || m.Releases == ShotArchetype.Charge)
                        problems.Add($"{w.Id}/{m.Slot}: Charge needs chargeSeconds and a released archetype");
                }
                else if (m.Archetype is not ShotArchetype.Beam && m.RefirePerSecond <= 0f)
                {
                    problems.Add($"{w.Id}/{m.Slot}: refirePerSecond must be > 0 (WEAP-04: refire is the only cadence)");
                }
                if (m.AmmoCost > 0 && w.AmmoFor(m) == AmmoKind.None) problems.Add($"{w.Id}/{m.Slot}: costs ammo but the weapon has no ammo kind");
                if(w.AmmoFor(m)!=AmmoKind.None && !Ammo.ContainsKey(w.AmmoFor(m)))problems.Add($"{w.Id}/{m.Slot}: unknown ammo type");
                if (m.AmmoCost < 0) problems.Add($"{w.Id}/{m.Slot}: negative ammo cost");
                if (m.Archetype is ShotArchetype.Pellets && m.PelletCount < 2) problems.Add($"{w.Id}/{m.Slot}: Pellets needs pelletCount ≥ 2");
                if (m.Archetype is ShotArchetype.Rocket && m.SplashRadius <= 0f) problems.Add($"{w.Id}/{m.Slot}: Rocket needs a splash radius");
                if (m.Archetype is ShotArchetype.Rocket && m.SelfDamageFraction <= 0f) problems.Add($"{w.Id}/{m.Slot}: Rocket needs self damage (WEAP-07)");
            }
            if (w.Ammo == AmmoKind.None)
            {
                var p = w.Mode(ModeSlot.Primary);
                if (p is null || p.AmmoCost != 0) problems.Add($"{w.Id}: a weapon without ammo must have a free primary (WEAP-04 wand rule)");
            }
            else if (!Ammo.TryGetValue(w.Ammo, out var def) || def.Cap <= 0 || def.Small <= 0 || def.Large <= 0)
            {
                problems.Add($"{w.Id}: ammo kind {w.Ammo} has no cap/small/large definition (WEAP-08: a pickup source per kind)");
            }
            var triple = (w.Range, w.Shape, w.Targets);
            if (triples.TryGetValue(triple, out var other))
                problems.Add($"{w.Id}: (range, shape, targets) = {triple} duplicates {other} (WEAP-10: every weapon changes how you fight)");
            else triples[triple] = w.Id;
            if (string.IsNullOrWhiteSpace(w.Rewards)) problems.Add($"{w.Id}: names no positioning it rewards (WEAP-10)");
            var profileItems = new HashSet<int>();
            foreach (var profile in w.ItemProfiles)
            {
                if (!w.DisplayCandidates.Contains(profile.ItemEntry) || !profileItems.Add(profile.ItemEntry))
                    problems.Add($"{w.Id}: profile item {profile.ItemEntry} must be a unique display candidate");
                var single = new WeaponTable { Ammo = Ammo, Weapons = new[] { w with { Modes = profile.Modes, ItemProfiles = Array.Empty<ItemFireProfile>() } } };
                problems.AddRange(single.Validate().Select(p => $"item {profile.ItemEntry}: {p}"));
            }
            if (w.ItemProfiles.Length > 0 && profileItems.Count != w.DisplayCandidates.Length)
                problems.Add($"{w.Id}: every candidate needs an authored fire profile");
        }
        return problems;
    }
}
