using System.Text.Json;
using System.Text.Json.Serialization;
using Fps.Core.Enemies;

namespace Fps.Core.Encounters;

/// <summary>A boss's pattern: an enemy attack (FPS-LAW §4 archetype through the boss's real spell kit) fired on a
/// cadence while its phase runs. <c>fan</c> launches several projectiles spread over an arc.</summary>
public sealed record EncounterPattern
{
    public string Id { get; init; } = "";
    public EnemyAttack Attack { get; init; } = new();
    /// <summary>Seconds between casts; the first cast comes after <c>initialDelay</c>.</summary>
    public float CadenceSeconds { get; init; } = 5f;
    public float InitialDelaySeconds { get; init; }
    public bool FixedCadence { get; init; }
    public int FanCount { get; init; } = 1;
    public float FanDegrees { get; init; }
    /// <summary>A closet released on every cast of this pattern (ep1.json closet name).</summary>
    public string? ReleasesCloset { get; init; }
}

/// <summary>What a phase adds: patterns by id, a cadence multiplier, an invulnerability window, a closet on entry.</summary>
public sealed record EncounterPhase
{
    public string Id { get; init; } = "";
    /// <summary>HealthBelow fraction (0–1) that starts this phase, or null for the first phase.</summary>
    public float? HealthBelow { get; init; }
    public string[] Patterns { get; init; } = Array.Empty<string>();
    public float CadenceMultiplier { get; init; } = 1f;
    /// <summary>Seconds the boss takes no damage on entering this phase (Shadow Shield); 0 for none.</summary>
    public float InvulnerableSeconds { get; init; }
    public string? ReleasesCloset { get; init; }
    /// <summary>The boss's source yell announcing the phase (ENC-02): text and its broadcast id, sound played by the kit.</summary>
    public string? Say { get; init; }
    public int? SaySpellKit { get; init; }
    public float TellSeconds { get; init; } = 1f;
}

/// <summary>The verbatim vmangos script (ENC-01: transcribed before it is re-timed), kept beside the FPS version.</summary>
public sealed record EncounterSource
{
    public string Script { get; init; } = "";
    public string Path { get; init; } = "";
    public string[] Timers { get; init; } = Array.Empty<string>();
    public string? Note { get; init; }
}

