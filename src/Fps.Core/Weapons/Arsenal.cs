namespace Fps.Core.Weapons;

/// <summary>Per-tick input to the arsenal. The three holds are the raw button states; SelectSlot
/// is a number key (1..9) pressed this tick; WheelDelta is ±1 per notch.</summary>
public readonly record struct ArsenalInput(bool PrimaryHeld, bool SecondaryHeld, bool TertiaryHeld, int SelectSlot = 0, int WheelDelta = 0)
{
    public static readonly ArsenalInput None = new(false, false, false);

    public bool Held(ModeSlot slot) => slot switch
    {
        ModeSlot.Primary => PrimaryHeld,
        ModeSlot.Secondary => SecondaryHeld,
        _ => TertiaryHeld,
    };
}

/// <summary>Something the presentation layer must show and the world must resolve: a shot, a beam
/// tick, or an empty click. ChargeFraction is 1 for a released Charge mode.</summary>
public readonly record struct ShotEvent(string WeaponId, ModeSlot Mode, ShotArchetype Archetype, FireMode Definition, bool Empty, float DurationSeconds = 0)
{
    public bool IsBeamTick => Archetype == ShotArchetype.Beam && !Empty;
}

/// <summary>
/// The player's weapons and ammo as a deterministic state machine (FPS-LAW WEAP-03/04/08, ENC-09).
/// Switching is instant apart from a 150 ms raise that firing cancels; refire is the only cadence;
/// ammo counts down and clicks at zero; the wand's primary never runs out; Charge fires on release
/// after a full hold, or automatically after a click for AutoCharge; Beam drains ammo per second while held. Nothing here knows about Godot.
/// </summary>
public sealed class Arsenal
{
    public const float RaiseSeconds = 0.15f;

    private readonly WeaponTable _table;
    private readonly HashSet<string> _held = new();
    private readonly Dictionary<string, WeaponDefinition> _upgraded = new();
    private readonly Dictionary<string, int> _tier = new();
    private readonly Dictionary<AmmoKind, int> _ammo = new();
    private readonly Dictionary<(string, ModeSlot), float> _refire = new();
    private readonly List<ShotEvent> _events = new();
    private float _raiseRemaining;
    private float _charge;
    private ModeSlot? _charging;
    private float _beamDrain;
    private readonly HashSet<ModeSlot> _chargeButtonsDown = new();

    public Arsenal(WeaponTable table)
    {
        _table = table;
        foreach (var kind in table.Ammo.Keys) _ammo[kind] = 0;
    }

    /// <summary>Checkpoint state (FPS-LAW ENC-08): what is held, the ammo, and the active weapon.</summary>
    public sealed record Snapshot(string[] Held, KeyValuePair<AmmoKind, int>[] Ammo, string? Active)
    {
        public float BeamDrain { get; init; }
        public KeyValuePair<(string, ModeSlot), float>[] Recovery { get; init; } = [];
        /// <summary>DEC-100: slot weapon id to the upgrade item it holds.</summary>
        public KeyValuePair<string, int>[] Upgrades { get; init; } = [];
    }

    public Snapshot Save() => new(_held.OrderBy(x => x).ToArray(), _ammo.ToArray(), ActiveId) { Recovery = _refire.ToArray(), BeamDrain = _beamDrain, Upgrades = _tier.ToArray() };

    public void Restore(Snapshot snapshot)
    {
        _held.Clear();
        foreach (string id in snapshot.Held) if (_table.Find(id) is not null) _held.Add(id);
        _tier.Clear();
        _upgraded.Clear();
        foreach (var (id, item) in snapshot.Upgrades) if (_held.Contains(id)) Fit(id, item);
        foreach (var kind in _table.Ammo.Keys) _ammo[kind] = 0;
        foreach (var (kind, count) in snapshot.Ammo) _ammo[kind] = Math.Clamp(count, 0, AmmoCap(kind));
        ActiveId = snapshot.Active is not null && _held.Contains(snapshot.Active) ? snapshot.Active : _held.OrderBy(id => _table.Find(id)!.Slot).FirstOrDefault();
        _raiseRemaining = 0f;
        _charge = 0f;
        _charging = null;
        _beamDrain = snapshot.BeamDrain;
        _refire.Clear();
        foreach (var (mode, time) in snapshot.Recovery) _refire[mode] = time;
        _chargeButtonsDown.Clear();
    }

