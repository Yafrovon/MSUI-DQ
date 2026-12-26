using Fps.Core.Weapons;

namespace Fps.Core.Enemies;

public enum BrainState { Idle, Chase, Hold, Flee, Tell, Fire, Recover, Flinch, DashTell, Dash, Dead }

public enum MoveMode { None, Toward, Away, Dash }

/// <summary>What the body reports to the brain each tick (ENG-02: the brain never reads engine nodes).</summary>
public readonly record struct Perception(
    /// <summary>Planar distance to the player.</summary>
    float Distance,
    /// <summary>Line of sight to the current target.</summary>
    bool CanSee,
    bool TargetAlive,
    /// <summary>Priority only: distance to the nearest ally below full health, or null.</summary>
    float? AllyDistance,
    bool OnGround,
    bool DashArrived = false);

/// <summary>What the body should do this tick.</summary>
public readonly record struct Intent(MoveMode Move, float SpeedFactor, bool Face, string Clip, bool LoopClip);

public enum BrainEvent { Woke, TellStarted, Fired, DashStarted, Flinched, Died, Retargeted }

/// <summary>
/// One enemy's decisions as a deterministic state machine (FPS-LAW ENEMY-03/04/06/07/08, ENG-02): wake by
/// unobstructed sight (detectionRange 0 is unlimited, DEC-071) or by sound; close, hold a band, or flee by
/// archetype; telegraph every attack for the row's tell before the fire moment; flinch on a pain roll
/// (heavy archetypes only to heavy shots, bosses never); die once; ignore allied damage (DEC-074). The body resolves the fire moment in the world and plays the clips; the brain
/// only says when. A Charger's dash and a Priority's heal are the archetype-specific branches.
/// </summary>
public sealed class EnemyBrain
{
    public const float RecoverSeconds = 0.3f;
    public const float FlinchSeconds = 0.4f;
    public const float InfightSeconds = 8f;
    public const float DashCooldownSeconds = 4f;
    public const float DashRange = 12f;
    public const float FleeRange = 12f;

    private readonly EnemyRow _row;
    private CheckpointRandom _rng;
    private List<BrainEvent> _events = new();
    private float _stateTime;
    private float _cadenceRemaining;
    private float _dashCooldown;
    private int _burstsLeft;
    private float _burstTimer;
    private float _statusRemaining;
    private float _statusFactor = 1f;
    private bool _frozen;
    private float _secondaryCooldown;
    private readonly float _initialSecondaryDelay;

    public EnemyBrain(EnemyRow row, int seed)
    {
        _row = row;
        _rng = new CheckpointRandom(seed);
        Health = row.Health;
        _initialSecondaryDelay = 2.5f + new Random(seed ^ 77).NextSingle()*2.5f;
        _secondaryCooldown = _initialSecondaryDelay;
    }

    // ENC-08. Row and attack definitions are immutable. Events belong to the previous tick.
    public EnemyBrain Copy()
    {
        var copy = (EnemyBrain)MemberwiseClone();
        copy._rng = _rng.Copy();
        copy._events = new();
        return copy;
    }

    private EnemyAttack? _override;

    public EnemyRow Row => _row;
    /// <summary>The attack the current tell will fire: a boss pattern's override, else the row's one attack.</summary>
    public EnemyAttack CurrentAttack => _override ?? _row.Attack;

