using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // DEC-090. Exercise real streams and campaign coordinates without driving gameplay.
    private async void StartMusicQa()
    {
        var root = QaRoot("music-qa");
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, "ActionMusic");
        bool playing = true;
        var music = new Audio.ActionSoundtrack();
        AddChild(music);
        music.Initialize(Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..")), () => playing);
        var voices = music.GetChildren().OfType<AudioStreamPlayer>().ToArray();
        var checks = new List<object>();
        bool pass = voices.Length == 2 && voices.All(v => v.Bus == "ActionMusic");
        void Check(string room, int frames, string title, int count)
        {
            var w = _episode!.Rooms.Single(r => r.Id == room).Waypoint;
            music.RequestedSection = MusicSectionAt(_coords!.FromWorld(w[0], w[1], w[2]));
            for (int i = 0; i < frames; i++) music._Process(1.0 / 60);
            int audible = voices.Count(v => v.Playing && !v.StreamPaused && v.VolumeDb > -70);
            bool ok = music.CurrentTitle == title && audible == count;
            pass &= ok;
            checks.Add(new { room, frames, playing, music.RequestedSection, music.CurrentTitle, audible, ok });
        }
        Check("entrance-hall", 200, "Cellblock Overdrive", 1);
        Check("angerforge-court", 60, "Cellblock Overdrive", 1);
        Check("ring-arena", 60, "Cellblock Overdrive", 1);
        Check("angerforge-court", 155, "Piston Choir", 2);
        Check("angerforge-court", 200, "Piston Choir", 1);
        playing = false;
        Check("dagran-court", 180, "Piston Choir", 0);
        playing = true;
        Check("dagran-court", 320, "Crown of Cinders", 1);
        Check("entrance-hall", 320, "Cellblock Overdrive", 1);
        music.SetProcess(false);
        foreach (var voice in voices) voice.Stop();
        music.QueueFree();
        await ToSignal(GetTree().CreateTimer(.3), SceneTreeTimer.SignalName.Timeout);
        File.WriteAllText(Path.Combine(root, "results.json"), JsonSerializer.Serialize(new {
            pass, build = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId, seed = _run!.Seed,
            profile = "none", inputSource = "room waypoints and simulated 60 Hz music frames", checks
        }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[music-qa] {(pass ? "PASS" : "FAIL")} {root}");
        GetTree().Quit(pass ? 0 : 1);
    }
}
