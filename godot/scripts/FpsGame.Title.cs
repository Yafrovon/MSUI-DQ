using Arpg.Client;
using Fps.Client.Hud;
using Godot;
namespace Fps.Client;

/// <summary>
/// DEC-103, HUD-08: the game opens on the 1.12 login scene. The world loads when the player enters it, behind its own
/// loading screen, so the title is up at once and a second world will need no second front door.
/// </summary>
public partial class FpsGame
{
    /// <summary>Set by Restart episode: the reloaded scene goes straight back in.</summary>
    private static bool _enterAtOnce;
    private bool _titleQa, _entering;
    private ClassicLoadingCurtain? _curtain;
    /// <summary>Milliseconds from process start to the first title frame, and for the world behind the curtain.</summary>
    public double TitleMs { get; private set; }
    public double EnterMs { get; private set; }

    private ulong _enterStarted;
    private void LoadStep(double progress)
    {
        if (_curtain is null) return;
        GD.Print($"[title] load {progress * 100:F0}% at {Time.GetTicksMsec() - _enterStarted} ms");
        _curtain.Advance(progress);
    }

    private async void OpenTitle(string worldPath)
    {
        _worldPath = worldPath;
        string packs = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(worldPath)!, "..", "..", "packs", "fps-ui"));
        string? error = "not built";
        if (!Directory.Exists(packs) || (_ui = UiArt.Open(packs, out error)) is null)
        {
            Fail($"UI pack unavailable ({error}): {packs}\nBuild it: tools/compile-data.ps1");
            if (_titleQa) GetTree().Quit(1);
            return;
        }
        Input.MouseMode = Input.MouseModeEnum.Visible;
        OpenShell();
        bool again = _enterAtOnce; _enterAtOnce = false;
        if (again) { OpenAudio(); EnterWorld(); return; }
        _shell!.Show("main");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        TitleMs = Time.GetTicksMsec();
        // Decoding every voice takes a moment; the scene is already on screen while it happens.
        OpenAudio();
        _audio?.SetContext(true, "", true);
        GD.Print($"[title] on screen after {TitleMs:F0} ms, sound after {Time.GetTicksMsec()} ms");
        if (_flowQa) RunFlowQa();
        else if (_titleQa && _titleRun is null) StartTitleQa();
        else if (_titleQa) FinishTitleQa();
    }

    public async void EnterWorld()
    {
        if (_entering || HasStarted) return;
        _entering = true;
        _enterStarted = Time.GetTicksMsec();
        _audio?.Cue("enter-world");
        _curtain = _shell!.ShowLoading();
        // Nobody sees the world until it is whole, so do not draw it either: each step redraws the curtain alone.
        GetViewport().Disable3D = true;
        // Two frames: one lays the curtain out, one draws it.
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        try
        {
            if (!File.Exists(_worldPath)) throw new FileNotFoundException("The world is not built. Run tools/compile-data.ps1.", _worldPath);
            LoadWorld(_worldPath!);
        }
        catch (Exception ex)
        {
            Fail($"World load failed: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            _curtain = null; _entering = false; GetViewport().Disable3D = false;
            _shell!.Notice = $"{_chapter?.Name ?? "Blackrock Depths"} could not be loaded. " + ex.Message;
            _shell.Show("main");
            return;
        }
        // Staging was deferred. Hold the game still until it has run and the first frames are drawn under the curtain.
        CallDeferred(nameof(HoldBehindCurtain));
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        LoadStep(1);
        GetViewport().Disable3D = false;
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _curtain = null;
        EnterMs = Time.GetTicksMsec() - _enterStarted;
        GD.Print($"[title] in the world after {EnterMs:F0} ms");
        ResumePlay();
        OpenChapterPlay();
        if (_titleQa && !_flowQa) { if (_titleRun!.Restarted) LeaveRestartedRun(); else ContinueTitleQa(); }
    }
    private void HoldBehindCurtain() => GetTree().Paused = true;

    public void RestartEpisode() { if (_save is { } save && _chapter is not null) { OpenChapter(save.Replay(_chapter.Id)); return; } _enterAtOnce = true; ReturnToTitle(); }
    public void ReturnToTitle() { GetTree().Paused = false; GetTree().ReloadCurrentScene(); }
}
