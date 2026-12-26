using System.Numerics;
namespace Fps.Core.Movement;

/// <summary>Source random motion cadence/radius, seeded for replay. Godot accepts only
/// reachable destinations on the same floor; combat interrupts without advancing it.</summary>
public sealed class Wander
{
    private readonly int _seed;
    private CheckpointRandom _random;
    private float _wait;
    private int _steps;
    public float Radius {get;}
    public Vector3? Target {get;private set;}
    public int Destinations {get;private set;}
    public Wander(float radius,int seed){Radius=radius;_seed=seed;_random=new CheckpointRandom(seed);}
    public bool WantsDestination(Vector3 feet,float dt)
    {
        if(Target is {} target && Vector3.Distance(feet,target)<=.7f)
        {
            Target=null;
            if(_steps>0){_steps--;_wait=.05f;}
            else{_wait=_random.Next(4,11);_steps=_random.Next(0,Radius<=1?3:9);}
        }
        if(Target is not null)return false;
        _wait=Math.Max(0,_wait-dt);return _wait<=0;
    }
    public Vector3 Candidate(Vector3 home)
    {
        float angle=(float)_random.NextDouble()*MathF.Tau;
        float radius=MathF.Sqrt((float)_random.NextDouble())*Radius;
        return home+new Vector3(MathF.Cos(angle)*radius,0,MathF.Sin(angle)*radius);
    }
    public void Accept(Vector3 target){Target=target;Destinations++;}
    public void Reject(){_wait=1;}
    public Wander Copy()
    {
        var copy = (Wander)MemberwiseClone();
        copy._random = _random.Copy();
        return copy;
    }
    public void Reset(){_random=new CheckpointRandom(_seed);Target=null;_wait=0;_steps=0;Destinations=0;}
}