    /// <summary>Boss mode (ENC-01/02): the encounter runner asks for a cast; the brain telegraphs and fires that attack
    /// in place of the row's own. Ignored while dead or frozen; interrupts a chase or a melee wind-up.</summary>
    public bool BeginAttack(EnemyAttack attack)
    {
        if (Dead || _frozen) return false;
        if(State is BrainState.Fire or BrainState.DashTell or BrainState.Dash)return false;
        if (State == BrainState.Tell && _override is not null) return false; // one cast at a time
        _override = attack;
        if (attack.Shot == ShotArchetype.Charge)
        {
            Enter(BrainState.DashTell);_events.Add(BrainEvent.TellStarted);
            Intent=new Intent(MoveMode.None,0,true,attack.Clip,false);
        }
        else StartTell();
        return true;
    }
    public BrainState State { get; private set; } = BrainState.Idle;
    public float Health { get; private set; }
    public bool Dead => State == BrainState.Dead;
    public int Flinches { get; private set; }
    public int Attacks { get; private set; }
    public int Shots { get; private set; }
    /// <summary>Always 0 (the player); retained for historical QA receipts. DEC-074 disables infighting.</summary>
    public int TargetId { get; private set; }
    public float RetargetRemaining { get; private set; }
    public float TellElapsed => State == BrainState.Tell ? _stateTime : 0f;
    public Intent Intent { get; private set; } = new(MoveMode.None, 0f, false, "Stand", true);
    /// <summary>Movement multiplier from frost effects (DEC-007): 1 normally, the status factor while it lasts.</summary>
    public float StatusSpeedFactor => _statusRemaining > 0f ? _statusFactor : 1f;

    /// <summary>A Priority's heal landing on this one (never above the row's health).</summary>
    public void HealBy(float amount)
    {
        if (Dead || amount <= 0f) return;
        Health = MathF.Min(_row.Health, Health + amount);
    }

    /// <summary>DEC-032: back to full health, idle, no target, no status (a living enemy after the player's death).</summary>
    public void Reset(float? health = null)
    {
        if (Dead) return;
        Health = Math.Clamp(health ?? _row.Health, 1, _row.Health);
        State = BrainState.Idle;
        _stateTime = 0f;
        _cadenceRemaining = 0f;
        _dashCooldown = 0f;
        _burstsLeft = 0;
        _statusRemaining = 0f;
        _statusFactor = 1f;
        _frozen = false;
        TargetId = 0;
        RetargetRemaining = 0f;
        _override = null;
        _secondaryCooldown=_initialSecondaryDelay;
        Intent = new Intent(MoveMode.None, 0f, false, "Stand", true);
    }

    /// <summary>Sound wake (ENEMY-08).</summary>
    public void Alert()
    {
        if (State == BrainState.Idle) Enter(BrainState.Chase);
    }

    /// <summary>The one damage funnel's enemy side (WEAP-06, ENEMY-04, ENEMY-07). Returns true if this killed it.</summary>
    public bool Hit(float damage, ShotArchetype archetype, int attackerId = 0)
    {
        if (Dead || attackerId != 0) return false; // DEC-074: enemy friendly fire is never accepted.
        Health -= damage;
        if (Health <= 0f) { Health = 0f; Enter(BrainState.Dead); _events.Add(BrainEvent.Died); return true; }
        bool heavyShot = archetype is ShotArchetype.Rocket or ShotArchetype.Charge or ShotArchetype.Pierce;
        bool canFlinch = _row.Archetype switch
        {
            EnemyArchetype.Boss => false,
            EnemyArchetype.Heavy or EnemyArchetype.Brute => heavyShot,
            _ => true,
        };
        if (canFlinch && State != BrainState.Flinch && _rng.NextDouble() < _row.PainChance) { _override = null; Enter(BrainState.Flinch); Flinches++; _events.Add(BrainEvent.Flinched); }
        else if (State == BrainState.Idle) { Enter(BrainState.Chase); _events.Add(BrainEvent.Woke); }
        return false;
    }

    /// <summary>Frost staff statuses (enemies only, MOVE-04/DEC-007): Slow and Chill scale speed, Freeze stops movement and attacks.</summary>
    public void ApplyStatus(StatusEffect status)
    {
        _statusRemaining = MathF.Max(_statusRemaining, status.Seconds);
        _statusFactor = status.Kind == "Freeze" ? 0f : status.Factor;
        _frozen = status.Kind == "Freeze";
    }

