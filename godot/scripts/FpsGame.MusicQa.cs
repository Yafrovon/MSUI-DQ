using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // DEC-090. Exercise real streams and campaign coordinates without driving gameplay.
    private async void StartMusicQa()
    {
        var root = QaRoot("music-qa");
        OpenAudio();
        bool callsDecoded = _audio != null && PrepareBattleCalls();
        string repo = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), ".."));
        bool playing = true;
        var music = new Audio.ActionSoundtrack();
        AddChild(music);
        music.Initialize(repo, () => playing, root); // Keep QA independent of the player's local playlist.
        var voices = music.GetChildren().OfType<AudioStreamPlayer>().ToArray();
        var checks = new List<object>();
        bool pass = callsDecoded && voices.Length == 2 && voices.All(v => v.Bus == "ActionMusic");
        void Check(string room, int frames, string title, int count)
        {
            var w = _episode!.Rooms.Single(r => r.Id == room).Waypoint;
            music.RequestedSection = MusicSectionAt(_coords!.FromWorld(w[0], w[1], w[2]));
            for (int i = 0; i < frames; i++) music._Process(1.0 / 60);
            int audible = voices.Count(v => v.Playing && !v.StreamPaused && v.VolumeDb > -70);
            bool ok = !music.PlayingLocal && music.CurrentTitle == title && audible == count;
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
        // Use an owner-supplied stream under fixture names. Nothing is copied to the player's folder.
        byte[] sample = File.ReadAllBytes(Path.Combine(repo, "data", "audio", "frag-pulse.mp3"));
        pass &= !music.AddLocalTrack("11 invalid.mp3", sample) && !music.AddLocalTrack("010 wrong.mp3", sample)
            && !music.AddLocalTrack("01 bad.txt", sample);
        string[] areas = ["northshire", "elwynn", "westfall", "deadmines", "stormwind", "prison", "foundry", "throne"];
        for (int i = 0; i < areas.Length; i++) pass &= music.AddLocalTrack($"{i + 1:00} take.MP3", sample);
        void Local(string area, bool fighting, bool boss, int frames, string expected, string title)
        {
            music.RequestedSection = area;
            music.Fighting = fighting;
            music.Boss = boss;
            for (int i = 0; i < frames; i++) music._Process(1.0 / 60);
            bool ok = music.PlayingLocal && music.CurrentSection == expected && music.CurrentTitle == title &&
                voices.Any(v => v.Playing && !v.StreamPaused && v.VolumeDb > -70);
            pass &= ok;
            checks.Add(new { area, fighting, boss, frames, expected, title, music.CurrentSection, music.CurrentTitle, ok });
        }
        for (int i = 0; i < areas.Length; i++)
            Local(areas[i], false, false, 330, areas[i], $"{i + 1:00} take");
        Local("northshire", true, true, 340, "northshire", "01 take");
        pass &= music.AddLocalTrack("09-fight.mp3", sample) && music.AddLocalTrack("10_boss.mp3", sample);
        Local("northshire", true, false, 120, "northshire", "01 take");
        Local("northshire", true, false, 260, "combat", "09-fight");
        Local("northshire", false, false, 360, "combat", "09-fight");
        Local("northshire", false, false, 500, "northshire", "01 take");
        Local("northshire", true, true, 200, "boss", "10_boss");
        Local("northshire", false, false, 350, "northshire", "01 take");
        pass &= music.AddLocalTrack("09@foundry anvil.mp3", sample)
             && music.AddLocalTrack("10@hogger chase.mp3", sample)
             && !music.AddLocalTrack("10@ invalid.mp3", sample);
        Local("foundry", false, false, 350, "foundry", "07 take");
        Local("foundry", true, false, 400, "combat@foundry", "09@foundry anvil");
        music.Encounter = "hogger";
        Local("elwynn", false, true, 200, "boss@hogger", "10@hogger chase");
        music.Encounter = "gerstahn";
        Local("prison", false, true, 220, "boss", "10_boss");
        music.SetProcess(false);
        foreach (var voice in voices) voice.Stop();
        music.QueueFree();
        await ToSignal(GetTree().CreateTimer(.3), SceneTreeTimer.SignalName.Timeout);
        File.WriteAllText(Path.Combine(root, "results.json"), JsonSerializer.Serialize(new {
            pass, callsDecoded, castEntries = _cast.Count, build = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId, seed = _run!.Seed,
            profile = "none", inputSource = "room waypoints and simulated 60 Hz music frames", checks
        }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[music-qa] {(pass ? "PASS" : "FAIL")} {root}");
        GetTree().Quit(pass ? 0 : 1);
    }
}
