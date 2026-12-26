using System.Numerics;
namespace Fps.Core.Weapons;

/// <summary>DEC-077/WEAP-06: classify the short continuation through the struck capsule, never an infinite ray.</summary>
public static class Headshot
{
    public static float Damage(float damage, Vector3 point, Vector3 direction, Vector3 head, float radius, bool physicalDirect, bool headContact=false)
    {
        if (!physicalDirect || radius <= 0 || direction.LengthSquared() < .0001f) return damage;
        if (headContact) return damage*2; // Physics already identified the animated head shape.
        direction=Vector3.Normalize(direction);
        float along=Vector3.Dot(head-point,direction);
        if (along < -.1f || along > .8f) return damage;
        return Vector3.DistanceSquared(point+direction*Math.Clamp(along,0,.8f),head)<=(radius+.001f)*(radius+.001f) ? damage*2 : damage;
    }
}