    public string? ActiveId { get; private set; }
    public WeaponDefinition? Active => ActiveId is null ? null : Definition(ActiveId);
    /// <summary>The weapon as it is held now, with the modes and name of its upgrade.</summary>
    public WeaponDefinition? Definition(string id) => _upgraded.GetValueOrDefault(id) ?? _table.Find(id);
    /// <summary>The upgrade item in this slot, or null while it holds what the run first gave it.</summary>
    public int? UpgradeOf(string id) => _tier.TryGetValue(id, out int item) ? item : null;
    public bool Raising => _raiseRemaining > 0f;
    public float ChargeFraction => _charging is null ? 0f : MathF.Min(1f, _charge / MathF.Max(1e-3f, ChargeSecondsOf(_charging.Value)));
    public float CooldownRemaining(ModeSlot slot) => ActiveId is null ? 0f : _refire.GetValueOrDefault((ActiveId, slot));
    public IReadOnlyCollection<string> Held => _held;
    public int Ammo(AmmoKind kind) => kind == AmmoKind.None ? int.MaxValue : _ammo.GetValueOrDefault(kind);
    public int ShotsRemaining(WeaponDefinition weapon,FireMode mode)=>weapon.AmmoFor(mode)==AmmoKind.None || mode.AmmoCost<=0 ? int.MaxValue : Ammo(weapon.AmmoFor(mode))/mode.AmmoCost;
    public int AmmoCap(AmmoKind kind) => _table.Ammo.TryGetValue(kind, out var d) ? d.Cap : 0;
    /// <summary>DEC-081: held finite modes, including the starter's RMB, unlock their ammo pickups.</summary>
    public bool UsesAmmo(AmmoKind kind) => kind != AmmoKind.None && _held.Any(id => Definition(id) is {} w && w.Modes.Any(m=>w.AmmoFor(m)==kind));

    /// <summary>Weapon pickup (ENC-07/09): adds the weapon and its large ammo, and switches to it
    /// the first time (Quake auto-switches on a new weapon). Returns false if already held.</summary>
    public bool Give(string weaponId)
    {
        var w = _table.Find(weaponId) ?? throw new ArgumentException($"unknown weapon {weaponId}");
        bool isNew = _held.Add(weaponId);
        if (w.Ammo != AmmoKind.None && _table.Ammo.TryGetValue(w.Ammo, out var def)) AddAmmo(w.Ammo, def.Large);
        if (isNew) Select(w.Slot);
        return isNew;
    }

    /// <summary>DEC-100: the later weapon takes the slot, whether or not the earlier one was ever picked up, comes with
    /// its large ammo and goes straight into the hand. Returns false when the slot already holds this tier or a better one.</summary>
    public bool Upgrade(string weaponId, int itemEntry)
    {
        var w = _table.Find(weaponId) ?? throw new ArgumentException($"unknown weapon {weaponId}");
        int rank = Rank(w, itemEntry);
        if (rank < 0) throw new ArgumentException($"{itemEntry} is not an upgrade of {weaponId}");
        foreach (var kind in w.Upgrades[rank].Modes.Select(w.AmmoFor).Distinct())
            if (_table.Ammo.TryGetValue(kind, out var def)) AddAmmo(kind, def.Large);
        if (UpgradeOf(weaponId) is { } held && Rank(w, held) >= rank) return false;
        _held.Add(weaponId);
        Fit(weaponId, itemEntry);
        foreach (var key in _refire.Keys.Where(k => k.Item1 == weaponId).ToArray()) _refire.Remove(key);
        if (!Select(w.Slot))
        {
            _raiseRemaining = RaiseSeconds;
            _charge = 0f;
            _charging = null;
        }
        return true;
    }

    private static int Rank(WeaponDefinition w, int itemEntry) => Array.FindIndex(w.Upgrades, u => u.ItemEntry == itemEntry);

    private void Fit(string id, int item)
    {
        if (_table.Find(id) is not { } w || Array.Find(w.Upgrades, u => u.ItemEntry == item) is not { } up) return;
        _tier[id] = item;
        _upgraded[id] = w with { Name = up.Name, Modes = up.Modes };
    }

    /// <summary>Ammo pickup, capped. Returns the amount actually added (0 means "leave it lying").</summary>
    public int AddAmmo(AmmoKind kind, int amount)
    {
        if (kind == AmmoKind.None || amount <= 0) return 0;
        int cap = AmmoCap(kind);
        int have = _ammo.GetValueOrDefault(kind);
        int added = Math.Min(amount, cap - have);
        if (added <= 0) return 0;
        _ammo[kind] = have + added;
        return added;
    }

    public bool Select(int slot)
    {
        var w = _table.BySlot(slot);
        if (w is null || !_held.Contains(w.Id) || w.Id == ActiveId) return false;
        ActiveId = w.Id;
        _raiseRemaining = RaiseSeconds;
        _charge = 0f;
        _charging = null;
        return true;
    }

    public bool Cycle(int delta)
    {
        if (ActiveId is null || delta == 0) return false;
        var ordered = _table.Weapons.Where(w => _held.Contains(w.Id)).OrderBy(w => w.Slot).ToList();
        int i = ordered.FindIndex(w => w.Id == ActiveId);
        if (i < 0 || ordered.Count < 2) return false;
        int n = ((i + Math.Sign(delta)) % ordered.Count + ordered.Count) % ordered.Count;
        return Select(ordered[n].Slot);
    }

