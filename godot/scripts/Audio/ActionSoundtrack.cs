using Godot;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Fps.Client.Audio;

/// <summary>DEC-070: optional pinned music layer, preloaded before play. Two bounded voices crossfade.</summary>
public partial class ActionSoundtrack : Node
{
    private readonly AudioStreamPlayer[] _voices = [new(), new()];
    private readonly List<(string title, AudioStream stream, string section, bool opener, float gain)> _tracks = [];
    private readonly float[] _gain = new float[2];
    internal string CurrentTitle => _last < 0 ? "" : _tracks[_last].title;
    private readonly Queue<int> _order = new();
    private readonly Random _random = new();
    private Func<bool> _playing = () => false;
    private int _active, _last = -1, _preferredFirst = -1;
    private float _fade, _playGain;
    public string RequestedSection { get; set; } = "prison";
    private string _section = "", _pending = "";
    private float _pendingSeconds;
    private const float CrossfadeSeconds = 3, BaseDb = 0;

    public void Initialize(string root, Func<bool> playing)
    {
        _playing = playing;
        ProcessMode = ProcessModeEnum.Always;
        foreach (var voice in _voices) { voice.Bus = "ActionMusic"; voice.VolumeDb = -80; AddChild(voice); }
        string manifestPath = Path.Combine(root, "data", "audio", "action-music.json");
        if (!File.Exists(manifestPath)) return;
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        foreach (var track in manifest["tracks"]!.AsArray())
        {
            string file = track!["file"]!.GetValue<string>();
            if (Path.GetFileName(file) != file) continue;
            // DEC-091 keeps the four approved recordings separate from optional downloads.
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
            _tracks.Add((title, stream, track["section"]?.GetValue<string>() ?? "",
                track["opener"]?.GetValue<bool>() ?? false, track["gainDb"]?.GetValue<float>() ?? 0));
            string license=track["license"]?.GetValue<string>() ?? manifest["license"]?.GetValue<string>() ?? "unspecified";
            GD.Print($"[action-music] verified {license}: {title}, {stream.GetLength():F2}s");
        }
        GD.Print($"[action-music] {_tracks.Count} tracks preloaded; separate ActionMusic bus; base {BaseDb} dB");
    }

    private void Next(bool entering)
    {
        if (_order.Count == 0)
        {
            // DEC-090: keep each section's opener local and mix in shared tracks.
            int[] bag = Enumerable.Range(0, _tracks.Count)
                .Where(i => _tracks[i].section == _section || _tracks[i].section == "").ToArray();
            if (bag.Length < 2) bag = Enumerable.Range(0, _tracks.Count).ToArray();
            _random.Shuffle(bag);
            int preferred = entering ? Array.FindIndex(bag, i => _tracks[i].section == _section && _tracks[i].opener) : -1;
            if (preferred < 0 && _last < 0) preferred = Array.IndexOf(bag, _preferredFirst);
            if (preferred >= 0) (bag[0],bag[preferred])=(bag[preferred],bag[0]);
            if (bag.Length > 1 && bag[0] == _last) (bag[0], bag[1]) = (bag[1], bag[0]);
            foreach (int index in bag) _order.Enqueue(index);
        }
        _last = _order.Dequeue();
        _active = 1 - _active;
        _voices[_active].Stop();
        _voices[_active].Stream = _tracks[_last].stream;
        _gain[_active] = _tracks[_last].gain;
        _voices[_active].VolumeDb = -80;
        _voices[_active].Play();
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
            if (_pending != RequestedSection) { _pending = RequestedSection; _pendingSeconds = 0; }
            _pendingSeconds += (float)delta;
            bool entering = _last < 0 || (_pending != _section && _pendingSeconds >= 2 && _fade >= 1);
            if (entering)
            {
                _section = _pending;
                _order.Clear();
                if (_last < 0 || _tracks.Count > 1) Next(true);
            }
            else if (!_voices[_active].Playing ||
                (_fade >= 1 && _voices[_active].GetPlaybackPosition() >= _tracks[_last].stream.GetLength() - CrossfadeSeconds))
                Next(false);
        }
        _fade = Math.Min(1, _fade + (float)delta / CrossfadeSeconds);
        _voices[_active].VolumeDb = BaseDb + _gain[_active] + Mathf.LinearToDb(Math.Max(.0001f, _playGain * _fade));
        _voices[1 - _active].VolumeDb = BaseDb + _gain[1 - _active] + Mathf.LinearToDb(Math.Max(.0001f, _playGain * (1 - _fade)));
        if (_fade >= 1) _voices[1 - _active].Stop();
    }
}