/// <summary>A boss encounter in the MSUIClient schema shape (key, name, entry, provenance, phases) with the FPS re-attack (ENC-01/02/03/08/09).</summary>
public sealed class Encounter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public int SchemaVersion { get; init; }
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public int PrimaryEntry { get; init; }
    public int PatrolGuid { get; init; }
    public string? ActivateAfterEncounter { get; init; }
    public bool RequiresAll { get; init; }
    public bool RequiresStaff { get; init; }
    public bool Unlocked(Func<string, bool> defeated, IEnumerable<string> bosses, bool hasStaff) =>
        (!RequiresStaff || hasStaff) &&
        (ActivateAfterEncounter is null || defeated(ActivateAfterEncounter)) &&
        (!RequiresAll || bosses.All(key => key == Key || defeated(key)));


    public Encounter[] Champions { get; init; } = Array.Empty<Encounter>();
    public int[] SummonEntries { get; init; } = Array.Empty<int>();
    public int[] DisplayIds { get; init; } = Array.Empty<int>();
    /// <summary>DEC-110. A staged finale only enters once its prerequisites are done, at this multiple of source size.</summary>
    public float? RevealScale { get; init; }
    public float Health { get; init; }
    public float SpeedFactor { get; init; } = 0.7f;
    public float DetectionRange { get; init; } = 30f;
    public float CapsuleRadius { get; init; } = 0.5f;
    public float CapsuleHeight { get; init; } = 1.8f;
    public float EyeHeight { get; init; } = 1.4f;
    /// <summary>The boss's melee when the player is in reach (a Burst with arc, DEC-034).</summary>
    public EnemyAttack Melee { get; init; } = new();
    public EncounterSource Source { get; init; } = new();
    public EncounterPattern[] Patterns { get; init; } = Array.Empty<EncounterPattern>();
    public EncounterPhase[] Phases { get; init; } = Array.Empty<EncounterPhase>();
    /// <summary>Door guids that lock on wake and unlock on death (ENC-03); the checkpoint room is the door's.</summary>
    public int[] ArenaDoors { get; init; } = Array.Empty<int>();
    /// <summary>Extra pickups dropped on death beside the run's weapon (ENC-09): the key.</summary>
    public string[] DeathDrops { get; init; } = Array.Empty<string>();
    public string? Note { get; init; }

    public static Encounter Load(string json)
    {
        Encounter e = JsonSerializer.Deserialize<Encounter>(json, Options) ?? throw new InvalidDataException("encounter is empty");
        var problems = e.Validate();
        if (problems.Count > 0) throw new InvalidDataException($"{e.Key} violates FPS-LAW:\n  " + string.Join("\n  ", problems));
        return e;
    }

    public EncounterPattern? Pattern(string id) => Array.Find(Patterns, p => p.Id == id);

    /// <summary>Executable ENC-01/02: 2–3 phases, each adding at most one pattern beyond the previous, every pattern a §4
    /// archetype with a tell ≥ 0.4 s and a push-or-nothing player effect (MOVE-04), a source script named.</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (PrimaryEntry <= 0) problems.Add("needs the creature entry (ENC-01)");
        if (string.IsNullOrWhiteSpace(Source.Script) || string.IsNullOrWhiteSpace(Source.Path)) problems.Add("needs the vmangos script name and path (ENC-01)");
        if (Phases.Length < 2 || Phases.Length > 3) problems.Add($"{Phases.Length} phases; a boss has 2–3 (ENC-02)");
        if (RevealScale is < 1 or > 2) problems.Add("reveal scale must be between 1 and 2 (DEC-110)");
        if (Health < 400 || Health > 6000) problems.Add($"health {Health} outside the Boss band 400–6,000 (§5, DEC-058)");
        var ids = new HashSet<string>();
        foreach (var p in Patterns)
        {
            if (!ids.Add(p.Id)) problems.Add($"pattern {p.Id} duplicated");
            if (!Enum.TryParse<Weapons.ShotArchetype>(p.Attack.Archetype, out _)) problems.Add($"pattern {p.Id}: '{p.Attack.Archetype}' is not a §4 archetype");
            if (p.Attack.TellSeconds < 0.4f) problems.Add($"pattern {p.Id}: tell {p.Attack.TellSeconds} < 0.4 s (ENEMY-03/ENC-02)");
            if (p.Attack.SpellId <= 0 && !(PrimaryEntry == 9476 && p.Attack.Shot is Weapons.ShotArchetype.Burst or Weapons.ShotArchetype.Charge)) problems.Add($"pattern {p.Id}: needs the boss's real spell (ENC-01)");
            if (p.CadenceSeconds <= 0f) problems.Add($"pattern {p.Id}: cadence");
            if (p.Attack.IsProjectile && (p.Attack.ProjectileSpeed <= 0f || p.Attack.ProjectileSpeed > 40f)) problems.Add($"pattern {p.Id}: projectile speed must be 1–40 yd/s (ENEMY-03)");
            // DEC-094/095. A mark must be escapable from its centre at the unboosted run (ENEMY-03), and a rank needs a gap a player fits.
            if (p.Attack.IsMark && (p.Attack.Shot != Weapons.ShotArchetype.Burst || p.Attack.MarkRadius <= 0f || p.Attack.MarkSeconds < 0.4f || p.Attack.MarkRadius + .45f >= 9f * p.Attack.MarkSeconds))
                problems.Add($"pattern {p.Id}: a mark is a Burst with a radius, a 0.4 s warning and time to leave it");
            if (p.Attack.LeadFactor is < 0f or > 1f) problems.Add($"pattern {p.Id}: lead must be 0–1");
            if (p.Attack.LaneSpacing > 0f && (!p.Attack.IsProjectile || p.Attack.LaneSpacing < 2f * (p.Attack.ProjectileRadius + .45f)))
                problems.Add($"pattern {p.Id}: lanes leave no gap for the player");
            if(p.Attack.AfterDash is {} blast)
            {
                if(p.Attack.Shot!=Weapons.ShotArchetype.Charge || p.Attack.DashSpeedFactor<=0 || p.Attack.DashSeconds<=0)problems.Add($"pattern {p.Id}: afterDash needs a moving Charge");
                if(blast.Shot!=Weapons.ShotArchetype.Burst || blast.AfterDash is not null || (blast.SpellId<=0 && PrimaryEntry!=9476) || blast.TellSeconds<.4f)problems.Add($"pattern {p.Id}: afterDash needs one source Burst with a full tell");
                if(blast.Range+.45f>=9f*blast.TellSeconds)problems.Add($"pattern {p.Id}: delayed blast cannot be escaped at baseline speed");
            }
        }
        var seen = new HashSet<string>();
        for (int i = 0; i < Phases.Length; i++)
        {
            var ph = Phases[i];
            if (i == 0 && ph.HealthBelow is not null) problems.Add("the first phase starts on wake");
            if (i > 0 && (ph.HealthBelow is null || ph.HealthBelow <= 0f || ph.HealthBelow >= 1f)) problems.Add($"phase {ph.Id}: needs a HealthBelow fraction");
            if (i > 0 && Phases[i - 1].HealthBelow is { } prev && ph.HealthBelow >= prev) problems.Add($"phase {ph.Id}: HealthBelow must fall");
            int added = ph.Patterns.Count(id => !seen.Contains(id));
            if (i > 0 && added > 1 && ph.CadenceMultiplier == 1f) problems.Add($"phase {ph.Id}: adds {added} patterns; a phase adds or swaps one (ENC-02)");
            if (i > 0 && added == 0 && ph.CadenceMultiplier == 1f && ph.InvulnerableSeconds <= 0f) problems.Add($"phase {ph.Id}: changes nothing (ENC-02)");
            if (i > 0 && string.IsNullOrWhiteSpace(ph.Say)) problems.Add($"phase {ph.Id}: a phase change is announced by the boss's yell (ENC-02)");
            foreach (string id in ph.Patterns) { if (Pattern(id) is null) problems.Add($"phase {ph.Id}: unknown pattern {id}"); seen.Add(id); }
        }
        if (Melee.Damage > 0f && !Melee.IsMelee) problems.Add("melee must be a Burst with an arc");
        return problems;
    }
}