    /// <summary>Priority heal target bookkeeping is the body's; the brain only asks for it via Perception.</summary>
    public IReadOnlyList<BrainEvent> Step(in Perception p, float dt)
    {
        _events.Clear();
        _stateTime += dt;
        if (_cadenceRemaining > 0f) _cadenceRemaining -= dt;
        if (_dashCooldown > 0f) _dashCooldown -= dt;
        if (_statusRemaining > 0f) { _statusRemaining -= dt; if (_statusRemaining <= 0f) { _statusFactor = 1f; _frozen = false; } }
        if (RetargetRemaining > 0f) { RetargetRemaining -= dt; if (RetargetRemaining <= 0f) { TargetId = 0; _events.Add(BrainEvent.Retargeted); } }
        if (TargetId != 0 && !p.TargetAlive) { TargetId = 0; RetargetRemaining = 0f; _events.Add(BrainEvent.Retargeted); }

        EnemyAttack a = _row.Attack;
        float speed = _row.SpeedFactor * StatusSpeedFactor;
        Intent = new Intent(MoveMode.None, speed, false, "Stand", true);
        if (Dead) return _events;
        if (_frozen && State is not (BrainState.Flinch or BrainState.Dead)) { Intent = new Intent(MoveMode.None, 0f, false, "Stand", true); return _events; }
        if (State != BrainState.Idle) _secondaryCooldown-=dt;
        if(State is BrainState.Chase or BrainState.Hold or BrainState.Flee && _row.SecondaryAttack is {} secondary && _secondaryCooldown<=0 && p.CanSee && p.Distance<=secondary.Range)
        {
            _override=secondary;_secondaryCooldown=secondary.CadenceSeconds*(.85f+_rng.NextSingle()*.3f);StartTell();return _events;
        }

        switch (State)
        {
            case BrainState.Idle:
                if (p.CanSee && (_row.DetectionRange <= 0 || p.Distance <= _row.DetectionRange))
                { Enter(BrainState.Chase); _events.Add(BrainEvent.Woke); Decide(p, a, speed); }
                break;
            case BrainState.Chase:
            case BrainState.Hold:
            case BrainState.Flee:
                Decide(p, a, speed);
                break;
            case BrainState.Dash:
                var dash=CurrentAttack;
                Intent = new Intent(MoveMode.Dash, dash.DashSpeedFactor * StatusSpeedFactor, false, "Run", true);
                if (p.DashArrived || (dash.AfterDash is null && p.Distance <= dash.Range) || _stateTime >= dash.DashSeconds)
                {
                    if(dash.AfterDash is {} followup)_override=followup;
                    StartTell();
                }
                break;
            case BrainState.DashTell:
                var charge=CurrentAttack;
                Intent=new Intent(MoveMode.None,speed,true,charge.Clip,false);
                if(_stateTime>=charge.TellSeconds)
                {Enter(BrainState.Dash);_events.Add(BrainEvent.DashStarted);Intent=new Intent(MoveMode.Dash,charge.DashSpeedFactor,false,"Run",true);}
                break;
            case BrainState.Tell:
                Intent = new Intent(MoveMode.None, speed, true, CurrentAttack.Clip, false);
                if (_stateTime >= CurrentAttack.TellSeconds) { Enter(BrainState.Fire); Fire(); }
                break;
            case BrainState.Fire:
                Intent = CurrentAttack.SpinSpeedFactor > 0
                    ? new Intent(MoveMode.Toward, CurrentAttack.SpinSpeedFactor, true, CurrentAttack.Clip, true)
                    : new Intent(MoveMode.None, speed, true, CurrentAttack.Clip, false);
                if (_burstsLeft > 0)
                {
                    _burstTimer -= dt;
                    if (_burstTimer <= 0f) { Fire(); }
                }
                else { _override = null; Enter(BrainState.Recover); }
                break;
            case BrainState.Recover:
                Intent = new Intent(MoveMode.None, speed, true, "Stand", true);
                if (_stateTime >= RecoverSeconds) Enter(BrainState.Chase);
                break;
            case BrainState.Flinch:
                Intent = new Intent(MoveMode.None, speed, false, "CombatWound", false);
                if (_stateTime >= FlinchSeconds) Enter(BrainState.Chase);
                break;
        }
        return _events;
    }

