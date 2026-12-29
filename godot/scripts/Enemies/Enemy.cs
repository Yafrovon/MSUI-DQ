using Arpg.Client.World;
using Arpg.Core;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Movement;
using Fps.Core.Weapons;
using Fps.Client.World;
using Godot;

namespace Fps.Client.Enemies;

/// <summary>
/// An enemy body (FPS-LAW ENEMY-01..08, ENG-02): the roster row's real creature, driven by the
/// engine-free <see cref="EnemyBrain"/>. Each physics tick the body reports what it perceives
/// (distance, line of sight, a hurt ally), the brain answers with a movement intent, a clip and
/// events, and the body moves with Jolt along the navmesh, faces its target, plays the source clips,
/// and resolves the fire moment in the world: a melee arc, a radial burst, a locked-aim hitscan ray,
/// a projectile, or a heal. Every hit goes through the one damage funnel; hits on other enemies carry
/// the attacker's id so the victim retargets (infighting, ENEMY-07). Death plays the source death
/// clip and leaves the corpse; the game spawns the row's drop.
/// </summary>
public partial class Enemy : CharacterBody3D, IHittable
{
    public const uint EnemyLayer = 1u << 4;
    private const float Gravity = 22f;
    private const float CorpseSeconds = 30f;
    private const float OtherFloor = 2.6f;
    private float PlayerGroundSpeed => _player.Tuning.GroundSpeed;

