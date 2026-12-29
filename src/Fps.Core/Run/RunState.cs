using Fps.Core.Loot;
using Fps.Core.Weapons;

namespace Fps.Core.Run;

/// <summary>
/// Everything a single run decides from its seed (FPS-LAW ENC-08/09, DEC-025): the order bosses drop
/// the weapons, the cosmetic display drawn for each weapon, and the run's counters. Checkpoints are
/// restored from this plus the arsenal and vitals; nothing here persists across runs.
/// </summary>
public sealed class RunState
{
    private readonly WeaponTable _table;
    private readonly Dictionary<string, int> _displays = new();
    private readonly HashSet<string> _keys = new();
    private readonly HashSet<string> _secrets = new();
    private readonly HashSet<string> _killed = new();

    public RunState(ulong seed, WeaponTable table, string startWeaponId = "starter-blunderbuss")
    {
        Seed = seed;
        _table = table;
        StartingLoadout=table.StartingLoadout.Length>0 ? table.StartingLoadout : new[]{new StartingWeapon{WeaponId=startWeaponId}};
        StartWeaponId = StartingLoadout[0].WeaponId;
        var pool = table.Weapons.Where(w => !w.FloorOnly && !StartingLoadout.Any(s=>s.WeaponId==w.Id)).OrderBy(w => w.Slot).Select(w => w.Id).ToList();
        var order = WeaponDropPool.Order(seed, pool).ToList();
        // DEC-072: first reward is a staff; retain the seed's remaining unique order.
        int firstStaff = order.FindIndex(id => table.Find(id)!.Family == "staff");
        if (firstStaff > 0) { string staff = order[firstStaff]; order.RemoveAt(firstStaff); order.Insert(0, staff); }
        DropOrder = order;
        foreach (var w in table.Weapons)
            _displays[w.Id] = StartingLoadout.FirstOrDefault(s=>s.WeaponId==w.Id)?.ItemEntry ?? WeaponDropPool.DisplayFor(seed, w.Id, w.DisplayCandidates);
    }

    public ulong Seed { get; }
    public string StartWeaponId { get; }
    public IReadOnlyList<StartingWeapon> StartingLoadout {get;}
    /// <summary>DEC-080: exact opening ammo, independent of weapon-pickup grants; checkpoint-ready.</summary>
    public void EquipStartingLoadout(Arsenal arsenal)=>arsenal.Restore(new Arsenal.Snapshot(
        StartingLoadout.Select(s=>s.WeaponId).ToArray(),
        _table.Ammo.Keys.Select(kind=>new KeyValuePair<AmmoKind,int>(kind,StartingLoadout.Where(s=>(s.AmmoType??_table.Find(s.WeaponId)!.Ammo)==kind).Sum(s=>s.Ammo))).ToArray(),StartWeaponId));
    /// <summary>Boss index (0-based along the route) → weapon id dropped.</summary>
    public IReadOnlyList<string> DropOrder { get; }
    public int BossesDefeated { get; private set; }
    public int Kills { get; private set; }
    public int SecretsFound { get; private set; }
    public IReadOnlyCollection<string> Keys => _keys;

    /// <summary>The item entry whose model and icon present this weapon in this run (cosmetic, ENC-09).</summary>
    public int DisplayFor(string weaponId) => _displays.GetValueOrDefault(weaponId);

    /// <summary>The weapon the next boss drops, or null once the pool is spent.</summary>
    public string? NextBossDrop() => BossesDefeated < DropOrder.Count ? DropOrder[BossesDefeated] : null;

    public string? BossDefeated()
    {
        string? drop = NextBossDrop();
        BossesDefeated++;
        return drop;
    }

    // ENC-08. Capture values, never references to mutable run collections.
    public sealed record Snapshot(int Bosses, int Kills, int Secrets, string[] Keys, string[] Discovered, string[] Killed);
    public Snapshot Save() => new(BossesDefeated, Kills, SecretsFound, _keys.ToArray(), _secrets.ToArray(), _killed.ToArray());
    public void Restore(Snapshot state)
    {
        BossesDefeated = state.Bosses;
        Kills = state.Kills;
        SecretsFound = state.Secrets;
        _keys.Clear(); _keys.UnionWith(state.Keys);
        _secrets.Clear(); _secrets.UnionWith(state.Discovered);
        _killed.Clear(); _killed.UnionWith(state.Killed);
    }

    public bool Defeated(string key) => _killed.Contains("boss:" + key);
    /// <summary>DEC-108. A source spawn killed in this run stays dead when the chapter is loaded again.</summary>
    public bool WasKilled(string identity) => _killed.Contains(identity);

    /// <summary>ENEMY-05 / DEC-111. The checkpoint already carries both counts and the unique identities.</summary>
    public string? CountKill(string? identity = null, bool sparseHealing = false)
    {
        if (identity is not null && !_killed.Add(identity)) return null;
        Kills++;
        if (identity?.StartsWith("boss:", StringComparison.Ordinal) == true) return null;
        int ordinary = Kills - BossesDefeated;
        // DEC-112. In the opening chapters omit every second potion, retaining all armor.
        if (sparseHealing && ordinary % 40 == 30) return null;
        return (ordinary % 20) switch
        {
            10 => "health-small",
            0 => "armor-small",
            _ => null
        };
    }
    public void CountSecret() => SecretsFound++;
    public bool DiscoverSecret(string id)
    {
        if (!_secrets.Add(id)) return false;
        SecretsFound++;
        return true;
    }
    public bool GiveKey(string keyId) => _keys.Add(keyId);
    public bool HasKey(string keyId) => _keys.Contains(keyId);
}
