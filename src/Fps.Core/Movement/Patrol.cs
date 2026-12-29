using System.Numerics;
namespace Fps.Core.Movement;

public readonly record struct PatrolPoint(Vector3 Position, float WaitSeconds, float? Facing = null);
/// <summary>Deterministic source waypoint progress. Godot supplies the colliding body's position.</summary>
public sealed class Patrol
{
    private readonly PatrolPoint[] _points;
    private float _wait;
    public int Index { get; private set; }
    public int Visited {get;private set;}
    public Patrol(PatrolPoint[] points) { if (points.Length==0) throw new ArgumentException("empty patrol"); _points=points; }
    public Vector3 Target => _points[Index].Position;
    public float? WaitingFacing => _wait>0?_points[Index].Facing:null;
    public int Count => _points.Length;
    public bool Step(Vector3 feet,float dt)
    {
        if(_wait>0) { _wait-=dt; if(_wait<=0) Index=(Index+1)%_points.Length; return false; }
        if(Vector3.Distance(feet,Target)>1.5f) return true;
        Visited++;
        _wait=_points[Index].WaitSeconds;
        if(_wait<=0) Index=(Index+1)%_points.Length;
        return _wait<=0;
    }
    /// <summary>DEC-104. Somebody wide stands on this point: walk on to the next.</summary>
    public void Pass() { _wait=0; Index=(Index+1)%_points.Length; Visited++; }
    public Patrol Copy() => (Patrol)MemberwiseClone();
    public void Reset() { Index=0;_wait=0;Visited=0; }
}
