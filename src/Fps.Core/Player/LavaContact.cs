namespace Fps.Core.Player;

/// <summary>MOVE-07: 30 damage per second of actual contact; no per-tick rounding inflation.</summary>
public sealed class LavaContact
{
    private double _remainder;
    public int Step(bool touching, float seconds)
    {
        if (!touching) { _remainder=0; return 0; }
        _remainder += 30.0 * seconds;
        int damage=(int)Math.Floor(_remainder+0.00001);
        _remainder-=damage;
        return damage;
    }
}
