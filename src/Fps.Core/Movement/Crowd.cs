using System.Numerics;
namespace Fps.Core.Movement;

/// <summary>Another creature on the floor: where it stands and how near this one may come.</summary>
public readonly record struct Neighbour(Vector3 Feet, float Clearance);

/// <summary>
/// ENEMY-06, DEC-104. A wide creature is solid to others on their rounds. The movement capsule stays narrow so that a golem fits
/// its own doors; what may not happen is a hound standing inside Roccor. Nothing here moves a body: it only turns a
/// step that would enter another into one that goes round it.
/// </summary>
public static class Crowd
{
    public const float Wide = .9f, WidestKept = 2.4f;

    /// <summary>The room a creature needs: what is drawn, for wide ones, and the capsule for everyone else.</summary>
    public static float Girth(float drawn, float capsule) => drawn >= Wide && drawn > capsule ? Math.Max(capsule, Math.Min(drawn, WidestKept)) : 0;

    public static Vector3 Around(Vector3 feet, Vector3 velocity, float speed, ReadOnlySpan<Neighbour> others)
    {
        foreach (Neighbour other in others)
        {
            Vector3 out_ = (feet - other.Feet) with { Y = 0 };
            float d = out_.Length();
            if (d >= other.Clearance) continue;
            out_ = d > .01f ? out_ / d : Vector3.UnitX;
            float inward = -Vector3.Dot(velocity, out_);
            if (inward > 0)
            {
                velocity += out_ * inward;
                // Head on, nothing is left to slide with. Keep the side already leaned to, so it does not dither.
                var side = new Vector3(-out_.Z, 0, out_.X);
                if (Vector3.Dot(velocity, side) < 0) side = -side;
                velocity += side * Math.Max(0, inward - (velocity with { Y = 0 }).Length());
            }
            velocity += out_ * speed * Math.Min(1, 2 * (1 - d / other.Clearance));
        }
        float length = velocity.Length();
        return length > speed && length > 0 ? velocity * (speed / length) : velocity;
    }
}
