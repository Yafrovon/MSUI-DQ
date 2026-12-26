namespace Fps.Core.Enemies;

/// <summary>DEC-058: a moving attack front, rather than an instantaneous radius hit.</summary>
public sealed class RadialWave(float speed,float range)
{
    public float PreviousRadius {get;private set;}
    public float Radius {get;private set;}
    public bool Finished=>Radius>=range;
    public void Step(float dt){PreviousRadius=Radius;Radius=Math.Min(range,Radius+speed*dt);}
    public bool Crossed(float previousDistance,float distance)
        =>previousDistance-PreviousRadius>=-.35f && distance-Radius<=.35f;
}