    private void Decide(in Perception p, EnemyAttack a, float speed)
    {
        bool ready = _cadenceRemaining <= 0f;
        if (a.IsHeal)
        {
            // Priority: heal a hurt ally in range when ready; otherwise keep away from the player.
            if (ready && p.AllyDistance is { } d && d <= a.Range) { StartTell(); return; }
            if (p.Distance < FleeRange && p.CanSee) { State = BrainState.Flee; Intent = new Intent(MoveMode.Away, speed, false, "Run", true); }
            else { State = BrainState.Hold; Intent = new Intent(MoveMode.None, speed, true, "Stand", true); }
            return;
        }
        if (a.HoldMin > 0f)
        {
            // Casters and Gunners keep the band (ENEMY-06) and fire from it when they can see the target.
            if (p.Distance > a.HoldMax || !p.CanSee) { State = BrainState.Chase; Intent = new Intent(MoveMode.Toward, speed, true, "Run", true); return; }
            if (p.Distance < a.HoldMin) { State = BrainState.Hold; Intent = new Intent(MoveMode.Away, speed, true, "Run", true); if (ready && p.Distance <= a.Range) StartTell(); return; }
            State = BrainState.Hold;
            Intent = new Intent(MoveMode.None, speed, true, "Stand", true);
            if (ready && p.Distance <= a.Range) StartTell();
            return;
        }
        if (_row.Archetype == EnemyArchetype.Elemental)
        {
            // Elemental: close, then detonate when the target is inside the burst radius.
            if (p.Distance <= a.Range * 0.8f) { if (ready) StartTell(); else Intent = new Intent(MoveMode.None, speed, true, "Stand", true); }
            else { State = BrainState.Chase; Intent = new Intent(MoveMode.Toward, speed, true, "Run", true); }
            return;
        }
        // Melee (Fodder, Grunt, Rusher, Brute, Charger): close and swing; the Charger dashes first from mid range.
        if (p.Distance <= a.Range * 0.9f)
        {
            if (ready) StartTell(); else Intent = new Intent(MoveMode.None, speed, true, "Stand", true);
            return;
        }
        if (_row.Archetype == EnemyArchetype.Charger && a.DashSpeedFactor > 0f && _dashCooldown <= 0f && p.CanSee && p.Distance <= DashRange && p.Distance > a.Range * 2f)
        {
            Enter(BrainState.DashTell);
            _dashCooldown = DashCooldownSeconds;
            _events.Add(BrainEvent.TellStarted);
            Intent = new Intent(MoveMode.None, speed, true, "Ready1H", true);
            return;
        }
        State = BrainState.Chase;
        Intent = new Intent(MoveMode.Toward, speed, true, "Run", true);
    }

    private void StartTell()
    {
        Enter(BrainState.Tell);
        Attacks++;
        _events.Add(BrainEvent.TellStarted);
        Intent = new Intent(MoveMode.None, _row.SpeedFactor, true, CurrentAttack.Clip, false);
    }

    private void Fire()
    {
        EnemyAttack a = CurrentAttack;
        if (_burstsLeft == 0) { _burstsLeft = Math.Max(1, a.BurstCount); _cadenceRemaining = a.CadenceSeconds; }
        _burstsLeft--;
        _burstTimer = a.BurstInterval;
        Shots++;
        _events.Add(BrainEvent.Fired);
    }

    private void Enter(BrainState next)
    {
        State = next;
        _stateTime = 0f;
        if (next != BrainState.Fire) _burstsLeft = 0;
    }
}
