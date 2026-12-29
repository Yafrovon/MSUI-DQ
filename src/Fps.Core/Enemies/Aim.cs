using System.Numerics;

namespace Fps.Core.Enemies;

/// <summary>DEC-094 / ENEMY-03. Where to put a shot at a moving player. Planar, so a jump never pulls the aim off the
/// floor, and always from the velocity at launch: turning after the launch is the answer.</summary>
public static class Aim
{
    /// <summary>The point a projectile of this speed meets a target that keeps its present course.</summary>
    public static Vector3 Lead(Vector3 from, Vector3 target, Vector3 velocity, float speed, float factor)
    {
        if (factor <= 0f || speed <= 0f) return target;
        velocity.Y = 0f;
        Vector3 at = target;
        // Three passes settle to a few hundredths of a yard at every authored speed.
        for (int i = 0; i < 3; i++) at = target + velocity * (Vector3.Distance(from, at) / speed);
        return target + (at - target) * factor;
    }

    /// <summary>The floor a delayed strike marks.</summary>
    public static Vector3 Mark(Vector3 target, Vector3 velocity, float seconds, float factor)
    {
        velocity.Y = 0f;
        return target + velocity * (seconds * factor);
    }
}
