using Godot;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Fps.Client.Audio;

/// <summary>DEC-070/111/113: bundled playlists and optional player overrides. Two bounded voices crossfade.</summary>
public partial class ActionSoundtrack : Node
{
    private readonly AudioStreamPlayer[] _voices = [new(), new()];
    private readonly List<(string title, AudioStream stream, string section, bool opener, float gain)> _tracks = [];
    private readonly float[] _gain = new float[2];
    internal string CurrentTitle => _last < 0 ? "" : _tracks[_last].title;
    private readonly Queue<int> _order = new();
    private static readonly string[] Slots =
        ["northshire", "elwynn", "westfall", "deadmines", "stormwind", "prison", "foundry", "throne", "combat", "boss"];
    private readonly Dictionary<string, List<int>> _score = new();
    private readonly Dictionary<string, List<int>> _local = new();
    private List<int>? Playlist(string slot) => _local.GetValueOrDefault(slot) ?? _score.GetValueOrDefault(slot);
    private readonly Dictionary<string, int> _previousTake = new();
    private readonly Dictionary<string, (int track, float position)> _interrupted = new();
    internal string CurrentSection => _section;
    internal bool PlayingScore => _last >= 0 && Playlist(_section) != null && _playing();
    public bool Boss { get; set; }
    public string? Encounter { get; set; }
    public bool Fighting { get; set; }
    private float _combatHold, _mixDb = -8;
    private readonly Random _random = new();
    private Func<bool> _playing = () => false;
    private int _active, _last = -1, _preferredFirst = -1;
    private float _fade, _playGain;
    public string RequestedSection { get; set; } = "prison";
    private string _section = "", _pending = "";
    private float _pendingSeconds;
    private const float CrossfadeSeconds = 3;