public enum EncounterEvent { Woke, PhaseStarted, Cast, ClosetReleased, InvulnerabilityStarted, InvulnerabilityEnded, Died }

/// <summary>What the runner asks the world to do this tick.</summary>
public readonly record struct EncounterCue(EncounterEvent Event, string? Pattern = null, string? Phase = null, string? Closet = null, string? Say = null);

/// <summary>
/// The boss's timeline (FPS-LAW ENC-01/02, ENG-02): phases by health, patterns by cadence, closets on cast
/// or on phase entry, an invulnerability window on entry. Deterministic and engine-free; the body turns
/// each <see cref="EncounterCue"/> into a tell → fire through the kit, a yell, a closet spawn.
/// </summary>
public sealed class EncounterRunner
{
    private readonly Encounter _e;
    private readonly Dictionary<string, float> _timers = new();
    private readonly List<EncounterCue> _cues = new();
    private int _phase = -1;
    private float _invulnerable;
    private bool _woke;

    public EncounterRunner(Encounter e)
    {
        _e = e;
        Health = e.Health;
    }

    public Encounter Definition => _e;
    public float Health { get; private set; }
    public bool Dead => Health <= 0f;
    public bool Woke => _woke;
    public string? PhaseId => _phase >= 0 && _phase < _e.Phases.Length ? _e.Phases[_phase].Id : null;
    public int PhaseIndex => _phase;
    public bool Invulnerable => _invulnerable > 0f;
    public float Elapsed { get; private set; }
    public int Casts { get; private set; }
    /// <summary>Phase log (phase id, at seconds) for the ENC-02 evidence.</summary>
    public List<(string phase, float at)> PhaseLog { get; } = new();

