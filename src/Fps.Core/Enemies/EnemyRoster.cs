using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Fps.Core.Weapons;

namespace Fps.Core.Enemies;

/// <summary>The closed enemy vocabulary of FPS-LAW §5 (DEF-05).</summary>
public enum EnemyArchetype { Fodder, Grunt, Gunner, Caster, Rusher, Charger, Priority, Elemental, Heavy, Brute, Boss }

/// <summary>What an attack may do to the player besides damage (MOVE-04: push or nothing; never control).</summary>
public enum PlayerEffect { None, Push }

// PRES-05. Art direction for the cast, release and contact. No simulation consequences.
public enum SpellForm
{
    None, Shackles, Eclipse, Glacier, Orrery, Hammer, Cleaver, Fangs, Solar,
    Seraph, Rift, Kiln, Storm, Knives, Pinion, Vortex, Mirror, Serpent,
    // DEC-095. The Houndmaster's own forms.
    Pack, Maw, Lash, Howl
}

/// <summary>An enemy's one attack (FPS-LAW §5 grammar). The archetype is a §4 shot archetype (melee is a
/// <see cref="ShotArchetype.Burst"/> with a reach and an arc, DEC-034) or <see cref="Heal"/> for a Priority;
/// the spell is the creature's real spell whose kit presents it (ENEMY-01), 0 for a plain weapon swing.</summary>
public sealed record EnemyAttack
{
    /// <summary>Heal is the Priority's "attack" on an ally (ENEMY §5: no player attack); it is not a §4 shot archetype.</summary>
    public const string Heal = "Heal";

    /// <summary>A §4 archetype name, or "Heal".</summary>
    public string Archetype { get; init; } = "";
    public int SpellId { get; init; }
    /// <summary>AnimationData clip the source model plays for the tell (Attack1H, AttackUnarmed, SpellCastDirected, ReadyRifle…).</summary>
    public string Clip { get; init; } = "AttackUnarmed";
    /// <summary>Telegraph before damage or launch (ENEMY-03: ≥ 0.4 s; Elemental ≥ 0.8 s).</summary>
    public float TellSeconds { get; init; }
    public float Damage { get; init; }
    /// <summary>Melee reach, or the maximum firing range.</summary>
    public float Range { get; init; }
    /// <summary>Burst arc in degrees (360 for a nova, ~120 for a swing).</summary>
    public float ArcDegrees { get; init; } = 360f;
    public bool GroundOnly { get; init; }
    public float WaveSpeed { get; init; }
    public SpellForm Signature { get; init; }
    public string? Accent { get; init; }
    public string AccentColor { get; init; } = "#b757ed";
    public int AccentRank { get; init; }
    // DEC-085: presentation and movement of authored boss specials.
    public int TravelSpellId { get; init; }
    public float TravelScale { get; init; } = 1f;
    public float SpinSpeedFactor { get; init; }
    public bool ParticleRing { get; init; }
    public int FanCount { get; init; } = 1;
    public float FanDegrees { get; init; }
    // DEC-087. Successive salvos sweep a locked line. Zero retains tracking shots.
    public float SweepDegrees { get; init; }
    /// <summary>DEC-094. 0 aims where the player stands, 1 where the current run will put them at impact.
    /// A steady circle strafe no longer answers a led shot; a change of direction does.</summary>
    public float LeadFactor { get; init; }
    /// <summary>DEC-095. Yards between parallel lanes. The fan runs abreast instead of spreading, and each
    /// following rank shifts half a lane into the last one's gaps.</summary>
    public float LaneSpacing { get; init; }
    /// <summary>DEC-095. A body rather than a point: it sweeps this radius, passes through the player once and keeps running.</summary>
    public float ProjectileRadius { get; init; }
    public bool GroundHugging { get; init; }
    /// <summary>DEC-094. Each shot marks the floor and lands there this many seconds later, inside MarkRadius.</summary>
    public float MarkSeconds { get; init; }
    public float MarkRadius { get; init; }
    public bool IsMark => MarkSeconds > 0f;
    /// <summary>DEC-095. A source SoundEntries cue layered over the kit's own tell.</summary>
    public int CueSoundKitId { get; init; }
    public bool AffectsGroundState(bool grounded) => !GroundOnly || grounded;
    /// <summary>Casters and Gunners hold this band from the target (ENEMY-06: 10–20 yd).</summary>
    public float HoldMin { get; init; }
    public float HoldMax { get; init; }
    public float CadenceSeconds { get; init; } = 1f;
    /// <summary>Gunner bursts: shots per attack and the gap between them.</summary>
    public int BurstCount { get; init; } = 1;
    public float BurstInterval { get; init; } = 0.12f;
    public float SpreadDegrees { get; init; }
    public float ProjectileSpeed { get; init; }
    public float SplashRadius { get; init; }
    public float SplashDamage { get; init; }
    public float FieldRadius { get; init; }
    public float FieldSeconds { get; init; }
    public float FieldDamagePerSecond { get; init; }
    public PlayerEffect PlayerEffect { get; init; }
    /// <summary>Knockback speed in yd/s when PlayerEffect is Push.</summary>
    public float PushSpeed { get; init; }
    /// <summary>Charger: dash speed as a multiple of the player's ground speed.</summary>
    public float DashSpeedFactor { get; init; }
    public float DashSeconds { get; init; }
    /// <summary>DEC-073: a locked charge ends in a separately telegraphed stationary Burst.</summary>
    public EnemyAttack? AfterDash { get; init; }
    public float HealAmount { get; init; }

