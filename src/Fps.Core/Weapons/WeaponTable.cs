using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fps.Core.Weapons;

public enum AmmoKind { None, Shot, Arrows, Mana }

/// <summary>The closed shot vocabulary of FPS-LAW §4 (DEF-05).</summary>
public enum ShotArchetype { Hitscan, Pellets, Bolt, Rocket, Lob, Beam, Pierce, Burst, Charge }

public enum ModeSlot { Primary, Secondary, Tertiary }

/// <summary>DEC-101: how a shot is drawn over its source kit. Guns carry the Workshop's magical bullet, each its own.</summary>
public enum ShotLook { None, Ironbolt, Tracer, Scatter, Starforge, Seeker, Gale, Quarrel }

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
    /// <summary>DEC-101: a second source sound under the first, and the one it makes where it lands.</summary>
    public int LayerSoundKitId { get; init; }
    public int ImpactSoundKitId { get; init; }
    public ShotLook Look { get; init; }
    /// <summary>Colour of the drawn layer. Without one the kit's own element decides.</summary>
    public string? Tint { get; init; }
    /// <summary>Action button art when the kit's own icon would repeat the primary's.</summary>
    public int IconSpellId { get; init; }
    /// <summary>An instant round that bends from the body it struck to the next one in sight, this far at a time.</summary>
    public float ChainYards { get; init; }
    /// <summary>Lead, bolts and arrows: they can find a head and they draw blood. It never depends on what is heard.</summary>
    public bool Physical => KitSpellId is 3018 or 2643 or 1510 or 20904 or 19434;
    public bool Gun => KitSpellId == 3018;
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

    /// <summary>DEC-100: life returned for each enemy a swing or shot strikes. Never above full health.</summary>
    public int LifePerHit { get; init; }

    public float RefireSeconds => RefirePerSecond > 0f ? 1f / RefirePerSecond : 0f;

    /// <summary>Everything one trigger pull can do to one target, or one second of a beam. Upgrades are compared by it.</summary>
    public float Output
    {
        get
        {
            ShotArchetype released = Archetype == ShotArchetype.Charge ? Releases ?? Archetype : Archetype;
            float direct = Damage * (released == ShotArchetype.Pellets ? PelletCount : 1) * Math.Max(1, ReleaseCount);
            return direct + SplashDamage + FieldDamagePerSecond * FieldSeconds;
        }
    }
    /// <summary>Seconds between two uses, including the hold of a charge and the recovery of a super.</summary>
    public float CycleSeconds => Archetype == ShotArchetype.Beam ? 1f : ChargeSeconds + MathF.Max(CooldownSeconds, RefireSeconds);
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
    /// <summary>DEC-100. Stronger weapons that take this slot by force, weakest first.</summary>
    public WeaponUpgrade[] Upgrades { get; init; } = Array.Empty<WeaponUpgrade>();

    public AmmoKind AmmoFor(FireMode mode)=>mode.AmmoType??Ammo;
    public FireMode? Mode(ModeSlot slot) => Array.Find(Modes, m => m.Slot == slot);
}

/// <summary>DEC-100. A later boss's weapon. It replaces whatever the slot held and is never refused.</summary>
public sealed record WeaponUpgrade
{
    public int ItemEntry { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Encounter key of the boss that carries it.</summary>
    public string Boss { get; init; } = "";
    public string Description { get; init; } = "";
    /// <summary>Held size against the family's own. A one-handed model that takes a two-handed slot needs to fill it.</summary>
    public float ViewScale { get; init; } = 1f;
    /// <summary>A flame of this colour burns at the business end while it is held.</summary>
    public string? Glow { get; init; }
    public FireMode[] Modes { get; init; } = Array.Empty<FireMode>();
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
    public (WeaponDefinition Weapon, WeaponUpgrade Upgrade)? UpgradeFrom(string boss)
    {
        foreach (var w in Weapons)
            foreach (var u in w.Upgrades)
                if (u.Boss == boss) return (w, u);
        return null;
    }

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
                if (m.ChainYards != 0 && (!m.InstantHit || m.ChainYards is < 3 or > 20)) problems.Add($"{w.Id}/{m.Slot}: chainYards needs an InstantHit round and 3..20 yd (DEC-101)");
                if (m.Tint is { } colour && !System.Text.RegularExpressions.Regex.IsMatch(colour, "^#[0-9a-fA-F]{6}$")) problems.Add($"{w.Id}/{m.Slot}: tint must be #rrggbb");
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
                if (m.LifePerHit is < 0 or > 10) problems.Add($"{w.Id}/{m.Slot}: lifePerHit must be 0..10");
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
            ValidateUpgrades(w, problems);
            if (w.ItemProfiles.Length > 0 && profileItems.Count != w.DisplayCandidates.Length)
                problems.Add($"{w.Id}: every candidate needs an authored fire profile");
        }
        foreach (var twice in Weapons.SelectMany(w => w.Upgrades).GroupBy(u => u.Boss).Where(g => g.Count() > 1))
            problems.Add($"{twice.Key} carries {twice.Count()} upgrades; a boss hands over one (DEC-100)");
        return problems;
    }

    /// <summary>DEC-100: a swap nobody is asked about must never be a loss. Same buttons, same ammunition, no dearer, always stronger.</summary>
    private void ValidateUpgrades(WeaponDefinition w, List<string> problems)
    {
        FireMode[][] prior = w.ItemProfiles.Length > 0 ? w.ItemProfiles.Select(p => p.Modes).ToArray() : new[] { w.Modes };
        var seen = new HashSet<int>(w.DisplayCandidates);
        foreach (var up in w.Upgrades)
        {
            string tag = $"{w.Id} upgrade {up.ItemEntry}";
            if (string.IsNullOrWhiteSpace(up.Name) || string.IsNullOrWhiteSpace(up.Boss) || !seen.Add(up.ItemEntry))
                problems.Add($"{tag}: needs a name, a boss and an item no earlier tier uses");
            if (up.ViewScale is < .8f or > 1.8f) problems.Add($"{tag}: viewScale must be 0.8..1.8");
            var single = new WeaponTable { Ammo = Ammo, Weapons = new[] { w with { Modes = up.Modes, ItemProfiles = Array.Empty<ItemFireProfile>(), Upgrades = Array.Empty<WeaponUpgrade>() } } };
            problems.AddRange(single.Validate().Select(p => $"{tag}: {p}"));
            foreach (var before in prior)
            {
                if (before.Length != up.Modes.Length) { problems.Add($"{tag}: changes the number of fire modes"); continue; }
                foreach (var (was, now) in before.Zip(up.Modes))
                {
                    if (w.AmmoFor(was) != w.AmmoFor(now) || now.AmmoCost > was.AmmoCost) problems.Add($"{tag}/{now.Slot}: costs more or other ammunition");
                    if (now.Output <= was.Output || now.Output / now.CycleSeconds <= was.Output / was.CycleSeconds) problems.Add($"{tag}/{now.Slot}: is not stronger than what it takes away");
                }
            }
            prior = new[] { up.Modes };
        }
    }
}
