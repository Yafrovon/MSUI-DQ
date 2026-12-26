namespace Fps.Core.Enemies;

/// <summary>DEC-085: closed fans have distinct, evenly spaced directions; open fans include both edges.</summary>
public static class ProjectileFan
{
    public static float SweepRadians(int shot, int count, float span) =>
        count <= 1 ? 0 : (Math.Clamp(shot, 0, count - 1) / (count - 1f) - .5f) * span * MathF.PI / 180f;

    public static float YawRadians(int index, int count, float degrees)
    {
        if(count<=1)return 0;
        float divisor=degrees>=360?count:count-1;
        return (-degrees*.5f+degrees*index/divisor)*MathF.PI/180;
    }
}