    public bool IsHeal => Archetype == Heal;
    public ShotArchetype Shot => IsHeal ? ShotArchetype.Burst : Enum.Parse<ShotArchetype>(Archetype);
    public bool IsMelee => !IsHeal && Shot == ShotArchetype.Burst && WaveSpeed<=0 && !IsMark && ArcDegrees < 360f;
    public bool IsProjectile => !IsHeal && Shot is ShotArchetype.Bolt or ShotArchetype.Rocket or ShotArchetype.Lob;
}

/// <summary>One roster row (data/game/roster.json; FPS-LAW ENEMY-01..08, SPEC §6).</summary>
public sealed record EnemyRow
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public int Entry { get; init; }
    public int? SourceEquipmentId {get;init;}
    public int[] DisplayIds { get; init; } = Array.Empty<int>();
    public EnemyArchetype Archetype { get; init; }
    public float Health { get; init; }
    /// <summary>DEC-077: gameplay critical sphere; source helmet socket11, or authored hound region (-1). Zero disables.</summary>
    public float HeadRadius { get; init; }
    public int HeadAttachment { get; init; } = -1;
    /// <summary>DEC-086: optional source-local offset at an animated head attachment.</summary>
    public float[]? HeadOffset { get; init; }
    public float SpeedFactor { get; init; }
    /// <summary>DEC-071: zero wakes on unobstructed sight across the room; positive values explicitly limit sight.</summary>
    public float DetectionRange { get; init; }
    public float PainChance { get; init; }
    public float CapsuleRadius { get; init; } = 0.45f;
    public float CapsuleHeight { get; init; } = 1.6f;
    /// <summary>Height of the eye/hand above the feet, for rays and kit sockets.</summary>
    public float EyeHeight { get; init; } = 1.3f;
    public EnemyAttack Attack { get; init; } = new();
    public EnemyAttack? SecondaryAttack { get; init; }
    /// <summary>ENEMY-05/DEC-066: optional supplier cache; ordinary melee and pack animals drop nothing.</summary>
    public string[] Drops { get; init; } = Array.Empty<string>();
    /// <summary>The weapon the ENEMY-02 band is measured with.</summary>
    public string IntendedWeapon { get; init; } = "starter-blunderbuss";
    public string? Note { get; init; }

    public string ModelClipWalk => "Run";
}