    public void Initialize(string root, Func<bool> playing, string? localFolder = null)
    {
        _playing = playing;
        ProcessMode = ProcessModeEnum.Always;
        foreach (var voice in _voices) { voice.Bus = "ActionMusic"; voice.VolumeDb = -80; AddChild(voice); }
        localFolder ??= Path.Combine(root, "_work", "music");
        if (Directory.Exists(localFolder))
        {
            try
            {
                foreach (string path in Directory.EnumerateFiles(localFolder).Order(StringComparer.OrdinalIgnoreCase))
                {
                    string file = Path.GetFileName(path);
                    if (LocalSlot(file) == null) continue;
                    try { AddLocalTrack(file, File.ReadAllBytes(path)); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { GD.PushWarning($"Skipping local music {file}: {ex.Message}"); }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { GD.PushWarning($"Cannot open local music folder: {ex.Message}"); }
        }
        string manifestPath = Path.Combine(root, "data", "audio", "action-music.json");
        if (!File.Exists(manifestPath)) return;
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        foreach (var track in manifest["tracks"]!.AsArray())
        {
            string file = track!["file"]!.GetValue<string>();
            if (Path.GetFileName(file) != file) continue;
            // DEC-113. A valid player override replaces only its own slot. Do not
            // preload the same music twice when the original local takes are installed.
            string? slot = track["slot"]?.GetValue<string>();
            if (slot != null && _local.ContainsKey(slot)) continue;
            string path = track["bundled"]?.GetValue<bool>() == true
                ? Path.Combine(root, "data", "audio", file)
                : Path.Combine(root, "_work", "action-music", file);
            if (!File.Exists(path)) continue;
            byte[] bytes = File.ReadAllBytes(path);
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(track["sha256"]!.GetValue<string>(), StringComparison.OrdinalIgnoreCase))
            { GD.PushWarning("Action music hash mismatch: " + file); continue; }
            AudioStream? stream = Path.GetExtension(file) switch {
                ".mp3" => new AudioStreamMP3 { Data = bytes, Loop = false },
                ".ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes), _ => null
            };
            if (stream is AudioStreamOggVorbis ogg) ogg.Loop = false;
            if (stream is null || stream.GetLength() <= CrossfadeSeconds * 2) { stream?.Dispose(); continue; }
            string title = track["title"]!.GetValue<string>();
            if (file == manifest["firstTrack"]?.GetValue<string>()) _preferredFirst = _tracks.Count;
            if (slot != null)
            {
                if (!_score.TryGetValue(slot, out var entries)) _score.Add(slot, entries = []);
                entries.Add(_tracks.Count);
            }
            string section = slot != null ? "slot/" + slot : track["section"]?.GetValue<string>() ?? "";
            _tracks.Add((title, stream, section,
                track["opener"]?.GetValue<bool>() ?? false, track["gainDb"]?.GetValue<float>() ?? 0));
            string license=track["license"]?.GetValue<string>() ?? manifest["license"]?.GetValue<string>() ?? "unspecified";
            GD.Print($"[action-music] verified {license}: {title}, {stream.GetLength():F2}s");
        }
        GD.Print($"[action-music] {_tracks.Count} tracks preloaded, {_score.Count} bundled and {_local.Count} local slots on ActionMusic");
    }

    private static string? LocalSlot(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        if (Path.GetExtension(file).ToLowerInvariant() is not (".mp3" or ".ogg") ||
            name.Length < 2 || !char.IsAsciiDigit(name[0]) || !char.IsAsciiDigit(name[1])) return null;
        int slot = int.Parse(name.AsSpan(0, 2));
        if (slot < 1 || slot > Slots.Length) return null;
        if (name.Length == 2 || name[2] is ' ' or '-' or '_') return Slots[slot - 1];
        // DEC-111: 09@foundry and 10@hogger can override a shared fight playlist.
        if (slot < 9 || name[2] != '@') return null;
        string scope = name[3..].Split(' ', 2)[0].ToLowerInvariant();
        if (scope.Length == 0 || scope.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')) return null;
        return Slots[slot - 1] + "@" + scope;
    }

    internal bool AddLocalTrack(string file, byte[] bytes)
    {
        if (LocalSlot(file) is not { } slot) return false;
        AudioStream? stream = Path.GetExtension(file).Equals(".mp3", StringComparison.OrdinalIgnoreCase)
            ? new AudioStreamMP3 { Data = bytes, Loop = false } : AudioStreamOggVorbis.LoadFromBuffer(bytes);
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = false;
        if (stream == null || stream.GetLength() <= CrossfadeSeconds * 2)
        {
            GD.PushWarning("Skipping unreadable or short local track: " + file);
            stream?.Dispose();
            return false;
        }
        if (!_local.TryGetValue(slot, out var tracks)) _local.Add(slot, tracks = []);
        _interrupted.Remove(slot);
        tracks.Add(_tracks.Count);
        _tracks.Add((Path.GetFileNameWithoutExtension(file), stream, "slot/" + slot, false, 0));
        GD.Print($"[action-music] local {slot}: {file}");
        return true;
    }

    private static bool CombatSlot(string slot) => slot == "combat" || slot.StartsWith("combat@", StringComparison.Ordinal);
    private static bool BossSlot(string slot) => slot == "boss" || slot.StartsWith("boss@", StringComparison.Ordinal);

    private string RequestedPlaylist()
    {
        if (Boss)
        {
            if (Encounter != null && Playlist("boss@" + Encounter) != null) return "boss@" + Encounter;
            if (Playlist("boss") != null) return "boss";
        }
        if (Boss || Fighting || _combatHold > 0)
        {
            if (Playlist("combat@" + RequestedSection) != null) return "combat@" + RequestedSection;
            if (Playlist("combat") != null) return "combat";
        }
        return RequestedSection;
    }

    private void Next(bool entering)
    {
        float start = 0;
        if (entering && _interrupted.Remove(_section, out var resume))
        {
            _order.Enqueue(resume.track);
            start = resume.position;
        }
        if (_order.Count == 0)
        {
            // One take loops alone. Other areas must never leak into its playlist.
            int[] bag;
            if (Playlist(_section) is { } takes) bag = takes.ToArray();
            else
            {
                var original = Enumerable.Range(0, _tracks.Count)
                    .Where(i => !_tracks[i].section.StartsWith("slot/", StringComparison.Ordinal));
                bag = original.Where(i => _tracks[i].section == _section || _tracks[i].section == "").ToArray();
                if (bag.Length < 2) bag = original.ToArray();
            }
            if (bag.Length == 0) return;
            _random.Shuffle(bag);
            int preferred = entering ? Array.FindIndex(bag, i => _tracks[i].section == _section && _tracks[i].opener) : -1;
            if (preferred < 0 && _last < 0) preferred = Array.IndexOf(bag, _preferredFirst);
            if (preferred >= 0) (bag[0],bag[preferred])=(bag[preferred],bag[0]);
            if (bag.Length > 1 && bag[0] == _previousTake.GetValueOrDefault(_section, _last)) (bag[0], bag[1]) = (bag[1], bag[0]);
            foreach (int index in bag) _order.Enqueue(index);
        }
        _last = _order.Dequeue();
        if (Playlist(_section) != null) _previousTake[_section] = _last;
        _active = 1 - _active;
        _voices[_active].Stop();
        _voices[_active].Stream = _tracks[_last].stream;
        _gain[_active] = _tracks[_last].gain;
        _voices[_active].VolumeDb = -80;
        _voices[_active].Play(start);
        _fade = 0;
        GD.Print($"[action-music] {_section}: playing {_tracks[_last].title}");
    }

    public override void _Process(double delta)
    {
        if (_tracks.Count == 0) return;
        bool playing = _playing();
        _playGain = Mathf.MoveToward(_playGain, playing ? 1 : 0, (float)delta * 2.5f);
        foreach (var voice in _voices) voice.StreamPaused = !playing && _playGain <= 0;
        if (!playing && _playGain <= 0) return;
        if (playing)
        {
            // Let single enemies pass. Hold a confirmed fight across short gaps between packs.
            if (Fighting && CombatSlot(_section)) _combatHold = 9;
            else _combatHold = Math.Max(0, _combatHold - (float)delta);
            _mixDb = Mathf.MoveToward(_mixDb, Boss ? -2 : Fighting || _combatHold > 0 ? -5 : -8, (float)delta * 3);
            string requested = RequestedPlaylist();
            if (_pending != requested) { _pending = requested; _pendingSeconds = 0; }
            _pendingSeconds += (float)delta;
            float wait = Boss ? 0 : CombatSlot(_pending) ? 3 : 2;
            bool entering = _last < 0 || (_pending != _section && _pendingSeconds >= wait && _fade >= 1);
            if (entering)
            {
                // Let the area and pack themes progress across short fights. Boss entrances always start fresh.
                if (_last >= 0 && !BossSlot(_section) &&
                    (CombatSlot(_section) || CombatSlot(_pending) || BossSlot(_pending)))
                {
                    float position = _voices[_active].GetPlaybackPosition();
                    if (_tracks[_last].stream.GetLength() - position > CrossfadeSeconds * 2)
                        _interrupted[_section] = (_last, position);
                }
                _section = _pending;
                _order.Clear();
                if (_last < 0 || _tracks.Count > 1) Next(true);
            }
            else if (_last >= 0 && (!_voices[_active].Playing ||
                (_fade >= 1 && _voices[_active].GetPlaybackPosition() >= _tracks[_last].stream.GetLength() - CrossfadeSeconds)))
                Next(false);
        }
        _fade = Math.Min(1, _fade + (float)delta / CrossfadeSeconds);
        _voices[_active].VolumeDb = _mixDb + _gain[_active] + Mathf.LinearToDb(Math.Max(.0001f, _playGain * _fade));
        _voices[1 - _active].VolumeDb = _mixDb + _gain[1 - _active] + Mathf.LinearToDb(Math.Max(.0001f, _playGain * (1 - _fade)));
        if (_fade >= 1) _voices[1 - _active].Stop();
    }
}