    /// <summary>Advance one tick. Returns the shot events produced this tick (usually 0 or 1).</summary>
    public IReadOnlyList<ShotEvent> Tick(in ArsenalInput input, float dt)
    {
        _events.Clear();
        foreach (var slot in _chargeButtonsDown.ToArray())
            if (!input.Held(slot)) _chargeButtonsDown.Remove(slot);
        if (input.SelectSlot is >= 1 and <= 9) Select(input.SelectSlot);
        else if (input.WheelDelta != 0) Cycle(input.WheelDelta);

        foreach (var key in _refire.Keys.ToList())
        {
            float r = _refire[key] - dt;
            if (r <= 1e-4f) _refire.Remove(key); else _refire[key] = r; // epsilon: a 0.2 s cadence expires on the 12th 60 Hz tick
        }

        var weapon = Active;
        if (weapon is null) return _events;

        bool anyHeld = input.PrimaryHeld || input.SecondaryHeld || input.TertiaryHeld;
        if (_raiseRemaining > 0f)
        {
            _raiseRemaining = anyHeld ? 0f : _raiseRemaining - dt; // WEAP-03: firing cancels the raise
            if (_raiseRemaining > 0f) return _events;
        }

        foreach (var mode in weapon.Modes)
        {
            // DEC-072: primary cannot spend a super's last ammo while RMB is engaged.
            if (mode.Slot == ModeSlot.Primary && (input.SecondaryHeld || _charging == ModeSlot.Secondary)) continue;
            bool held = input.Held(mode.Slot);
            switch (mode.Archetype)
            {
                case ShotArchetype.Charge:
                    TickCharge(weapon, mode, held, dt);
                    break;
                case ShotArchetype.Beam:
                    TickBeam(weapon, mode, held, dt);
                    break;
                default:
                    bool trigger = mode.PressOnly ? held && _chargeButtonsDown.Add(mode.Slot) : held;
                    if (trigger && !_refire.ContainsKey((weapon.Id, mode.Slot))) Fire(weapon, mode);
                    break;
            }
        }
        return _events;
    }

    private void TickCharge(WeaponDefinition weapon, FireMode mode, bool held, float dt)
    {
        bool pressed = held && _chargeButtonsDown.Add(mode.Slot);
        if (!held) _chargeButtonsDown.Remove(mode.Slot);
        if (_refire.ContainsKey((weapon.Id, mode.Slot))) return;
        if (mode.AutoCharge)
        {
            if (pressed && _charging is null) { _charging = mode.Slot; _charge = 0f; }
            if (_charging != mode.Slot) return;
            _charge += dt;
            if (_charge + 1e-4f >= mode.ChargeSeconds)
            {
                _charging = null;
                _charge = 0f;
                Fire(weapon, mode);
            }
            return;
        }
        if (held)
        {
            if (_charging is null || _charging == mode.Slot)
            {
                _charging = mode.Slot;
                _charge += dt;
            }
            return;
        }
        if (_charging != mode.Slot) return;
        bool full = _charge >= mode.ChargeSeconds;
        _charging = null;
        _charge = 0f;
        if (full && !_refire.ContainsKey((weapon.Id, mode.Slot))) Fire(weapon, mode);
    }

    private void TickBeam(WeaponDefinition weapon, FireMode mode, bool held, float dt)
    {
        if (!held) return; // preserve fractional consumption: tapping the channel is not free (WEAP-04).
        if (weapon.AmmoFor(mode) != AmmoKind.None)
        {
            int have = _ammo.GetValueOrDefault(weapon.AmmoFor(mode));
            float pendingDrain = _beamDrain + mode.AmmoCost * dt;
            int whole = (int)pendingDrain;
            // DEC-072: holding an empty channel must not accrue a debt that blocks
            // later mana pickups. Only paid channel ticks advance consumption.
            if (have <= 0 || have < whole)
            {
                _events.Add(new ShotEvent(weapon.Id, mode.Slot, mode.Archetype, mode, Empty: true));
                return;
            }
            if (whole > 0)
            {
                _ammo[weapon.AmmoFor(mode)] = have - whole;
            }
            _beamDrain = pendingDrain - whole;
        }
        _events.Add(new ShotEvent(weapon.Id, mode.Slot, mode.Archetype, mode, Empty: false, DurationSeconds: dt));
    }

    private void Fire(WeaponDefinition weapon, FireMode mode)
    {
        float refire = MathF.Max(mode.CooldownSeconds, mode.RefireSeconds > 0f ? mode.RefireSeconds : Fps.Core.Tick.Seconds);
        _refire[(weapon.Id, mode.Slot)] = refire;
        if (weapon.AmmoFor(mode) != AmmoKind.None && mode.AmmoCost > 0)
        {
            int have = _ammo.GetValueOrDefault(weapon.AmmoFor(mode));
            if (have < mode.AmmoCost)
            {
                _events.Add(new ShotEvent(weapon.Id, mode.Slot, mode.Archetype, mode, Empty: true));
                return;
            }
            _ammo[weapon.AmmoFor(mode)] = have - mode.AmmoCost;
        }
        _events.Add(new ShotEvent(weapon.Id, mode.Slot, mode.Archetype, mode, Empty: false));
    }

    private float ChargeSecondsOf(ModeSlot slot) => Active?.Mode(slot)?.ChargeSeconds ?? 0f;
}