/// <summary>The shipped roster and its validator (executable ENEMY-01/02/03/04/05, MOVE-04).</summary>
public sealed class EnemyRoster
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public int SchemaVersion { get; init; }
    public EnemyRow[] Rows { get; init; } = Array.Empty<EnemyRow>();

    public static EnemyRoster Load(string json)
    {
        EnemyRoster roster = JsonSerializer.Deserialize<EnemyRoster>(json, Options) ?? throw new InvalidDataException("roster.json is empty");
        var problems = roster.Validate();
        if (problems.Count > 0) throw new InvalidDataException("roster.json violates FPS-LAW:\n  " + string.Join("\n  ", problems));
        return roster;
    }

    public EnemyRow? Find(string id) => Array.Find(Rows, r => r.Id == id);
    public EnemyRow? ByEntry(int entry) => Array.Find(Rows, r => r.Entry == entry);

    /// <summary>HP and speed bands of FPS-LAW §5 (targets; DEF-03).</summary>
    public static (float hpMin, float hpMax, float speed) Band(EnemyArchetype a) => a switch
    {
        EnemyArchetype.Fodder => (20, 40, 0.6f),
        EnemyArchetype.Grunt => (20, 40, 0.7f),
        EnemyArchetype.Gunner => (20, 40, 0.6f),
        EnemyArchetype.Caster => (20, 40, 0.6f),
        EnemyArchetype.Rusher => (20, 40, 1.1f),
        EnemyArchetype.Charger => (60, 100, 0.8f),
        EnemyArchetype.Priority => (20, 40, 0.9f),
        EnemyArchetype.Elemental => (80, 120, 0.7f),
        EnemyArchetype.Heavy => (180, 360, 0.5f),
        EnemyArchetype.Brute => (180, 360, 0.9f),
        _ => (400, 6000, 1f),
    };

    /// <summary>Time-to-kill band in seconds at the intended weapon (ENEMY-02).</summary>
    public static (float min, float max) TtkBand(EnemyArchetype a) => a switch
    {
        EnemyArchetype.Fodder => (0f, 0.7f),
        EnemyArchetype.Grunt or EnemyArchetype.Gunner or EnemyArchetype.Caster or EnemyArchetype.Rusher or EnemyArchetype.Priority => (.4f, 1.2f),
        EnemyArchetype.Charger or EnemyArchetype.Elemental => (2f, 4.4f),
        EnemyArchetype.Heavy or EnemyArchetype.Brute => (2f, 4f),
        _ => (60f, 150f),
    };

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        var ids = new HashSet<string>();
        foreach (var r in Rows)
        {
            if (string.IsNullOrWhiteSpace(r.Id) || !ids.Add(r.Id)) problems.Add($"{r.Id}: missing or duplicate id");
            if (r.Entry <= 0) problems.Add($"{r.Id}: needs a creature entry from the map-230 snapshot (ENEMY-01)");
            if (r.DisplayIds.Length == 0) problems.Add($"{r.Id}: needs at least one display id (ENEMY-01)");
            var (hpMin, hpMax, _) = Band(r.Archetype);
            if (r.HeadRadius < 0 || r.HeadRadius > .5f || (r.HeadRadius > 0 && r.HeadAttachment is not (-1 or 11 or 17))) problems.Add($"{r.Id}: invalid critical region (DEC-077)");
            if (r.HeadOffset is {} offset && (offset.Length!=3 || offset.Any(v=>!float.IsFinite(v) || Math.Abs(v)>.5f))) problems.Add($"{r.Id}: invalid local head offset (DEC-086)");
            if (r.Health < hpMin || r.Health > Math.Max(hpMax, r.HeadRadius > 0 ? 60 : hpMax)) problems.Add($"{r.Id}: health {r.Health} outside the {r.Archetype} band {hpMin}–{hpMax} (§5)");
            if (r.SpeedFactor <= 0f || r.SpeedFactor > 1.2f) problems.Add($"{r.Id}: speed factor {r.SpeedFactor} out of range");
            if (!float.IsFinite(r.DetectionRange) || r.DetectionRange < 0f) problems.Add($"{r.Id}: detection range must be finite and nonnegative; zero means unrestricted sight (ENEMY-08/DEC-071)");
            if (r.PainChance < 0f || r.PainChance > 1f) problems.Add($"{r.Id}: pain chance out of range (ENEMY-04)");
            if (r.Archetype is EnemyArchetype.Fodder or EnemyArchetype.Grunt or EnemyArchetype.Rusher && (r.PainChance < 0.3f || r.PainChance > 0.7f))
                problems.Add($"{r.Id}: light archetypes flinch 30–70 % (ENEMY-04)");
            var a = r.Attack;
            if (a.IsHeal)
            {
                if (r.Archetype != EnemyArchetype.Priority) problems.Add($"{r.Id}: only a Priority heals");
                if (a.HealAmount <= 0f) problems.Add($"{r.Id}: heal needs an amount");
            }
            else
            {
                if (!Enum.TryParse<ShotArchetype>(a.Archetype, out var shot)) { problems.Add($"{r.Id}: attack archetype '{a.Archetype}' is not in §4"); continue; }
                if (shot == ShotArchetype.Charge && r.Archetype != EnemyArchetype.Charger) problems.Add($"{r.Id}: Charge is the Charger's dash");
                if (a.TellSeconds < 0.4f) problems.Add($"{r.Id}: tell {a.TellSeconds} s < 0.4 s (ENEMY-03)");
                if (r.Archetype == EnemyArchetype.Elemental && a.TellSeconds < 0.8f) problems.Add($"{r.Id}: Elemental tell < 0.8 s (§5)");
                if (r.Archetype == EnemyArchetype.Caster && a.TellSeconds < 0.6f) problems.Add($"{r.Id}: Caster cast pose < 0.6 s (§5)");
                if (a.Damage <= 0f) problems.Add($"{r.Id}: attack needs damage");
                if (a.Range <= 0f) problems.Add($"{r.Id}: attack needs a range");
                if (a.IsProjectile && a.ProjectileSpeed <= 0f) problems.Add($"{r.Id}: projectile needs a speed");
                if (a.IsProjectile && a.ProjectileSpeed > 40f) problems.Add($"{r.Id}: projectile at {a.ProjectileSpeed} yd/s is not dodgeable from 8 yd at 9 yd/s (ENEMY-03)");
                if (shot == ShotArchetype.Rocket && a.SplashRadius <= 0f) problems.Add($"{r.Id}: Rocket needs a splash radius");
                if (shot == ShotArchetype.Lob && a.SplashRadius <= 0f && a.FieldRadius <= 0f) problems.Add($"{r.Id}: Lob needs a splash or a field");
                if (r.Archetype == EnemyArchetype.Gunner && shot != ShotArchetype.Hitscan) problems.Add($"{r.Id}: a Gunner fires Hitscan (§5)");
                if (r.Archetype == EnemyArchetype.Caster && shot is not (ShotArchetype.Bolt or ShotArchetype.Rocket)) problems.Add($"{r.Id}: a Caster fires Bolt or Rocket (§5)");
                if (r.Archetype == EnemyArchetype.Heavy && shot is not (ShotArchetype.Lob or ShotArchetype.Rocket)) problems.Add($"{r.Id}: a Heavy fires Lob or Rocket (§5)");
                if (r.Archetype == EnemyArchetype.Elemental && (shot != ShotArchetype.Burst || a.ArcDegrees < 360f)) problems.Add($"{r.Id}: an Elemental is a radial Burst (§5)");
                if (r.Archetype is EnemyArchetype.Grunt or EnemyArchetype.Rusher or EnemyArchetype.Brute or EnemyArchetype.Fodder && !a.IsMelee && !(r.Archetype==EnemyArchetype.Grunt&&a.WaveSpeed>0&&a.GroundOnly)) problems.Add($"{r.Id}: {r.Archetype} uses a melee strike or a Grunt ground arc (DEC-058)");
                if (r.Archetype == EnemyArchetype.Charger && (a.DashSpeedFactor < 2f || a.DashSeconds <= 0f)) problems.Add($"{r.Id}: a Charger dashes at ≥ 2× (§5)");
                if ((r.Archetype is EnemyArchetype.Caster or EnemyArchetype.Gunner) && (a.HoldMin < 8f || a.HoldMax > 25f || a.HoldMax <= a.HoldMin)) problems.Add($"{r.Id}: ranged rows hold 10–20 yd (ENEMY-06)");
            }
            if (a.PlayerEffect == PlayerEffect.Push && a.PushSpeed <= 0f) problems.Add($"{r.Id}: push needs a speed");
        }
        return problems;
    }

    /// <summary>ENEMY-01 against the snapshot: the entry exists and the attack spell is on its template or spell list.</summary>
    public IReadOnlyList<string> ValidateAgainstSnapshot(JsonArray creatures, IReadOnlySet<int> bakedDisplays)
    {
        var problems = new List<string>();
        var byEntry = creatures.Select(n => n!.AsObject()).ToDictionary(o => o["entry"]!.GetValue<int>());
        foreach (var r in Rows)
        {
            if (!byEntry.TryGetValue(r.Entry, out var c)) { problems.Add($"{r.Id}: entry {r.Entry} is not in data/vmangos/brd/creatures.json"); continue; }
            if (c["name"]?.GetValue<string>() != r.Name) problems.Add($"{r.Id}: name '{r.Name}' differs from the snapshot's '{c["name"]}'");
            var displays = Enumerable.Range(1, 4).Select(i => c[$"display_id{i}"]?.GetValue<int>() ?? 0).Where(d => d > 0).ToHashSet();
            foreach (int d in r.DisplayIds)
            {
                if (!displays.Contains(d)) problems.Add($"{r.Id}: display {d} is not on template {r.Entry} ({string.Join(",", displays)})");
                if (!bakedDisplays.Contains(d)) problems.Add($"{r.Id}: display {d} is not in data/build/creatures.json");
            }
            foreach(var attack in new[]{r.Attack,r.SecondaryAttack}.OfType<EnemyAttack>().Where(a=>a.SpellId>0))
            {
                var spells = Enumerable.Range(1, 4).Select(i => c[$"spell_id{i}"]?.GetValue<int>() ?? 0).Where(s => s > 0).ToHashSet();
                if (c["spell_list"] is JsonObject list && list["spells"] is JsonArray listed)
                    foreach (var s in listed) if (s?["spellId"]?.GetValue<int>() is > 0 and var id) spells.Add(id);
                if (!spells.Contains(attack.SpellId)) problems.Add($"{r.Id}: spell {attack.SpellId} is not on template {r.Entry} or its spell list ({string.Join(",", spells)}) (ENEMY-01)");
            }
        }
        return problems;
    }

    /// <summary>Seconds to kill a row from the first hit with a weapon's primary at close range, continuous fire
    /// (the ENEMY-02 measure before the fixture measures it in the world). Pellets assume all pellets land; a
    /// Rocket's direct target takes the direct damage only (Quake's T_RadiusDamage ignores the entity hit).</summary>
    public static float TimeToKill(EnemyRow row, WeaponDefinition weapon)
    {
        FireMode mode = weapon.Mode(ModeSlot.Primary)!;
        float perShot = mode.Archetype switch
        {
            ShotArchetype.Pellets => mode.Damage * mode.PelletCount,
            _ => mode.Damage,
        };
        int shots = (int)MathF.Ceiling(row.Health / perShot);
        return (shots - 1) * mode.RefireSeconds; // the first hit lands at t = 0
    }
}
