using System.Text.Json;
using Godot;
namespace Fps.Client;

/// <summary>
/// --title-qa (HUD-08, DEC-103). Boots by the player's own path: title, options, voice, a mouse click on Enter, the
/// curtain, play, Escape. Clicks and keys go through the window's input queue; nothing calls the buttons directly.
/// </summary>
public partial class FpsGame
{
    private sealed class TitleRun
    {
        public required string Root;
        public readonly Dictionary<string, bool> Checks = new();
        public readonly Dictionary<string, object?> Seen = new();
        public bool Restarted;
        public float Fov;
    }
    /// <summary>Restart and Return to title replace the scene, so the run outlives the node that began it.</summary>
    private static TitleRun? _titleRun;

    private async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task TitleShot(string name)
    {
        await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_titleRun!.Root, name + ".png"));
    }
    private BaseButton? TitleButton(string text) => _shell!.FindChildren("*", "BaseButton", true, false).OfType<BaseButton>()
        .FirstOrDefault(b => !b.IsQueuedForDeletion() && (b is Button t && t.Text.StartsWith(text, StringComparison.Ordinal) || b.Name == text));
    /// <summary>The last frame awaited after a click may find this scene already replaced.</summary>
    private async Task TitleClick(string text, bool leaves = false)
    {
        BaseButton button = TitleButton(text) ?? throw new InvalidDataException("no button: " + text);
        // A pushed event is in window pixels; a stretched canvas (CycleResolution) needs the final transform.
        Vector2 at = GetViewport().GetFinalTransform() * button.GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Frames(2);
        void Send(bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at, ButtonMask = down ? MouseButtonMask.Left : 0 });
        Send(true); await Frames(2); Send(false); if (!leaves) await Frames(2);
    }
    private async Task TitleKey(Key key) { foreach (bool down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); await Frames(2); } }

    private async void StartTitleQa()
    {
        var run = _titleRun = new TitleRun { Root = QaRoot("title-qa") };
        var checks = run.Checks; var seen = run.Seen; string root = run.Root;
        double Difference(string a, string b)
        {
            using Image x = Image.LoadFromFile(Path.Combine(root, a + ".png")), y = Image.LoadFromFile(Path.Combine(root, b + ".png"));
            double sum = 0; int n = 0;
            for (int j = 0; j < x.GetHeight(); j += 9) for (int i = 0; i < x.GetWidth(); i += 9) { Color p = x.GetPixel(i, j), q = y.GetPixel(i, j); sum += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B); n++; }
            return sum / n;
        }
        try
        {
            checks["worldNotLoadedAtTitle"] = _region is null && _body is null;
            checks["loginScene"] = _shell!.Scene is { EmitterCount: > 20 };
            await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
            await TitleShot("title");
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
            await TitleShot("title-later");
            double motion = Difference("title", "title-later");
            seen["titleMotion"] = motion; checks["sceneMoves"] = motion > .002;
            seen["musicSeconds"] = _audio?.MusicPosition;
            checks["loginTheme"] = _audio is { MusicPlaying: true, CurrentTrack: "audio/vanilla/ui/login", MusicPosition: > 0 };

            string before = VoiceKey;
            await TitleClick("RaceNext"); checks["raceChanges"] = VoiceKey != before && _shell.Page == "main";
            await TitleClick(VoiceKey.EndsWith("-male") ? "Male" : "Female"); await TitleShot("title-voice");
            checks["voiceChanges"] = VoiceKey.Split('-')[1] != before.Split('-')[1];
            await TitleClick("Options"); await TitleShot("title-options"); checks["options"] = _shell.Page == "options" && _shell.Scene is not null;
            float fov = FieldOfView; await TitleClick("Field of view"); checks["optionBeforeWorld"] = FieldOfView != fov;
            run.Fov = FieldOfView;
            await TitleKey(Key.Escape); checks["escapeFromOptions"] = _shell.Page == "main";
            await TitleKey(Key.Escape); checks["escapeAtTitleDoesNothing"] = _shell.Page == "main";

            await TitleClick("Blackrock Depths");
            checks["curtain"] = _shell.Page == "loading" || HasStarted;
            for (int i = 0; i < 3000 && !HasStarted; i++)
            {
                if (_curtain is { Progress: >= 1 } && !File.Exists(Path.Combine(root, "curtain.png"))) GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root, "curtain.png"));
                await Frames(1);
            }
            seen["titleMs"] = TitleMs; seen["enterMs"] = EnterMs;
            seen["resolution"] = GetViewport().GetVisibleRect().Size.ToString();
        }
        catch (Exception ex) { GD.PrintErr(ex); checks["exception"] = false; FinishTitleQa(); }
    }

    /// <summary>In the world by the title's button. ResumePlay has just handed over.</summary>
    private async void ContinueTitleQa()
    {
        TitleRun run = _titleRun!; var checks = run.Checks;
        try
        {
            checks["entered"] = HasStarted && !GetTree().Paused && _shell!.Page == "" && _shell.Scene is null && _body is not null && _stage is not null;
            checks["optionCarriedIn"] = Mathf.IsEqualApprox(_body!.Camera.Fov, run.Fov); run.Seen["fov"] = _body.Camera.Fov;
            checks["mouseCaptured"] = Input.MouseMode == Input.MouseModeEnum.Captured;
            float stood = _body.GlobalPosition.Y; run.Seen["enemies"] = _enemies.Count(e => !e.Dead);
            await Frames(30); await TitleShot("in-game");
            checks["standing"] = Math.Abs(stood - _body.GlobalPosition.Y) < 1 && _vitals.Health == 100;
            checks["dungeonMusic"] = _audio is { MusicPlaying: true } && _audio.CurrentTrack != "audio/vanilla/ui/login";
            await TitleKey(Key.Escape); await TitleShot("pause"); checks["escapePauses"] = _shell!.Page == "pause" && GetTree().Paused;
            await TitleClick("Options"); await TitleShot("pause-options"); checks["pauseOptions"] = _shell.Page == "options" && _shell.Scene is null;
            await TitleClick("Back"); checks["backToPause"] = _shell.Page == "pause";
            run.Restarted = true;
            await TitleClick("Restart episode", leaves: true);
        }
        catch (Exception ex) { GD.PrintErr(ex); checks["exception"] = false; FinishTitleQa(); }
    }

    /// <summary>The restarted scene went straight in; leave it for the title and look at that once more.</summary>
    private async void LeaveRestartedRun()
    {
        TitleRun run = _titleRun!;
        try
        {
            run.Checks["restartGoesStraightIn"] = HasStarted && _shell!.Page == "" && TitleMs == 0 && _run!.Kills == 0;
            run.Seen["restartMs"] = EnterMs;
            await Frames(10); await TitleKey(Key.Escape);
            await TitleClick("Return to title", leaves: true);
        }
        catch (Exception ex) { GD.PrintErr(ex); run.Checks["exception"] = false; FinishTitleQa(); }
    }

    private async void FinishTitleQa()
    {
        TitleRun run = _titleRun!;
        if (!run.Checks.ContainsKey("exception"))
        {
            run.Checks["returnsToTitle"] = !HasStarted && _region is null && _shell is { Page: "main", Scene: not null } && Input.MouseMode == Input.MouseModeEnum.Visible && !GetTree().Paused;
            await ToSignal(GetTree().CreateTimer(1.5), SceneTreeTimer.SignalName.Timeout);
            run.Checks["themeAgain"] = _audio is { MusicPlaying: true, CurrentTrack: "audio/vanilla/ui/login" };
            await TitleShot("title-again");
        }
        bool pass = run.Checks.Values.All(v => v);
        File.WriteAllText(Path.Combine(run.Root, "results.json"), JsonSerializer.Serialize(new { pass, checks = run.Checks, seen = run.Seen, build = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId, inputSource = "injected window input", profile = "isolated QA" }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[title-qa] {(pass ? "PASS" : "FAIL " + string.Join(", ", run.Checks.Where(c => !c.Value).Select(c => c.Key)))} {run.Root}");
        GetTree().Quit(pass ? 0 : 1);
    }
}
