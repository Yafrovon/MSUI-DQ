namespace Fps.Core.Campaign;

/// <summary>
/// DEC-108. Blackrock Depths saves at its rooms and bosses. Between two of a zone's objectives there can be a mile of road, so out
/// there the walk itself asks for a save, and whoever dies comes back fit to try again.
/// </summary>
public static class RoadSave
{
    public const float EveryYards = 220f;
    /// <summary>A boss beaten at three health points used to be the start of a loop: the exact health came back every time.</summary>
    public const int LeastHealth = 50;

    /// <summary>A save beside a boss who has not woken yet puts the player in front of him again and again.</summary>
    public const float BossYards = 18f;

    public static bool Due(float yardsFromLastSave, bool pending) => !pending && yardsFromLastSave >= EveryYards;
    public static int Health(int saved) => Math.Max(LeastHealth, saved);
}
