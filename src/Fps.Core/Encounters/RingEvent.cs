namespace Fps.Core.Encounters;

public enum RingState { Dormant, Waves, Champion, Complete }
public enum RingAction { Say, OpenMobGate, Summon, SummonChampion, Complete }
public readonly record struct RingCue(RingAction Action, int Value = 0);

/// <summary>DEC-055: source eight-mob schedule and seeded six-champion event; no engine dependency.</summary>
public sealed class RingEvent
{
    private static readonly float[] Times = { 4, 7, 7.2f, 11, 23, 26, 26.2f, 30 };
    private readonly int[] _groups;
    private int _next;
    private float _clearDelay;
    private bool _intro;
    public RingState State { get; private set; }
    public float Elapsed { get; private set; }
    public int ChampionIndex { get; }
    public int Summoned => _next;
    public RingEvent(ulong seed, int[] entries, int championCount)
    {
        if (entries.Length != 6 || championCount != 6) throw new ArgumentException("Ring of Law requires both six-entry source tables.");
        var rng = new Random(unchecked((int)seed) ^ 230);
        _groups = new[] { entries[rng.Next(6)], entries[rng.Next(6)] };
        ChampionIndex = rng.Next(championCount);
    }
    public void Begin() { if (State == RingState.Dormant) { State = RingState.Waves; _intro = true; } }
    public void Reset() { State = RingState.Dormant; Elapsed = 0; _next = 0; _clearDelay = 0; _intro = false; }
    public IReadOnlyList<RingCue> Step(float dt, int livingSummons, bool championDead)
    {
        var cues = new List<RingCue>();
        if (State is RingState.Dormant or RingState.Complete) return cues;
        Elapsed += dt;
        if (_intro) { _intro = false; cues.Add(new(RingAction.Say,5441)); }
        if (State == RingState.Waves)
        {
            while (_next < Times.Length && Elapsed >= Times[_next])
            {
                if (_next == 0) { cues.Add(new(RingAction.Say,5443)); cues.Add(new(RingAction.OpenMobGate)); }
                if (_next == 4) cues.Add(new(RingAction.Say,5444));
                cues.Add(new(RingAction.Summon,_groups[_next / 4])); _next++;
            }
            // Never advance on the same tick as the last summon: the world has not applied that cue yet.
            if (_next == 8 && livingSummons == 0 && cues.All(c => c.Action != RingAction.Summon))
            {
                _clearDelay += dt;
                if (_clearDelay >= 8) { State = RingState.Champion; cues.Add(new(RingAction.Say,5445)); cues.Add(new(RingAction.SummonChampion,ChampionIndex)); }
            }
        }
        else if (championDead) { State = RingState.Complete; cues.Add(new(RingAction.Say,5446)); cues.Add(new(RingAction.Complete)); }
        return cues;
    }
}
