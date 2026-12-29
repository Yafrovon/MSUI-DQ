using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // DEC-111. Variant numbers select individual, auditioned lines in the player's audio pack.
    private sealed record Cast(string Group, int[] Entries, string[] Calls, float Pitch = 1,
        string? Phase2 = null, string? Phase3 = null)
    {
        private int _next;
        public string? Line(int phase) => phase switch
        {
            0 when Calls.Length > 0 => Calls[_next % Calls.Length],
            1 => Phase2,
            2 => Phase3,
            _ => null
        };
        public void Advance() => _next++;
    }

    private readonly Dictionary<int, Cast> _cast = new();
    private readonly HashSet<(int actor, int phase)> _spoken = new();
    private float _nextCall;
    internal int BattleCallCount { get; private set; }

    private bool PrepareBattleCalls()
    {
        string path = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data", "game", "battle-calls.json");
        var groups = JsonSerializer.Deserialize<Cast[]>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        _cast.Clear();
        bool complete = true;
        foreach (var group in groups)
        {
            foreach (int entry in group.Entries) _cast.Add(entry, group);
            foreach (var line in group.Calls.Append(group.Phase2).Append(group.Phase3))
                if (line != null && !_audio!.PrepareBattleCall(line))
                {
                    GD.PushWarning($"Missing battle call {line} for {group.Group}");
                    complete = false;
                }
        }
        return complete;
    }

    private void ResetBattleCalls()
    {
        _audio?.StopBattleCall();
        _nextCall = 0;
        _spoken.Clear();
    }

    // Use the same nearby list and quarter-second cadence as the objective guide.
    private void UpdateBattleAudio(Vector3 from)
    {
        if (_audio == null || _actionMusic == null) return;
        Enemy? speaker = null;
        float closest = float.PositiveInfinity;
        int pressure = 0;
        bool boss = false;
        string? bossKey = null;
        float nearestBoss = float.PositiveInfinity;
        foreach (var enemy in _nearby)
        {
            bool named = enemy.Encounter != null;
            if (named ? !enemy.Encounter!.Woke : enemy.Brain.State == BrainState.Idle) continue;
            float distance = enemy.GlobalPosition.DistanceSquaredTo(from);
            if (distance > (named ? 55 * 55 : 38 * 38)) continue;
            if (!named) pressure++;
            else if (distance < nearestBoss)
            {
                boss = true;
                bossKey = enemy.Encounter!.Definition.Key;
                nearestBoss = distance;
            }
            if (!named && (EpisodeSeconds < _nextCall || speaker?.Encounter != null)) continue;
            int phase = Math.Max(0, enemy.Encounter?.PhaseIndex ?? 0);
            if (!_cast.TryGetValue(enemy.Row.Entry, out var cast) || cast.Line(phase) == null ||
                _spoken.Contains((enemy.Id, phase))) continue;
            if ((!named || speaker?.Encounter != null) && distance >= closest) continue;
            if (!enemy.CanSee(_body!)) continue;
            speaker = enemy;
            closest = distance;
        }

        bool reveal = _finale is { } finale && _board is { Complete: false } && _board.Ready(finale.Boss.Key);
        _audio.LocalScore = _actionMusic.PlayingScore;
        _actionMusic.RequestedSection = MusicSectionAt(from);
        bool ring = _ring?.State == Fps.Core.Encounters.RingState.Champion;
        _actionMusic.Encounter = ring ? "ring-of-law" : reveal ? _finale!.Value.Boss.Key : bossKey;
        _actionMusic.Boss = reveal || ring || boss;
        _actionMusic.Fighting = pressure >= 3;

        if (speaker == null || (boss && speaker.Encounter == null)) return;
        var voice = _cast[speaker.Row.Entry];
        int stage = Math.Max(0, speaker.Encounter?.PhaseIndex ?? 0);
        string line = voice.Line(stage)!;
        if (!_audio.Speak(line, voice.Pitch, speaker.GlobalPosition + Vector3.Up, speaker.Id, boss)) return;
        _spoken.Add((speaker.Id, stage));
        if (stage == 0) voice.Advance();
        _nextCall = EpisodeSeconds + 8;
        BattleCallCount++;
        if (_fixture) GD.Print($"[battle-call] {EpisodeSeconds:F1}s {voice.Group} {line} phase {stage + 1}");
    }
}