    public void Wake()
    {
        if (_woke) return;
        _woke = true;
        _cues.Add(new EncounterCue(EncounterEvent.Woke));
        EnterPhase(0);
    }

    /// <summary>The player died inside the arena (ENC-08, DEC-041): the fight starts over. Full health, asleep, no phase,
    /// timers and the shield cleared, the log kept for the evidence trail. Closets the phases released are the world's to
    /// put back.</summary>
    public void Reset()
    {
        Health = _e.Health;
        _woke = false;
        _phase = -1;
        _invulnerable = 0f;
        Elapsed = 0f;
        _timers.Clear();
        _cues.Clear();
        Resets++;
    }

    /// <summary>How many times the encounter restarted after a death inside (evidence for the ENC-08 die-in-arena fixture).</summary>
    public int Resets { get; private set; }

    /// <summary>Damage through the funnel; bosses never flinch (ENEMY-04). Returns true when this killed it.</summary>
    public bool Hit(float damage)
    {
        if (Dead) return false;
        if (!_woke) Wake();
        if (_invulnerable > 0f) return false;
        Health = MathF.Max(0f, Health - damage);
        if (Health <= 0f) { _cues.Add(new EncounterCue(EncounterEvent.Died)); return true; }
        return false;
    }

    public IReadOnlyList<EncounterCue> Step(float dt)
    {
        var cues = new List<EncounterCue>(_cues);
        _cues.Clear();
        if (!_woke || Dead) return cues;
        Elapsed += dt;
        if (_invulnerable > 0f) { _invulnerable -= dt; if (_invulnerable <= 0f) cues.Add(new EncounterCue(EncounterEvent.InvulnerabilityEnded)); }
        // Phase transitions by health (ENC-01 HealthBelow).
        for (int i = _phase + 1; i < _e.Phases.Length; i++)
        {
            if (_e.Phases[i].HealthBelow is { } h && Health / _e.Health < h) { EnterPhase(i); cues.AddRange(_cues); _cues.Clear(); }
            else break;
        }
        if (_phase < 0) return cues;
        var phase = _e.Phases[_phase];
        foreach (string id in phase.Patterns)
        {
            var pattern = _e.Pattern(id);
            if (pattern is null) continue;
            float t = _timers.GetValueOrDefault(id) - dt;
            if (t <= 0f)
            {
                _timers[id] = pattern.CadenceSeconds / (pattern.FixedCadence ? 1f : MathF.Max(0.1f, phase.CadenceMultiplier));
                Casts++;
                cues.Add(new EncounterCue(EncounterEvent.Cast, Pattern: id));
                if (pattern.ReleasesCloset is not null) cues.Add(new EncounterCue(EncounterEvent.ClosetReleased, Closet: pattern.ReleasesCloset));
            }
            else _timers[id] = t;
        }
        return cues;
    }

    private void EnterPhase(int index)
    {
        _phase = index;
        var phase = _e.Phases[index];
        PhaseLog.Add((phase.Id, Elapsed));
        _cues.Add(new EncounterCue(EncounterEvent.PhaseStarted, Phase: phase.Id, Say: phase.Say));
        foreach (string id in phase.Patterns)
            if (!_timers.ContainsKey(id) && _e.Pattern(id) is { } p) _timers[id] = MathF.Max(phase.TellSeconds, p.InitialDelaySeconds);
        if (phase.InvulnerableSeconds > 0f) { _invulnerable = phase.InvulnerableSeconds; _cues.Add(new EncounterCue(EncounterEvent.InvulnerabilityStarted)); }
        if (phase.ReleasesCloset is not null) _cues.Add(new EncounterCue(EncounterEvent.ClosetReleased, Closet: phase.ReleasesCloset));
    }
}
