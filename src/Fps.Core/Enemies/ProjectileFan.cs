namespace Fps.Core.Enemies;

/// <summary>DEC-085: closed fans have distinct, evenly spaced directions; open fans include both edges.</summary>
public static class ProjectileFan
{
    public static float SweepRadians(int shot, int count, float span) =>
        count <= 1 ? 0 : (Math.Clamp(shot, 0, count - 1) / (count - 1f) - .5f) * span * MathF.PI / 180f;

    /// <summary>DEC-095. Sideways offset of one runner in a rank abreast. Odd ranks cover the gaps of the even ones.</summary>
    public static float LaneOffset(int index, int count, float spacing, int rank) =>
        (index - (count - 1) * .5f + (rank % 2 == 0 ? 0f : .5f)) * spacing;

    public static float YawRadians(int index, int count, float degrees)
    {
        if(count<=1)return 0;
        float divisor=degrees>=360?count:count-1;
        return (-degrees*.5f+degrees*index/divisor)*MathF.PI/180;
    }
}
