using Arpg.Client.World;
using Fps.Client.Player;
using Fps.Core.Enemies;
using Godot;
namespace Fps.Client.Enemies;

/// <summary>Source-kit/ARPG ground arc. Geometry and contact use the same engine-free front radius.</summary>
public partial class EnemyGroundWave : Node3D
{
    private readonly Enemy _owner;private readonly EnemyAttack _attack;private readonly RadialWave _wave;
    private readonly Func<IEnumerable<Node3D>> _targets;private readonly Vector3 _forward;
    private readonly HashSet<ulong> _touched=new();private readonly Dictionary<ulong,float> _distances=new();
    private FpsSpellAccent _front=null!;
    private Node3D? _crest;
    public EnemyGroundWave(Enemy owner,EnemyAttack attack,Vector3 forward,Func<IEnumerable<Node3D>> targets)
    {_owner=owner;_attack=attack;_forward=forward;_targets=targets;_wave=new RadialWave(attack.WaveSpeed,attack.Range);}
    public override void _Ready()
    {
        _front=new FpsSpellAccent{Energy=3};AddChild(_front);_front.GroundFront(_attack.ArcDegrees,new Color(_attack.AccentColor),_attack.ParticleRing);
        _front.Position=Vector3.Up*.12f;_front.Basis=Basis.LookingAt(_forward,Vector3.Up);
        if(_attack.Signature!=SpellForm.None){_crest=Fps.Client.Weapons.Conjuration.Crest(this,new Color(_attack.AccentColor),_attack.ArcDegrees,_attack.Range/_attack.WaveSpeed);_crest.Basis=_front.Basis;_crest.Scale=new Vector3(.01f,1,.01f);}
    }
    public override void _PhysicsProcess(double delta)
    {
        if(!GodotObject.IsInstanceValid(_owner)||_owner.Dead){QueueFree();return;}
        _wave.Step((float)delta);float r=Math.Max(.01f,_wave.Radius);_front.Scale=new Vector3(r,1,r);
        if(_crest is not null&&GodotObject.IsInstanceValid(_crest))_crest.Scale=new Vector3(r,1,r);
        foreach(var target in _targets())
        {
            if(!GodotObject.IsInstanceValid(target)||target is not PlayerBody)continue;
            ulong id=target.GetInstanceId();if(_touched.Contains(id))continue;
            Vector3 offset=target.GlobalPosition-GlobalPosition;Vector3 flat=offset with{Y=0};float d=flat.Length();
            float prev=_distances.GetValueOrDefault(id,d);_distances[id]=d;
            if(!_wave.Crossed(prev,d)||Math.Abs(offset.Y)>3)continue;
            if(_attack.ArcDegrees<360&&flat.Normalized().Dot(_forward)<Mathf.Cos(Mathf.DegToRad(_attack.ArcDegrees*.5f)))continue;
            var los=PhysicsRayQueryParameters3D.Create(GlobalPosition+Vector3.Up*.5f,target.GlobalPosition+Vector3.Up*.5f,RegionScene.WorldLayer|RegionScene.TerrainLayer);
            if(GetWorld3D().DirectSpaceState.IntersectRay(los).Count>0)continue;
            _touched.Add(id);
            bool grounded=target is CharacterBody3D body&&body.IsOnFloor();
            if(target is PlayerBody)_owner.RecordGroundWave(grounded);
            if(!_attack.AffectsGroundState(grounded))continue;
            _owner.Deliver(_attack,target,flat.Normalized(),target.GlobalPosition);
        }
        if(_wave.Finished)QueueFree();
    }
}
