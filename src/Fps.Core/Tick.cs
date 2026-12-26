namespace Fps.Core;

/// <summary>The fixed simulation tick (FPS-LAW ENG-02). Rendering interpolates between ticks;
/// look is sampled per frame and is not tick-bound (MOVE-05).</summary>
public static class Tick
{
    public const int Hz = 60;
    public const float Seconds = 1f / Hz;
}
