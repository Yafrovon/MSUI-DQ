namespace Fps.Core.Loot;

/// <summary>
/// ENC-09: every boss drops one weapon drawn per run from the pool minus what is held, so the order
/// the arsenal arrives in differs between runs and no boss has "its" weapon. The order is a seeded
/// permutation of the pool (SplitMix64 + Fisher–Yates), so a run is reproducible from its seed and
/// the k-th boss always drops the k-th weapon of that permutation. Secrets never grant a weapon the
/// run has not yet earned, which keeps "held" a prefix of the permutation.
/// </summary>
public static class WeaponDropPool
{
    public static IReadOnlyList<string> Order(ulong seed, IReadOnlyList<string> pool)
    {
        var order = pool.ToArray();
        ulong state = seed;
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = (int)(Next(ref state) % (ulong)(i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }
        return order;
    }

    /// <summary>The weapon the boss with index <paramref name="bossIndex"/> (0-based along the route)
    /// drops on this seed, or null when the pool is exhausted.</summary>
    public static string? DropFor(ulong seed, IReadOnlyList<string> pool, int bossIndex)
    {
        var order = Order(seed, pool);
        return bossIndex >= 0 && bossIndex < order.Count ? order[bossIndex] : null;
    }

    /// <summary>A cosmetic pick among a weapon's display candidates (ENC-09: display variants may be
    /// drawn per run). Deterministic for (seed, weaponId).</summary>
    public static int DisplayFor(ulong seed, string weaponId, IReadOnlyList<int> candidates)
    {
        if (candidates.Count == 0) return 0;
        ulong state = seed ^ Hash(weaponId);
        return candidates[(int)(Next(ref state) % (ulong)candidates.Count)];
    }

    private static ulong Next(ref ulong state)
    {
        // SplitMix64
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static ulong Hash(string s)
    {
        ulong h = 1469598103934665603UL;
        foreach (char c in s) { h ^= c; h *= 1099511628211UL; }
        return h;
    }
}