    private readonly EnemyRow _row;
    private EnemyBrain _brain;
    private readonly CreatureVisual _visuals;
    private readonly PlayerBody _player;
    private readonly Action<float, Vector3> _damagePlayer;
    private readonly Func<IReadOnlyList<Enemy>> _enemies;
    private readonly PackSpellVisuals? _spells;
    private readonly Node3D _fxRoot;
    private readonly Dictionary<int, SpellPresentationVariant> _variants = new();
    private Fps.Core.CheckpointRandom _spread;
    private Node3D _model = null!;
    private Node3D? _headSocket;
    private EnemyHeadArea? _headArea;
    public Rid? HeadRid=>_headArea?.GetRid();
    public Vector3 HeadCenter => _headSocket is not null ? _headSocket.ToGlobal(HeadSocketOffset) : GlobalPosition+Vector3.Up*_row.EyeHeight+_facing*.35f;
    private Vector3 HeadSocketOffset => _row.HeadOffset is {Length:3} p ? new Vector3(p[0],p[1],p[2]) : Vector3.Down*(.1f/_modelScale);
    private Basis _modelTurn = Basis.Identity;
    private float _modelScale = 1f;
    internal float CastHeight { get; private set; }
    private Vector3[] _routePoints=Array.Empty<Vector3>();
    private Vector3 _pathGoal;
    private int _routePoint;
    private float _pathRefresh;
    private bool _hasPathTarget;
    private bool _idleCollision;
    private float _stepRetry;
    private float _idleSightRemaining;
    private bool _idleCanSee;
    public int StepUps {get;private set;}
    public object SourceMotionDiagnostics()=>new{feet=GlobalPosition.ToString(),velocity=Velocity.ToString(),onFloor=IsOnFloor(),sourceTarget=Patrol?.Target.ToString(),navTarget=_pathGoal.ToString(),projectedTarget=NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap,_pathGoal).ToString(),finished=_routePoint>=_routePoints.Length,contacts=Enumerable.Range(0,GetSlideCollisionCount()).Select(i=>new{normal=GetSlideCollision(i).GetNormal().ToString(),collider=GetSlideCollision(i).GetCollider()?.ToString()}).ToArray()};
    private Vector3 _facing = Vector3.Forward;
    private Vector3 _lockedAim;
    private Vector3 _dashDirection;
    private Vector3 _dashEnd;
    private bool _dashBlocked;
    private Node3D? _castFx;
    private Node3D? _compositionFx;
    private string _clip = "";
    private int _idlePenalty;
    private readonly PhysicsRayQueryParameters3D _sightQuery=PhysicsRayQueryParameters3D.Create(Vector3.Zero,Vector3.Zero,RegionScene.WorldLayer|RegionScene.TerrainLayer);
    private string _armedReady="Stand";
    public int EquipmentCount {get;private set;}

    public EnemyRow Row => _row;
    public EnemyBrain Brain => _brain;
    internal PlayerBody Target => _player;
    /// <summary>Boss mode (ENC-01/02): the runner owns the health and the pattern timeline; the brain moves and melees.</summary>
    public EncounterRunner? Encounter { get; init; }
    public Func<bool>? ActivationReady { get; init; }
    public bool ActivationHeld => Encounter is { Woke: false } && ActivationReady?.Invoke()==false;
    private float _spinAngle;
    private int _fanCount = 1, _salvo;
    private float _fanDegrees;
    private readonly Queue<EncounterPattern> _queuedCasts=new();
    private Node3D? _shieldFx;
    public event Action<Enemy>? BossWoke;
    public event Action<Enemy, string, string?>? BossPhase;
    public event Action<Enemy, string>? BossCloset;
    public int Id { get; }
    public int SourceSeed { get; }
    public int DisplayId {get;private set;}
    public event Action<Enemy,string>? Vocal;
    public event Action<Enemy,HitInfo>? HitPresented;
    public event Action<Enemy>? HeadshotLanded;
    public int HeadshotHits {get;private set;}
    public float Health => Encounter?.Health ?? _brain.Health;
    public bool Dead => Encounter?.Dead ?? _brain.Dead;
    public string CurrentState => _brain.State.ToString();
    public int FlinchCount => _brain.Flinches;
    public int AttacksLanded { get; private set; }
    public float DamageDealtToPlayer { get; private set; }
    public int ProjectilesLaunched { get; private set; }
    public int HealsCast { get; private set; }
    public int GroundBurstHits { get; private set; }
    public int GroundBurstJumps { get; private set; }
    public int LandedDamageHits {get;private set;}
    public Dictionary<int,int> CastsBySpell {get;}=new();
    public int InfightHits { get; private set; }
    /// <summary>Where it was placed; a checkpoint restore sends living enemies back here (DEC-032).</summary>
    public Vector3 SpawnPoint { get; set; }
    public float SpawnYaw { get; private set; }
    public void SetSpawnFacing(float yaw) { SpawnYaw=yaw; Face(new Basis(Vector3.Up,yaw)*Vector3.Forward); }
    public Fps.Core.Movement.Patrol? Patrol { get; set; }
    public Fps.Core.Movement.Wander? Wander {get;set;}
    public int SourceGuid {get;set;}
    public float SourceWalkSpeed {get;set;}=2.5f;
    public Vector3 FacingDirection=>_facing;
    public Func<Enemy?>? FormationLeader {get;set;}
    public float FormationDistance {get;set;}
    public float FormationAngle {get;set;}
    public event Action? BlockedHit;
    public event Action<Enemy>? Woke;
    /// <summary>The enemy this one is fighting instead of the player (ENEMY-07), or null.</summary>
    public Enemy? InfightTarget { get; private set; }
    public event Action<Enemy>? Died;
    public event Action<Enemy>? TellStarted;
    public event Action<Enemy>? Fired;
    /// <summary>DEC-095. A source sound layered over the kit's own tell.</summary>
    public event Action<Enemy, int>? Cue;
    public int MarksPlaced { get; private set; }

    private static int _nextId = 1;

    public Enemy(EnemyRow row, CreatureVisual visuals, PlayerBody player, Action<float, Vector3> damagePlayer, Func<IReadOnlyList<Enemy>> enemies, PackSpellVisuals? spells, Node3D fxRoot, int seed)
    {
        _row = row;
        _visuals = visuals;
        _player = player;
        _damagePlayer = damagePlayer;
        _enemies = enemies;
        _spells = spells;
        _fxRoot = fxRoot;
        _brain = new EnemyBrain(row, seed);
        _spread = new Fps.Core.CheckpointRandom(seed * 31 + 7);
        Id = _nextId++;
        _idleSightRemaining = (Id % 6) / 60f;
        SourceSeed = seed;
        Name = $"{row.Id}_{Id}";
    }

    public override void _Ready()
    {
        CollisionLayer = EnemyLayer;
        CollisionMask = RegionScene.WorldLayer | RegionScene.TerrainLayer | EnemyLayer | PlayerBody.PlayerLayer;
        FloorSnapLength = 0.5f;
        FloorMaxAngle = Mathf.DegToRad(50f);
        float height = Math.Max(_row.CapsuleHeight, _row.CapsuleRadius * 2f + 0.05f);
        AddChild(new CollisionShape3D { Name = "Capsule", Shape = new CapsuleShape3D { Radius = _row.CapsuleRadius, Height = height }, Position = new Vector3(0f, height * 0.5f, 0f) });
        int display = _row.DisplayIds[Math.Abs(Id) % _row.DisplayIds.Length];
        DisplayId=display;
        _model = _visuals.Instantiate(display);
        (EquipmentCount,_armedReady)=_visuals.Equip(_model,_row);
        _modelScale = _visuals.Scale(display) * (Encounter?.Definition.RevealScale ?? 1f);
        _model.Scale = Vector3.One * _modelScale;
        // ENEMY-01 / PRES-05. The large golems and molten giants extend well
        // above their gameplay capsule. Base the windup on the bare M2 bounds.
        CastHeight = _row.EyeHeight;
        if (Encounter != null)
        {
            float crown = PackGltf.FindNodes<MeshInstance3D>(_model)
                .Where(m => !m.Name.ToString().StartsWith("Equipped_"))
                .Select(m => m.GetAabb().End.Y * _modelScale).DefaultIfEmpty().Max();
            CastHeight = Math.Clamp(crown * .69f, _row.EyeHeight, Math.Max(8f,_row.EyeHeight));
        }
        Girth = Crowd.Girth(PackGltf.FindNodes<MeshInstance3D>(_model).Where(m => m.Visible && !m.Name.ToString().StartsWith("Equipped_"))
            .Select(m => m.GetAabb()).Aggregate((Aabb?)null, (all, box) => all?.Merge(box) ?? box) is { } drawn ? (drawn.Size.X + drawn.Size.Z) * .25f * _modelScale : 0, _row.CapsuleRadius);
        // The turn that brings the model's own forward axis onto −Z, so LookingAt(dir) points its face at dir.
        Vector3 forward = _visuals.Forward(display);
        _modelTurn = forward == Vector3.Back ? new Basis(Vector3.Up, Mathf.Pi) : forward == Vector3.Left ? new Basis(Vector3.Up, -Mathf.Pi / 2f) : forward == Vector3.Right ? new Basis(Vector3.Up, Mathf.Pi / 2f) : Basis.Identity;
        AddChild(_model);
        if (_row.HeadRadius>0 && _row.HeadAttachment>=0) _headSocket=_model.FindChild("Attachment_"+_row.HeadAttachment,true,false) as Node3D;
        if (_row.HeadRadius>0)
        {
            _headArea=new EnemyHeadArea(this,_row.HeadRadius);
            // Source animated helmet socket. This query-only area never changes movement collision.
            if (_headSocket is not null){_headSocket.AddChild(_headArea);_headArea.Position=HeadSocketOffset;_headArea.Scale=Vector3.One/_modelScale;}
            else if (_row.HeadAttachment<0){AddChild(_headArea);_headArea.Position=ToLocal(HeadCenter);}
            else {_headArea.Free();_headArea=null;GD.PushError($"Missing source head socket for {DisplayId}");}
        }
        var visibility=new VisibleOnScreenNotifier3D { Aabb=new Aabb(new Vector3(-Math.Max(2,_row.CapsuleRadius*3),-1,-Math.Max(2,_row.CapsuleRadius*3)),new Vector3(Math.Max(4,_row.CapsuleRadius*6),height+2,Math.Max(4,_row.CapsuleRadius*6))) };
        AddChild(visibility);
        visibility.ScreenEntered+=()=>_model.ProcessMode=ProcessModeEnum.Inherit;
        visibility.ScreenExited+=()=>_model.ProcessMode=ProcessModeEnum.Disabled;
        _model.ProcessMode=ProcessModeEnum.Disabled; // Never-seen actors do not emit ScreenExited.
        VanillaWorldMaterials.Apply(_model);
        Play("Stand", loop: true);

    }

    // ── tick ─────────────────────────────────────────────────────────────────

    public static bool ProfileTiming {get;set;}
    public static readonly Dictionary<string,double> ProfileMilliseconds=new();
    private static long ProfileStart()=>ProfileTiming?System.Diagnostics.Stopwatch.GetTimestamp():0;
    private static void ProfileEnd(string name,long start){if(start!=0)ProfileMilliseconds[name]=ProfileMilliseconds.GetValueOrDefault(name)+System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;}
    public override void _PhysicsProcess(double delta)
    {long start=ProfileStart();try{TickBody(delta);}finally{ProfileEnd("enemy-total",start);}}
    private void TickBody(double delta)
    {
        float dt = (float)delta;
        _pathRefresh=Math.Max(0,_pathRefresh-dt);
        _stepRetry=Math.Max(0,_stepRetry-dt);
        Vector3 velocity = Velocity;
        velocity.Y = IsOnFloor() ? 0f : velocity.Y - Gravity * dt;
        if (Dead) { Velocity = new Vector3(0f, velocity.Y, 0f); MoveAndSlide(); return; }

        if (ActivationHeld) { Velocity=new Vector3(0,velocity.Y,0); if(!IsOnFloor())MoveAndSlide(); return; }

        if (Stranded(dt)) return;

        InfightTarget = null; // DEC-074: source factions never create NPC combat teams.
        Node3D target = _player;
        Vector3 targetFeet = target.GlobalPosition;
        Vector3 toTarget = targetFeet - GlobalPosition;
        float distance = new Vector2(toTarget.X, toTarget.Z).Length();
        // DEC-093. BRD stacks its halls. A hound on the floor below stands at zero planar distance and bit through the arena.
        if (Math.Abs(toTarget.Y) > OtherFloor) distance = toTarget.Length();
        bool idleSight = _brain.State == BrainState.Idle;
        bool inSightRange = _row.DetectionRange <= 0 || distance <= _row.DetectionRange;
        bool canSee;
        if (idleSight)
        {
            _idleSightRemaining -= dt;
            if (_idleSightRemaining <= 0)
            { _idleCanSee = inSightRange && CanSee(target); _idleSightRemaining = .1f; }
            canSee = _idleCanSee && inSightRange;
        }
        else canSee = CanSee(target);
        if(idleSight && !canSee && Patrol is null && Wander is null && FormationLeader is null && IsOnFloor())
        {Velocity=Vector3.Zero;return;} // Keep cheap idle physics, never skip room-wide sight acquisition.
        float? ally = _row.Attack.IsHeal ? NearestHurtAlly()?.GlobalPosition.DistanceTo(GlobalPosition) : null;
        bool dashArrived=_brain.State==BrainState.Dash && (_dashBlocked || (_dashEnd-GlobalPosition).Dot(_dashDirection)<=.7f);
        var perception = new Perception(distance, canSee, TargetAlive: InfightTarget is null || !InfightTarget.Dead, ally, IsOnFloor(),dashArrived);
        IReadOnlyList<BrainEvent> events = _brain.Step(perception, dt);
        if (Encounter is not null) RunEncounter(dt);
        Intent intent = _brain.Intent; // BeginAttack changes movement immediately: stop during the cast tell.

        // Move.
        Vector3 planar = Vector3.Zero;
        Vector3 flat = new Vector3(toTarget.X, 0f, toTarget.Z);
        Vector3 dir = flat.LengthSquared() > 1e-4f ? flat.Normalized() : _facing;
        switch (intent.Move)
        {
            case MoveMode.Toward:
                planar = PathDirection(targetFeet, dir) * (PlayerGroundSpeed * intent.SpeedFactor);
                break;
            case MoveMode.Away:
                planar = -dir * (PlayerGroundSpeed * intent.SpeedFactor);
                break;
            case MoveMode.Dash:
                planar = (_dashDirection.LengthSquared()>.01f?_dashDirection:dir) * (PlayerGroundSpeed * intent.SpeedFactor);
                if(_brain.CurrentAttack.AfterDash is not null)planar=planar.LimitLength(Math.Max(0,(_dashEnd-GlobalPosition).Dot(_dashDirection))/Math.Max(dt,.001f));
                break;
        }
        if(_brain.State is BrainState.Chase or BrainState.Hold or BrainState.Flee)
        {
            // DEC-073: colliding local steering, not relocation of the source spawn.
            Vector3 separate=Vector3.Zero;
            foreach(var other in _enemies())
            {
                if(ReferenceEquals(this,other)||!GodotObject.IsInstanceValid(other)||other.Dead||Math.Abs(other.GlobalPosition.Y-GlobalPosition.Y)>3)continue;
                Vector3 away=(GlobalPosition-other.GlobalPosition) with{Y=0};
                float desired=_row.CapsuleRadius+other.Row.CapsuleRadius+.9f,d=away.Length();
                if(d>=desired)continue;
                separate+=(d>.01f?away/d:Vector3.Right*(Id<other.Id?-1:1))*(1-d/desired);
            }
            planar=(planar+separate*PlayerGroundSpeed*.6f*_brain.StatusSpeedFactor).LimitLength(PlayerGroundSpeed*_row.SpeedFactor*_brain.StatusSpeedFactor);
        }
        // Source idle formations can pass their own members as in the MMO. FPS combat
        // bodies still block one another; keep world and player collision in both modes.
        bool idle=_brain.State==BrainState.Idle;
        if(idle!=_idleCollision){SetCollisionMaskValue(5,!idle);_idleCollision=idle;}
        if (_brain.State == BrainState.Idle)planar=KeepOutOfBodies(SourceIdleMovement(dt),SourceWalkSpeed*(PlayerGroundSpeed/9f)); // patrols only: a fight keeps the movement it was tuned with
        if (NavQuery.Graph is not null && planar.LengthSquared() > .1f && IsOnFloor() && OverTheEdge(planar.Normalized()))
        { planar = Vector3.Zero; if (_brain.State == BrainState.Dash) _dashBlocked = true; }
        if(IsOnFloor()&&_stepRetry<=0&&planar.LengthSquared()>.1f&&new Vector2(Velocity.X,Velocity.Z).LengthSquared()<planar.LengthSquared()*.25f)
        {TrySourceStep(planar*dt);_stepRetry=.2f;}
        Velocity = new Vector3(planar.X, velocity.Y, planar.Z);
        if(planar.LengthSquared()>.001f || !IsOnFloor())MoveAndSlide();
        if(_brain.State==BrainState.Dash && planar.LengthSquared()>.1f)
            _dashBlocked=Enumerable.Range(0,GetSlideCollisionCount()).Any(i=>Math.Abs(GetSlideCollision(i).GetNormal().Y)<.5f);

        // Face and animate.
        if (intent.Face && flat.LengthSquared() > 1e-4f) Face(dir);
        else if (planar.LengthSquared() > 1e-4f) Face(planar.Normalized());
        if(_brain.State==BrainState.Fire && _brain.CurrentAttack.SpinSpeedFactor>0)
        { _spinAngle+=dt*Mathf.Tau*2.5f; _model.RotateY(_spinAngle); }
        else _spinAngle=0;
        string clip = intent.Clip;
        if (_brain.State == BrainState.Idle && planar.LengthSquared()>0.1f) clip="Walk";
        if (clip == "Run" && Velocity is { X: var vx, Z: var vz } && new Vector2(vx, vz).Length() < 0.5f) clip = "Stand";
        Play(clip, intent.LoopClip);

        foreach (BrainEvent e in events)
        {
            switch (e)
            {
                case BrainEvent.TellStarted:
                    _salvo = 0;
                    _lockedAim = Chest(target) - Eye();
                    if(_brain.State==BrainState.DashTell){_dashEnd=targetFeet;_dashDirection=(_lockedAim with{Y=0}).Normalized();_dashBlocked=false;}
                    Play(_brain.CurrentAttack.Clip, loop: false, restart: true);
                    PresentCast();
                    TellStarted?.Invoke(this);
                    break;
                case BrainEvent.Fired:
                    if (_salvo > 0 && Encounter is not null && _brain.CurrentAttack is { SpinSpeedFactor: <= 0f, BurstInterval: >= .7f } again) Play(again.Clip, loop: false, restart: true);
                    Resolve(target);
                    Fired?.Invoke(this);
                    break;
                case BrainEvent.Flinched:
                    Vocal?.Invoke(this,"pain");
                    Play("CombatWound", loop: false, restart: true);
                    ExpireCast();
                    break;
                case BrainEvent.Died:
                    Die();
                    break;
                case BrainEvent.DashStarted:
                    _dashDirection=(_lockedAim with{Y=0}).Normalized();break;
                case BrainEvent.Woke: Vocal?.Invoke(this,"aggro");Woke?.Invoke(this);break;
            }
        }
    }

    /// <summary>The encounter timeline (ENC-01/02): the runner wakes with the brain, and its cues become casts through
    /// the brain's attack override, closets, phase yells and the Shadow Shield window.</summary>
    private void RunEncounter(float dt)
    {
        EncounterRunner runner = Encounter!;
        if (!runner.Woke && _brain.State != BrainState.Idle) { runner.Wake(); }
        if (_queuedCasts.TryPeek(out var pending) && _brain.BeginAttack(pending.Attack)) { _fanCount = Math.Max(1, pending.FanCount); _fanDegrees = pending.FanDegrees; _queuedCasts.Dequeue(); }
        foreach (EncounterCue cue in runner.Step(dt))
        {
            switch (cue.Event)
            {
                case EncounterEvent.Woke: BossWoke?.Invoke(this); break;
                case EncounterEvent.PhaseStarted:
                    BossPhase?.Invoke(this, cue.Phase ?? "", cue.Say);
                    var phase = runner.Definition.Phases.FirstOrDefault(p => p.Id == cue.Phase);
                    if (phase is { SaySpellKit: > 0 }) PresentImpact(phase.SaySpellKit.Value, Eye(), Vector3.Up);
                    break;
                case EncounterEvent.Cast:
                    if (runner.Definition.Pattern(cue.Pattern ?? "") is { } pattern)
                    {
                        if (_brain.BeginAttack(pattern.Attack)) { _fanCount = Math.Max(1, pattern.FanCount); _fanDegrees = pattern.FanDegrees; }
                        else if (!_queuedCasts.Any(q => q.Id == pattern.Id)) _queuedCasts.Enqueue(pattern); // a long cast never banks two of the same.
                    }
                    break;
                case EncounterEvent.ClosetReleased: if (cue.Closet is not null) BossCloset?.Invoke(this, cue.Closet); break;
                case EncounterEvent.InvulnerabilityStarted:
                    _shieldFx = Instantiate(12040, "aura") ?? Instantiate(12040, "cast");
                    if (_shieldFx is not null) { AddChild(_shieldFx); _shieldFx.Position = Vector3.Up * 0.9f; }
                    break;
                case EncounterEvent.InvulnerabilityEnded:
                    if (_shieldFx is not null && GodotObject.IsInstanceValid(_shieldFx)) _shieldFx.QueueFree();
                    _shieldFx = null;
                    break;
                case EncounterEvent.Died: Die(); break;
            }
        }
    }

    /// <summary>Navmesh steering (ENEMY-06, DEC-005): the agent's next path point when a navigation map exists, else straight at the target.</summary>
    private Vector3 PathDirection(Vector3 target, Vector3 direct)
    {long start=ProfileStart();try{return PathDirectionTimed(target,direct);}finally{ProfileEnd("navigation",start);}}
    private Vector3 PathDirectionTimed(Vector3 target, Vector3 direct)
    {
        if (!NavmeshReady()) return direct;
        // Cache the route, but advance corners by ground-plane distance. Recast's
        // raised detail surface differs from the colliding feet by up to ~1 yd;
        // the NavigationAgent's 3D arrival test otherwise orbits a reached corner.
        if(!_hasPathTarget || _pathRefresh<=0 && (_pathGoal.DistanceSquaredTo(target)>1 || _routePoints.Length==0))
        {
            var map=GetWorld3D().NavigationMap;
            _routePoints=NavQuery.Path(map,NavQuery.Floor(map,GlobalPosition),NavQuery.Floor(map,target));
            _routePoint=0;_pathGoal=target;_hasPathTarget=true;_pathRefresh=.25f;
        }
        while(_routePoint<_routePoints.Length && new Vector2(_routePoints[_routePoint].X-GlobalPosition.X,_routePoints[_routePoint].Z-GlobalPosition.Z).Length()<.7f && Math.Abs(_routePoints[_routePoint].Y-GlobalPosition.Y)<2.5f)_routePoint++;
        // The way is walked and the goal is still elsewhere: somebody in the water, or up on something. Wait at the edge (DEC-107).
        if(_routePoint>=_routePoints.Length)return NavQuery.Graph is not null && _routePoints.Length>0 && _routePoints[^1].DistanceTo(target)>3 ? Vector3.Zero : direct;
        Vector3 next=_routePoints[_routePoint];
        Vector3 step=new(next.X-GlobalPosition.X,0,next.Z-GlobalPosition.Z);
        return step.LengthSquared()>.01f?step.Normalized():direct;
    }

    private static bool _navmeshReady;
    /// <summary>A new world has a new map; what was known of the last one is forgotten.</summary>
    public static void ForgetNavigation() { Water = null; _navmeshReady = false; _navmeshCheckedAt = 0; }
    private static double _navmeshCheckedAt;

    /// <summary>The navigation map is queryable once a closest-point query lands near an enemy (a large region uploads
    /// asynchronously and answers with the origin before that). Checked at most twice a second, shared by all enemies.</summary>
    private bool NavmeshReady()
    {
        if (_navmeshReady) return true;
        double now = Time.GetTicksMsec() / 1000.0;
        if (now - _navmeshCheckedAt < 0.5) return false;
        _navmeshCheckedAt = now;
        Rid map = GetWorld3D().NavigationMap;
        if (!NavQuery.Ready(map)) return false;
        _navmeshReady = NavQuery.Floor(map, GlobalPosition).DistanceTo(GlobalPosition) < 3f;
        return _navmeshReady;
    }

    /// <summary>The surface of the water over a pair of feet (a campaign chapter sets it).</summary>
    public static Func<Vector3, float?>? Water { get; set; }
    private float _wet, _wetLook;

    /// <summary>DEC-107. Out of doors nobody is chased, pushed or charges off a quay, a deck or a cliff: no floor within two and a half
    /// yards under the next step means no step. Their ways never need one.</summary>
    private bool OverTheEdge(Vector3 way)
    {
        Vector3 at = GlobalPosition + way * (_row.CapsuleRadius + .5f) + Vector3.Up * .8f;
        return GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 3.3f, Arpg.Client.World.RegionScene.WorldLayer | Arpg.Client.World.RegionScene.TerrainLayer)).Count == 0;
    }

    /// <summary>Knocked into water that leads nowhere: it cannot fight from there and nobody could reach it, so it is back at its post
    /// as soon as the player does not see it go.</summary>
    private bool Stranded(float dt)
    {
        if (Water is null || NavQuery.Graph is null || (_wetLook -= dt) > 0) return false;
        _wetLook = .5f;
        bool wet = Water(GlobalPosition) is { } surface && surface - GlobalPosition.Y > 1.8f && !NavQuery.Joined(GlobalPosition, SpawnPoint);
        _wet = wet ? _wet + .5f : 0;
        if (_wet < 3 || GlobalPosition.DistanceTo(_player.GlobalPosition) < 25 && CanSee(_player)) return false;
        GlobalPosition = SpawnPoint; Velocity = Vector3.Zero; _wet = 0; _hasPathTarget = false; ResetPhysicsInterpolation();
        return true;
    }

    private void Play(string clip, bool loop, bool restart = false)
    {
        if(clip=="Stand"&&EquipmentCount>0&&_visuals.Animations(DisplayId).Contains(_armedReady))clip=_armedReady;
        if (!restart && clip == _clip) return;
        _clip = clip;
        CreatureVisual.Play(_model, clip, loop, restart: restart);
    }

    // ── perception ───────────────────────────────────────────────────────────

    // Same 0.5-yard colliding stair step as PlayerBody; only tried after a blocked
    // moving tick, rather than adding three extra sweeps to every NPC every tick.
    private void TrySourceStep(Vector3 motion)
    {long start=ProfileStart();try{TrySourceStepTimed(motion);}finally{ProfileEnd("step-up",start);}}
    private void TrySourceStepTimed(Vector3 motion)
    {
        if(TestMove(GlobalTransform,Vector3.Up*.5f))return;
        var raised=GlobalTransform.Translated(Vector3.Up*.5f);
        if(TestMove(raised,motion))return;
        var result=new PhysicsTestMotionResult3D();
        if(!PhysicsServer3D.BodyTestMotion(GetRid(),new PhysicsTestMotionParameters3D{From=raised.Translated(motion),Motion=Vector3.Down*.55f},result))return;
        if(result.GetCollisionNormal().AngleTo(Vector3.Up)>FloorMaxAngle)return;
        float rise=.55f-result.GetTravel().Length();
        if(rise>.03f){GlobalPosition+=Vector3.Up*(rise+.01f);StepUps++;}
    }

    private Vector3 Eye() => GlobalPosition + Vector3.Up * _row.EyeHeight;
    private static Vector3 Chest(Node3D target) => target.GlobalPosition + Vector3.Up * (target is PlayerBody ? 1.0f : 0.8f);

    internal bool Awake => !Dead && _brain.State != BrainState.Idle;
    internal bool CanSee(Node3D target)
    {long start=ProfileStart();try{return CanSeeTimed(target);}finally{ProfileEnd("sight",start);}}
    private bool CanSeeTimed(Node3D target)
    {
        var space = GetWorld3D().DirectSpaceState;
        _sightQuery.From=Eye();_sightQuery.To=Chest(target);
        using var hit=space.IntersectRay(_sightQuery);
        return hit.Count == 0;
    }

    public override void _ExitTree()=>_sightQuery.Dispose();

    private Enemy? NearestHurtAlly()
    {
        Enemy? best = null;
        float bestDistance = float.MaxValue;
        foreach (Enemy e in _enemies())
        {
            if (ReferenceEquals(e, this) || !GodotObject.IsInstanceValid(e) || e.Dead || e.Health >= e.Row.Health) continue;
            float d = e.GlobalPosition.DistanceTo(GlobalPosition);
            if (d < bestDistance) { bestDistance = d; best = e; }
        }
        return best;
    }

    private void Face(Vector3 direction)
    {
        _facing = direction;
        if (_headArea is not null && _headSocket is null) _headArea.Position=Vector3.Up*_row.EyeHeight+_facing*.35f;
        // Point the model's own forward axis (+Z creatures, −X characters; CreatureVisual.Forward) at the target.
        Basis look = Basis.LookingAt(direction, Vector3.Up) * _modelTurn;
        _model.Transform = new Transform3D(look.Scaled(Vector3.One * _modelScale), _model.Position);
    }

    // ── room for wide bodies (ENEMY-06, DEC-104) ─────────────────────────────

    /// <summary>The visible half width of an elemental, golem or giant; zero for a creature that fits its capsule.</summary>
    public float Girth { get; private set; }
    /// <summary>Off only for a comparison: the control half of --crowd-qa, or --no-room in a bot run.</summary>
    public static bool GiveRoom { get; set; } = true;
    private float Room => Girth > 0 ? Girth : _row.CapsuleRadius;
    public float ClearanceTo(Enemy other) => Girth > 0 || other.Girth > 0 ? Room + other.Room : 0;
    private bool Walks(Enemy other) => other.FormationLeader?.Invoke() is { } l && (ReferenceEquals(l, this) || ReferenceEquals(l, FormationLeader?.Invoke()))
        || ReferenceEquals(FormationLeader?.Invoke(), other);

    private Vector3 KeepOutOfBodies(Vector3 planar, float speed)
    {
        if (!GiveRoom || planar.LengthSquared() < .0001f) return planar;
        Span<Neighbour> near = stackalloc Neighbour[8]; int n = 0;
        foreach (Enemy other in _enemies())
        {
            if (n == near.Length) break;
            if (ReferenceEquals(this, other) || !GodotObject.IsInstanceValid(other) || other.Dead || (Girth <= 0 && other.Girth <= 0)) continue;
            Vector3 gap = other.GlobalPosition - GlobalPosition;
            float clearance = ClearanceTo(other);
            if (Math.Abs(gap.Y) > 3 || new Vector2(gap.X, gap.Z).LengthSquared() >= clearance * clearance) continue;
            if (Walks(other)) continue; // a patrol keeps its own shape
            near[n++] = new(new(other.GlobalPosition.X, 0, other.GlobalPosition.Z), clearance);
            // A waypoint or a corner of the path under somebody's feet cannot be reached. Go on to the one after it.
            bool Under(Vector3 at) => new Vector2(at.X - other.GlobalPosition.X, at.Z - other.GlobalPosition.Z).Length() < clearance;
            while (_routePoint < _routePoints.Length - 1 && Under(_routePoints[_routePoint])) _routePoint++;
            if (Patrol is { } patrol && Under(new Vector3(patrol.Target.X, 0, patrol.Target.Z))) patrol.Pass();
        }
        if (n == 0) return planar;
        var v = Crowd.Around(new(GlobalPosition.X, 0, GlobalPosition.Z), new(planar.X, 0, planar.Z), speed, near[..n]);
        return new Vector3(v.X, planar.Y, v.Z);
    }

    private Vector3 SourceIdleMovement(float dt)
    {long start=ProfileStart();try{return SourceIdleMovementTimed(dt);}finally{ProfileEnd("source-idle",start);}}
    private Vector3 SourceIdleMovementTimed(float dt)
    {
        Vector3? destination=null;
        if(FormationLeader?.Invoke() is {} leader && GodotObject.IsInstanceValid(leader) && !leader.Dead && !ReferenceEquals(leader,this))
        {
            destination=leader.GlobalPosition+new Basis(Vector3.Up,FormationAngle)*leader.FacingDirection*FormationDistance;
            if(GlobalPosition.DistanceTo(destination.Value)<.8f)return Vector3.Zero;
        }
        else if(Patrol is {} patrol)
        {
            bool moving=patrol.Step(new System.Numerics.Vector3(GlobalPosition.X,GlobalPosition.Y,GlobalPosition.Z),dt);
            if(!moving){if(patrol.WaitingFacing is {} facing)Face(new Basis(Vector3.Up,facing)*Vector3.Forward);return Vector3.Zero;}
            var p=patrol.Target;destination=new Vector3(p.X,p.Y,p.Z);
        }
        else if(Wander is {} wander)
        {
            var feet=new System.Numerics.Vector3(GlobalPosition.X,GlobalPosition.Y,GlobalPosition.Z);
            if(wander.WantsDestination(feet,dt))
            {
                var home=new System.Numerics.Vector3(SpawnPoint.X,SpawnPoint.Y,SpawnPoint.Z);bool accepted=false;
                Rid map=GetWorld3D().NavigationMap;
                if(NavQuery.Ready(map))
                    for(int i=0;i<8;i++)
                    {
                        var candidate=wander.Candidate(home);var point=new Vector3(candidate.X,candidate.Y,candidate.Z);
                        var nav=NavQuery.Floor(map,point);
                        var path=NavQuery.Path(map,NavQuery.Floor(map,GlobalPosition),nav);
                        if(Math.Abs(nav.Y-SpawnPoint.Y)>2 || new Vector2(nav.X-SpawnPoint.X,nav.Z-SpawnPoint.Z).Length()>wander.Radius+.1f || path.Length==0 || path[^1].DistanceTo(nav)>1)continue;
                        wander.Accept(new System.Numerics.Vector3(nav.X,nav.Y,nav.Z));accepted=true;break;
                    }
                if(!accepted)wander.Reject();
            }
            if(wander.Target is {} p)destination=new Vector3(p.X,p.Y,p.Z);
        }
        if(destination is not {} goal)return Vector3.Zero;
        Vector3 toward=(goal-GlobalPosition) with{Y=0};
        return toward.LengthSquared()>.01f?PathDirection(goal,toward.Normalized())*SourceWalkSpeed*(PlayerGroundSpeed/9f):Vector3.Zero;
    }

    // ── the fire moment ──────────────────────────────────────────────────────

    private void Resolve(Node3D target)
    {
        EnemyAttack a = _brain.CurrentAttack;
        if (_castFx != null)
        {
            Conjuration.Release(_fxRoot,a,GlobalPosition,_lockedAim,CastHeight,Encounter!=null);
            if (a.Signature == SpellForm.Lash && a.SpinSpeedFactor > 0)
                Conjuration.Spin(this, new Color(a.AccentColor), a.Range, a.BurstCount * a.BurstInterval, _row.EyeHeight * .72f);
        }
        CastsBySpell[a.SpellId]=CastsBySpell.GetValueOrDefault(a.SpellId)+1;
        ExpireCast();
        if (a.IsMark) { PlaceMark(a, target); _salvo++; return; }
        if (Encounter != null && (a.WaveSpeed > 0 || a.ArcDegrees >= 360 && a.Shot == ShotArchetype.Burst))
            SpellMotion.Impact(_fxRoot, GlobalPosition + Vector3.Up*.15f, new Color(a.AccentColor), Math.Min(a.Range*.43f, 2.3f));
        if (a.IsHeal) { Heal(); return; }
        switch (a.Shot)
        {
            case ShotArchetype.Burst when a.WaveSpeed>0:
                _salvo++;var wave=new EnemyGroundWave(this,a,_facing,()=>new Node3D[] { _player });_fxRoot.AddChild(wave);wave.GlobalPosition=GlobalPosition;PresentImpact(a.SpellId,GlobalPosition,Vector3.Up,true);break;
            case ShotArchetype.Burst when a.ArcDegrees >= 360f: Nova(a); break;
            case ShotArchetype.Burst: Swing(a, target); break;
            case ShotArchetype.Hitscan: Hitscan(a); break;
            case ShotArchetype.Bolt:
            case ShotArchetype.Rocket:
            case ShotArchetype.Lob: Launch(a, target); break;
            default: Swing(a, target); break;
        }
    }

    private void Heal()
    {
        Enemy? ally = NearestHurtAlly();
        if (ally is null || ally.GlobalPosition.DistanceTo(GlobalPosition) > _row.Attack.Range) return;
        ally.HealBy(_row.Attack.HealAmount);
        HealsCast++;
        PresentImpact(_row.Attack.SpellId, ally.GlobalPosition + Vector3.Up * 0.5f, Vector3.Up);
    }

    public void HealBy(float amount) => _brain.HealBy(amount);

    private void Swing(EnemyAttack a, Node3D target)
    {
        Vector3 to = target.GlobalPosition - GlobalPosition;
        Vector3 flat = new(to.X, 0f, to.Z);
        float distance = flat.Length();
        // DEC-112. Show committed swings even when the player sidesteps them.
        if (a.IsMelee && GlobalPosition.DistanceSquaredTo(_player.GlobalPosition) < 32 * 32)
        {
            bool claws = a.Clip == "AttackUnarmed";
            Color tint = a.SpellId == 16400 ? new Color("#9ad860")
                : a.SpellId > 0 && a.AccentColor != "#b757ed" ? new Color(a.AccentColor)
                : new Color(claws ? "#ffa265" : "#b6ddff");
            var swipe = new FpsSpellAccent { Energy = 1.45f };
            _fxRoot.AddChild(swipe);
            swipe.GlobalPosition = GlobalPosition + Vector3.Up * (_row.EyeHeight * .69f);
            swipe.GlobalBasis = Basis.LookingAt(_facing, Vector3.Up);
            swipe.Swipe(a.Range, a.ArcDegrees, claws, tint);
        }
        float reach = a.Range + (target is PlayerBody ? 0.45f : 0.5f);
        if (distance > reach || Math.Abs(to.Y) > OtherFloor || !CanSee(target)) return;
        float angle = distance > 1e-3f ? Mathf.RadToDeg(_facing.AngleTo(flat / distance)) : 0f;
        if (angle > a.ArcDegrees * 0.5f) return;
        Vector3 dir = distance > 1e-3f ? flat / distance : _facing;
        Deliver(a, target, dir, target.GlobalPosition + Vector3.Up * 0.9f);
        PresentImpact(a.SpellId, target.GlobalPosition + Vector3.Up * 0.9f, -dir);
    }

    private void Nova(EnemyAttack a)
    {
        if(a.Signature!=SpellForm.Lash && (a.Accent=="whirlwind" || a.SpinSpeedFactor>0))
        {
            var slash=new FpsSpellAccent{Energy=2};AddChild(slash);slash.Whirlwind(a.Range,new Color(a.AccentColor),a.BurstInterval);
            var source=Instantiate(a.SpellId,"impact",sound:false);if(source is not null){AddChild(source);source.Scale=Vector3.One*.7f;Expire(source,a.BurstInterval);}
        }
        if(a.Accent=="detonation")
        {var composition=new FpsBossComposition();_fxRoot.AddChild(composition);composition.GlobalPosition=GlobalPosition;composition.Build(a,"impact");}
        var space = GetWorld3D().DirectSpaceState;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = a.Range }, Transform = new Transform3D(Basis.Identity, GlobalPosition + Vector3.Up * 0.5f),
            CollisionMask = PlayerBody.PlayerLayer, Exclude = new Godot.Collections.Array<Rid> { GetRid() },
        };
        foreach (var result in space.IntersectShape(query, 32))
        {
            if (result["collider"].As<GodotObject>() is not Node3D node) continue;
            if (!a.AffectsGroundState(node is CharacterBody3D body && body.IsOnFloor())) { if (node is PlayerBody) GroundBurstJumps++; continue; }
            Vector3 to = node.GlobalPosition - GlobalPosition;
            var los = PhysicsRayQueryParameters3D.Create(Eye(), node.GlobalPosition + Vector3.Up * 0.5f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
            if (space.IntersectRay(los).Count > 0) continue;
            if (a.GroundOnly && node is PlayerBody) GroundBurstHits++;
            Deliver(a, node, to.Normalized(), node.GlobalPosition + Vector3.Up * 0.5f);
        }
        PresentImpact(a.SpellId, GlobalPosition, Vector3.Up, preferArea: true);
    }

    /// <summary>Locked-aim hitscan (ENEMY-03): the ray goes where the target stood when the aim pose began, so a
    /// player who moved during the tell is missed; a small spread keeps it from being a laser.</summary>
    private void Hitscan(EnemyAttack a)
    {
        Vector3 eye = Eye();
        Vector3 dir = _lockedAim.LengthSquared() > 1e-4f ? _lockedAim.Normalized() : _facing;
        if (a.SpreadDegrees > 0f) dir = Cone(dir, a.SpreadDegrees);
        var space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(eye, eye + dir * a.Range, RegionScene.WorldLayer | RegionScene.TerrainLayer | PlayerBody.PlayerLayer);
        query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = space.IntersectRay(query);
        Vector3 end = hit.Count > 0 ? (Vector3)hit["position"] : eye + dir * a.Range;
        Vector3 normal = hit.Count > 0 ? (Vector3)hit["normal"] : -dir;
        if (hit.Count > 0 && hit["collider"].As<GodotObject>() is Node3D node) Deliver(a, node, dir, end);
        PresentTravel(a.SpellId, eye + _facing * 0.4f + Vector3.Up * (_row.EyeHeight - 0.3f), end, () => PresentImpact(a.SpellId, end, normal));
    }

    private void Launch(EnemyAttack a, Node3D target)
    {
        Vector3 start = Eye() + _facing * 0.5f - Vector3.Up * 0.2f;
        Vector3 aim = a.SweepDegrees == 0 ? Chest(target) : Eye() + _lockedAim;
        if (a.LeadFactor > 0f && target is PlayerBody runner)
        {
            // DEC-094. A shot that leaves fire behind goes for the feet, so the miss burns the ground it denied.
            Vector3 at = a.FieldSeconds > 0f ? target.GlobalPosition + Vector3.Up * .15f : Chest(target);
            aim = ToGodot(Aim.Lead(ToCore(start), ToCore(at), runner.State.Velocity, a.ProjectileSpeed, a.LeadFactor));
        }
        int salvo = _salvo;
        float sweep = ProjectileFan.SweepRadians(_salvo++, a.BurstCount, a.SweepDegrees);
        int count = Math.Max(_fanCount,a.FanCount);
        float fan = _fanCount>1?_fanDegrees:a.FanDegrees;
        if (_salvo >= Math.Max(1, a.BurstCount)) { _fanCount = 1; _fanDegrees = 0f; } // every salvo of a burst keeps the pattern's fan.
        if (a.LaneSpacing > 0f) { LoosePack(a, count, salvo); return; }
        for (int i = 0; i < count; i++)
        {
            float yaw = ProjectileFan.YawRadians(i,count,fan) + sweep;
            Vector3 velocity;
            if (a.Shot == ShotArchetype.Lob) velocity = LobVelocity(start, target.GlobalPosition + Vector3.Up * 0.3f, a.ProjectileSpeed);
            else velocity = (aim - start).Normalized() * a.ProjectileSpeed;
            if(fan>=360) velocity=(a.SweepDegrees==0 ? _facing : (_lockedAim with {Y=0}).Normalized())*a.ProjectileSpeed; // a planar full circle, independent of player elevation
            if (yaw != 0f) velocity = velocity.Rotated(Vector3.Up, yaw);
            var projectile = new EnemyProjectile(this, a, start, velocity) { Name = $"{_row.Id}_projectile" };
            _fxRoot.AddChild(projectile);
            if (a.SpellId > 0 && a.Accent != "boulder")
                SpellMotion.Wake(projectile, new Color(a.AccentColor), a.Shot == ShotArchetype.Rocket ? 1.3f : .64f);
            Node3D? travel = Instantiate(a.TravelSpellId>0?a.TravelSpellId:a.SpellId, "travel", sound: false);
            if (travel is not null) { WeaponRig.OrientMissile(travel); travel.Scale*=a.TravelScale*(a.Signature!=SpellForm.None && count>3?.63f:1f); projectile.AddChild(travel); }
            bool needle=a.Shot==ShotArchetype.Bolt;
            if(a.Accent!="boulder")
                Conjuration.Fly(projectile,a.Signature,new Color(a.AccentColor),needle?.55f:.38f+a.AccentRank*.19f,needle);
            if(a.Accent=="orb" && a.Signature!=SpellForm.Eclipse) {var accent=new FpsSpellAccent{Energy=1.55f};projectile.AddChild(accent);accent.Orb(Vector3.Zero,Vector3.Zero,new Color(a.AccentColor),a.AccentRank);}
            if(a.Accent=="bolt" && a.Signature==SpellForm.None) {var accent=new FpsSpellAccent{Energy=1.55f};projectile.AddChild(accent);accent.Bolt(new Color(a.AccentColor));}
            ProjectilesLaunched++;
        }
    }

    private static System.Numerics.Vector3 ToCore(Vector3 v) => new(v.X, v.Y, v.Z);
    private static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>The floor under a point, or null over a drop or behind a wall from here.</summary>
    private Vector3? Footing(Vector3 from, Vector3 at)
    {
        var space = GetWorld3D().DirectSpaceState;
        using var across = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * .8f, at + Vector3.Up * .8f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
        if (space.IntersectRay(across).Count > 0) return null;
        using var down = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * .8f, at + Vector3.Down * 3f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
        var floor = space.IntersectRay(down);
        return floor.Count > 0 ? (Vector3)floor["position"] : null;
    }

    private void PlaceMark(EnemyAttack a, Node3D target)
    {
        Vector3 feet = target.GlobalPosition;
        Vector3 at = target is PlayerBody runner ? ToGodot(Aim.Mark(ToCore(feet), runner.State.Velocity, a.MarkSeconds, a.LeadFactor)) : feet;
        // A lead that would leave the room falls back to the feet, and an airborne player is marked on the floor below.
        Vector3 floor = Footing(feet, at) ?? Footing(feet, feet) ?? feet;
        var mark = new EnemyMark(this, a, _player);
        _fxRoot.AddChild(mark);
        mark.GlobalPosition = floor;
        mark.ResetPhysicsInterpolation();
        MarksPlaced++;
    }

    // DEC-095. The rank is anchored on the line locked at the tell. Hounds never start inside a wall.
    private Vector3 PackHeading => _lockedAim with { Y = 0 } is var flat && flat.LengthSquared() > .01f ? flat.Normalized() : _facing;
    private IEnumerable<Vector3> Lanes(EnemyAttack a, int count, int rank)
    {
        Vector3 ahead = PackHeading, side = ahead.Cross(Vector3.Up);
        for (int i = 0; i < count; i++)
            if (Footing(GlobalPosition, GlobalPosition + ahead * 1.3f + side * ProjectileFan.LaneOffset(i, count, a.LaneSpacing, rank)) is { } start)
                yield return start;
    }

    private void LoosePack(EnemyAttack a, int count, int rank)
    {
        var tint = new Color(a.AccentColor);
        foreach (Vector3 start in Lanes(a, count, rank))
        {
            var runner = new EnemyProjectile(this, a, start, PackHeading * a.ProjectileSpeed) { Name = $"{_row.Id}_hound" };
            _fxRoot.AddChild(runner);
            // The first rank has already risen during the tell. The second forms on the run.
            if (SpectralHound.Raise(_visuals, tint, 1.2f, rank == 0 ? .02f : .22f, "Run", 1.35f, stream: .36f) is { } hound) runner.Carry(hound);
            var wake = new Node3D { Position = Vector3.Up * .55f };
            runner.AddChild(wake);
            SpellMotion.Wake(wake, tint, 1.05f);
            ProjectilesLaunched++;
        }
    }

    /// <summary>The low arc that lands a projectile of the given speed on the target under the player's gravity; a
    /// 45° throw if the target is out of reach.</summary>
    private static Vector3 LobVelocity(Vector3 from, Vector3 to, float speed)
    {
        Vector3 d = to - from;
        Vector3 flat = new(d.X, 0f, d.Z);
        float x = flat.Length();
        float y = d.Y;
        float g = EnemyProjectile.LobGravity;
        float s2 = speed * speed;
        float disc = s2 * s2 - g * (g * x * x + 2f * y * s2);
        float angle = disc < 0f || x < 1e-3f ? Mathf.DegToRad(45f) : MathF.Atan((s2 - MathF.Sqrt(disc)) / (g * x));
        Vector3 dir = x > 1e-3f ? flat / x : Vector3.Forward;
        return dir * (speed * MathF.Cos(angle)) + Vector3.Up * (speed * MathF.Sin(angle));
    }

    /// <summary>DEC-074: only the player receives enemy attack damage/push. Called by projectiles and fields too.</summary>
    public void Deliver(EnemyAttack a, Node3D node, Vector3 direction, Vector3 point, float damage = -1f)
    {
        float amount = damage < 0f ? a.Damage : damage;
        if (node is PlayerBody body)
        {
            _damagePlayer(amount, -direction);
            if (a.PlayerEffect == PlayerEffect.Push && a.PushSpeed > 0f) body.Push(new Vector3(direction.X, 0.25f, direction.Z).Normalized() * a.PushSpeed);
            AttacksLanded++;
            DamageDealtToPlayer += amount;
        }
    }

    // ── the damage funnel ────────────────────────────────────────────────────

    /// <summary>The one damage funnel (WEAP-06). Pain rolls per ENEMY-04; heavy archetypes ignore light hits; frost
    /// statuses apply (DEC-007); enemy attackers are rejected before any side effects (DEC-074).</summary>
    public void Hit(in HitInfo hit)
    {
        if (Dead || hit.AttackerId != 0) return; // DEC-074: includes bosses; no damage/pain/retarget from allies.
        if (ActivationHeld) { BlockedHit?.Invoke(); return; }
        if(Encounter?.Invulnerable!=true && hit.Damage>0){HitPresented?.Invoke(this,hit);Vocal?.Invoke(this,"pain");}
        if (Encounter is { } runner)
        {
            // Bosses: health lives in the runner, no flinch, no status, no infighting (ENEMY-04/07).
            if (_brain.State == BrainState.Idle) _brain.Alert();
            if(!runner.Invulnerable&&hit.Damage>0)LandedDamageHits++;
            if (runner.Hit(hit.Damage)) Die();
            return;
        }
        bool wasIdle = _brain.State == BrainState.Idle;
        static System.Numerics.Vector3 V(Vector3 v)=>new(v.X,v.Y,v.Z);
        bool physical=hit.Mode?.Physical==true && !hit.Splash && hit.Archetype is ShotArchetype.Hitscan or ShotArchetype.Bolt or ShotArchetype.Pierce or ShotArchetype.Rocket;
        float damage=Headshot.Damage(hit.Damage,V(hit.Point),V(hit.Direction),V(HeadCenter),_row.HeadRadius,physical,hit.HeadContact);
        if(damage>hit.Damage && hit.Damage>0){HeadshotHits++;HeadshotLanded?.Invoke(this);}
        bool died = _brain.Hit(damage, hit.Archetype, hit.AttackerId);
        if(wasIdle)Woke?.Invoke(this);
        if (hit.Mode?.EnemyStatus is { } status && !died) _brain.ApplyStatus(status);
        if (died) { Die(); return; }
        if (_brain.State == BrainState.Flinch) { Play("CombatWound", loop: false, restart: true); ExpireCast(); }
        else if (wasIdle) Play("Run", loop: true);
    }

    /// <summary>Wake by sound (ENEMY-08): a shot within 13 yd wakes the room. A boss waits behind its gate for the
    /// player to come in (ENC-03: the arena locks behind the player, never in front), so it wakes by sight only.</summary>
    public void Alert() { if (Encounter is null) AlertFromGroup(); }
    public void AlertFromGroup()
    {
        if(Dead || ActivationHeld || _brain.State!=BrainState.Idle)return;
        _brain.Alert();Vocal?.Invoke(this,"aggro");Woke?.Invoke(this);
    }

    /// <summary>DEC-032: on the player's death, a living enemy returns to its spawn point, healed and idle.</summary>
    // ENC-08. Copy the simulation at both boundaries so retries never mutate the checkpoint.
    internal sealed record Memory(EnemyBrain Brain, Fps.Core.CheckpointRandom Spread,
        Fps.Core.Movement.Patrol? Patrol, Fps.Core.Movement.Wander? Wander,
        Vector3 Facing, Vector3 Velocity, Vector3 Aim, Vector3 Dash, Vector3 End, bool Blocked, int Salvo);

    internal Memory Remember() => new(_brain.Copy(), _spread.Copy(), Patrol?.Copy(), Wander?.Copy(),
        _facing, Velocity, _lockedAim, _dashDirection, _dashEnd, _dashBlocked, _salvo);

    internal void Rewind(Vector3 feet, Memory state)
    {
        ResetToSpawn(state.Brain.Health);
        GlobalPosition = feet;
        _brain = state.Brain.Copy();
        _spread = state.Spread.Copy();
        Patrol = state.Patrol?.Copy();
        Wander = state.Wander?.Copy();
        Face(state.Facing);
        Velocity = state.Velocity;
        _lockedAim = state.Aim;
        _dashDirection = state.Dash;
        _dashEnd = state.End;
        _dashBlocked = state.Blocked;
        _salvo = state.Salvo;
        if (_brain.State is BrainState.Tell or BrainState.DashTell) PresentCast();
        ResetPhysicsInterpolation();
    }

    public void ResetToSpawn(float? health = null)
    {
        if (Dead) return;
        GlobalPosition = SpawnPoint;
        SetSpawnFacing(SpawnYaw);
        Velocity = Vector3.Zero;
        _brain.Reset(health);
        CastsBySpell.Clear();LandedDamageHits=0;
        _hasPathTarget=false;_routePoints=Array.Empty<Vector3>();
        Patrol?.Reset();
        Wander?.Reset();
        if (Encounter is { } runner)
        {
            // DEC-041: a death inside the arena starts the fight over: the runner's phases, timers and shield go with the brain.
            runner.Reset();
            _queuedCasts.Clear();
            _fanCount = 1; _fanDegrees = 0f;
            if (_shieldFx is not null && GodotObject.IsInstanceValid(_shieldFx)) _shieldFx.QueueFree();
            _shieldFx = null;
        }
        ExpireCast();
        Play("Stand", loop: true, restart: true);
        ResetPhysicsInterpolation();
    }

    private bool _deathPlayed;
    private void Die()
    {
        if (_deathPlayed) return;
        _deathPlayed = true;
        CollisionLayer = 0;
        if (_headArea is not null) _headArea.SetDeferred(Area3D.PropertyName.CollisionLayer,0);
        CollisionMask = RegionScene.WorldLayer | RegionScene.TerrainLayer;
        ExpireCast();
        Play("Death", loop: false, restart: true);
        Died?.Invoke(this);
        var timer = GetTree().CreateTimer(CorpseSeconds);
        timer.Timeout += () => { if (GodotObject.IsInstanceValid(this)) QueueFree(); };
    }

    // ── presentation through the kit (WEAP-05 for enemies, PRES-05) ──────────

    private SpellPresentationVariant Variant(int kit)
    {
        if (!_variants.TryGetValue(kit, out var v)) _variants[kit] = v = new SpellPresentationVariant { SourceSpellId = kit };
        return v;
    }

    private Node3D? Instantiate(int kit, string phase, bool sound = true)
    {
        if (_spells is null || kit <= 0) return null;
        var variant = Variant(kit);
        // Sound-only source cast kits (Pummel, Ground Tremor) must still play.
        if (!_spells.HasVisual(variant, phase) && phase is not ("impact" or "cast")) return null;
        return _spells.Instantiate(variant, phase, playSound: sound);
    }

    private void PresentCast()
    {
        ExpireCast();
        var attack=_brain.CurrentAttack;
        if(attack.Accent=="detonation")
        {
            var composition=new FpsBossComposition();_fxRoot.AddChild(composition);
            composition.GlobalPosition=GlobalPosition;composition.Build(attack,"cast");_compositionFx=composition;
        }
        Node3D? cast = Instantiate(attack.SpellId, "cast");
        if (cast is null && attack.Signature==SpellForm.None && attack.Accent is null && attack.WaveSpeed<=0 && Encounter == null) return;
        cast??=new Node3D();
        cast.Scale = Vector3.One * 0.6f;
        if (attack.CueSoundKitId > 0) Cue?.Invoke(this, attack.CueSoundKitId);
        if (attack.Signature is SpellForm.Pack or SpellForm.Howl) RaiseKennel(attack);
        AddChild(cast);
        cast.Position = Vector3.Up * (_row.EyeHeight - 0.3f) + _facing * 0.3f;
        _castFx = cast;
        Conjuration.Cast(cast,attack,GlobalPosition,_lockedAim,CastHeight,Encounter != null);
        if (attack.Signature==SpellForm.None && (Encounter != null || attack.IsProjectile))
            SpellMotion.Gather(cast, Vector3.Zero, new Color(attack.AccentColor), attack.TellSeconds, Encounter == null ? .72f : 1.6f);
        if (Encounter != null && attack.ArcDegrees >= 360 && attack.WaveSpeed <= 0 && !attack.IsMark &&
            attack.Shot == ShotArchetype.Burst && attack.Range > 2)
        {
            var footprint=SpellMotion.Ground(cast,new Color(attack.AccentColor),attack.Range/.6f,attack.TellSeconds,true);
            footprint.Position=(Vector3.Up*.09f-cast.Position)/.6f;
        }
        if(attack.Accent=="orb" && attack.Signature!=SpellForm.Eclipse) {var accent=new FpsSpellAccent{Energy=4};cast.AddChild(accent);accent.Orb(Vector3.Zero,Vector3.Zero,new Color(attack.AccentColor),attack.AccentRank);}
        if(attack.WaveSpeed>0) {var front=new FpsSpellAccent{Energy=3};cast.AddChild(front);front.GroundFront(attack.ArcDegrees,new Color(attack.AccentColor),attack.ParticleRing);front.Position=Vector3.Down*(_row.EyeHeight-.3f)/.6f;front.Rotation=new Vector3(0,MathF.Atan2(-_facing.X,-_facing.Z),0);front.Scale=Vector3.One*3;}
    }

    /// <summary>The master of the pack rears behind him, and the first rank rises in the very lanes it will run.</summary>
    private void RaiseKennel(EnemyAttack a)
    {
        var tint = new Color(a.AccentColor);
        var kennel = new Node3D { Name = "Kennel" };
        _fxRoot.AddChild(kennel);
        _compositionFx = kennel;
        Basis heading = Basis.LookingAt(PackHeading, Vector3.Up);
        if (SpectralHound.Raise(_visuals, tint, 3.1f, a.TellSeconds * .6f, "Stand") is { } alpha)
        {
            kennel.AddChild(alpha);
            alpha.GlobalTransform = new Transform3D(heading, GlobalPosition - PackHeading * 1.7f + Vector3.Up * .25f);
            var strike = GetTree().CreateTimer(Math.Max(.05f, a.TellSeconds - .42f));
            strike.Timeout += () => { if (GodotObject.IsInstanceValid(alpha)) alpha.Act("AttackUnarmed"); };
        }
        if (a.LaneSpacing <= 0f) return;
        foreach (Vector3 start in Lanes(a, Math.Max(_fanCount, a.FanCount), 0))
            if (SpectralHound.Raise(_visuals, tint, 1.2f, a.TellSeconds * .7f, "Stand") is { } hound)
            { kennel.AddChild(hound); hound.GlobalTransform = new Transform3D(heading, start); }
    }

    private void ExpireCast()
    {
        if (_compositionFx is not null && GodotObject.IsInstanceValid(_compositionFx) && _compositionFx.IsInsideTree() && !_compositionFx.IsQueuedForDeletion())
            foreach (SpectralHound alpha in _compositionFx.GetChildren().OfType<SpectralHound>().Take(1)) alpha.Dissolve(_fxRoot, .45f);
        if(_compositionFx is not null && GodotObject.IsInstanceValid(_compositionFx))_compositionFx.QueueFree();
        _compositionFx=null;
        if (_castFx is not null && GodotObject.IsInstanceValid(_castFx)) _castFx.QueueFree();
        _castFx = null;
    }

    public void PresentImpact(int kit, Vector3 point, Vector3 normal, bool preferArea = false, bool directPlayer = false)
    {
        Node3D? fx = preferArea ? Instantiate(kit, "area") ?? Instantiate(kit, "impact") : Instantiate(kit, "impact");
        if (fx is null) return;
        _fxRoot.AddChild(fx);
        fx.GlobalPosition = point + normal * 0.05f;
        if (directPlayer)
        {
            // PRES-05. Preserve the source impact and sound but keep its
            // authored billboard sizes from filling the near plane.
            fx.Scale *= .28f;
            foreach (var emitter in PackGltf.FindNodes<CpuParticles3D>(fx))
            {
                emitter.ScaleAmountMin *= .32f;
                emitter.ScaleAmountMax *= .32f;
            }
        }
        Expire(fx, 1.2);
    }

    private void PresentTravel(int kit, Vector3 from, Vector3 to, Action onArrive)
    {
        Node3D? fx = Instantiate(kit, "travel", sound: false);
        var mover = new TravelMover(from, to, WeaponRig.TravelVisualSpeed, onArrive);
        _fxRoot.AddChild(mover);
        if (fx is not null) { WeaponRig.OrientMissile(fx); mover.AddChild(fx); }
    }

    public Node3D? InstantiateArea(int kit) => Instantiate(kit, "area", sound: false);
    public void RecordGroundWave(bool grounded){if(grounded)GroundBurstHits++;else GroundBurstJumps++;}

    private void Expire(Node node, double seconds)
    {
        var timer = GetTree().CreateTimer(seconds);
        timer.Timeout += () => { if (GodotObject.IsInstanceValid(node)) node.QueueFree(); };
    }

    private Vector3 Cone(Vector3 dir, float degrees)
    {
        float half = Mathf.DegToRad(degrees) * 0.5f;
        var basis = Basis.LookingAt(dir, Mathf.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up);
        float a = (float)(_spread.NextDouble() * Math.PI * 2);
        float r = (float)Math.Sqrt(_spread.NextDouble()) * half;
        Vector3 local = new(Mathf.Sin(r) * Mathf.Cos(a), Mathf.Sin(r) * Mathf.Sin(a), -Mathf.Cos(r));
        return (basis * local).Normalized();
    }
}
