namespace Fps.Core;

/// <summary>ENC-08. Seeded System.Random with a restorable draw position.
/// Only the small-range Next overload and single-sample draws are used.</summary>
public sealed class CheckpointRandom(int seed)
{
    private readonly Random _random = new(seed);
    private int _draws;
    public int Next(int min, int max)
    {
        _draws++;
        return _random.Next(min, max);
    }
    public double NextDouble()
    {
        _draws++;
        return _random.NextDouble();
    }
    public float NextSingle()
    {
        float value;
        do value = (float)NextDouble(); while (value >= 1);
        return value;
    }
    public CheckpointRandom Copy()
    {
        var copy = new CheckpointRandom(seed);
        for (int i = 0; i < _draws; i++) copy.NextDouble();
        return copy;
    }
}
