using Arpg.Client;
using Godot;
namespace Fps.Client.Hud;

/// <summary>
/// The title screen (HUD-08, DEC-103): the client's login scene with its own camera, lights and fire, the logo where
/// AccountLogin puts it, and glue buttons over the steps. Options open over the same scene.
/// </summary>
public partial class FpsShell
{
    public const string GameName = "AZEROTH FPS";
    /// <summary>One line under the buttons when something went wrong on the way in.</summary>
    public string Notice { get; set; } = "";
    public ClassicGlueScene? Scene => _scene;
    private ClassicGlueScene? _scene;
    private bool _watching;
    /// <summary>The title shows the chapters already reached instead of the main choices.</summary>
    private bool _choosing;
    private static readonly Color Gold = new(1, .82f, 0), Pale = new(.93f, .86f, .72f);

    private static string RaceName(string race) => race switch
    { "nightelf" => "Night Elf", "scourge" => "Undead", _ => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(race) };

    private void DropScene() { _scene?.QueueFree(); _scene = null; }

    private void OpenScene()
    {
        if (!_watching)
        {
            _watching = true;
            // Everything here is laid out from the window's size, so a resized window is laid out again.
            GetViewport().SizeChanged += () => { if (Page is "main" or "options" && !_game.HasStarted) CallDeferred(nameof(Show), Page); };
        }
        if (_scene is not null || !ClassicGlueScene.Available(_art.Pack)) return;
        _scene = new ClassicGlueScene { Pack = _art.Pack, Name = "LoginScene" };
        _scene.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_scene); MoveChild(_scene, 0);
        // The scene comes up out of black, as the client's does.
        var veil = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        veil.SetAnchorsPreset(Control.LayoutPreset.FullRect); _scene.AddChild(veil);
        Tween rise = veil.CreateTween(); rise.TweenProperty(veil, "modulate:a", 0f, 1.1); rise.TweenCallback(Callable.From(veil.QueueFree));
    }

    public ClassicLoadingCurtain ShowLoading()
    {
        Close(); Page = "loading"; Notice = "";
        var curtain = new ClassicLoadingCurtain { Art = _art.Texture(_game.LoadingArt), Border = _art.Texture("loading-border"), Fill = _art.Texture("loading-fill") };
        curtain.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root = curtain; AddChild(curtain);
        return curtain;
    }

    private void ShowTitle()
    {
        OpenScene();
        Vector2 size = GetViewport().GetVisibleRect().Size; float u = size.Y / 1080;
        var root = new Control { Name = "Title", MouseFilter = Control.MouseFilterEnum.Stop }; _root = root;
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(root);

        Label Line(string text, Vector2 at, Vector2 box, int pixels, Color color)
        {
            var l = new Label { Text = text, Position = at, Size = box, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", _art.Font("friz")); l.AddThemeFontSizeOverride("font_size", Math.Max(1, (int)(pixels * u)));
            l.AddThemeColorOverride("font_color", color); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .85f));
            l.AddThemeConstantOverride("outline_size", Math.Max(2, (int)(pixels * u * .16f)));
            root.AddChild(l); return l;
        }
        Button Glue(string text, Vector2 at, Vector2 box, int pixels, Action click)
        {
            var b = new Button { Text = text, Position = at, Size = box, FocusMode = Control.FocusModeEnum.All };
            foreach (var (state, role) in new[] { ("normal", "glue-button-up"), ("hover", "glue-button-up"), ("pressed", "glue-button-down"), ("hover_pressed", "glue-button-down") })
                b.AddThemeStyleboxOverride(state, new StyleBoxTexture { Texture = _art.Texture(role), RegionRect = new Rect2(0, 0, 148, 48),
                    TextureMarginLeft = 18, TextureMarginRight = 18, TextureMarginTop = 16, TextureMarginBottom = 16 });
            b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            b.AddThemeFontOverride("font", _art.Font("friz")); b.AddThemeFontSizeOverride("font_size", (int)(pixels * u));
            foreach (string c in new[] { "font_color", "font_focus_color", "font_pressed_color" }) b.AddThemeColorOverride(c, Gold);
            b.AddThemeColorOverride("font_hover_color", Colors.White); b.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
            // GluePanelButtonHighlightTexture: added over the face, for the mouse and for the keyboard's choice alike.
            var glow = new TextureRect { Texture = _art.Texture("glue-button-highlight") is { } sheet ? new AtlasTexture { Atlas = sheet, Region = new Rect2(0, 0, 160, 44) } : null,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = box, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
            b.AddChild(glow);
            void Light() => glow.Visible = b.IsHovered() || b.HasFocus();
            b.MouseEntered += Light; b.MouseExited += Light; b.FocusEntered += Light; b.FocusExited += Light;
            b.Pressed += () => { _game.ShellClick(); click(); };
            root.AddChild(b); return b;
        }
        void Arrow(string side, Vector2 at, float edge, string name, Action click)
        {
            var a = new TextureButton { TextureNormal = _art.Texture($"glue-{side}-up"), TexturePressed = _art.Texture($"glue-{side}-down"), IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.Scale,
                Position = at, Size = Vector2.One * edge, FocusMode = Control.FocusModeEnum.All, Name = name };
            a.MouseEntered += () => a.Modulate = new Color(1.25f, 1.25f, 1.25f); a.MouseExited += () => a.Modulate = Colors.White;
            a.Pressed += () => { _game.ShellClick(); click(); };
            root.AddChild(a);
        }

        // AccountLogin.xml: the logo is 256 x 128 of a 768-high screen, three in and seven down.
        float glue = size.Y / 768;
        root.AddChild(new TextureRect { Texture = _art.Texture("wow-logo"), Position = new Vector2(3, 7) * glue, Size = new Vector2(256, 128) * glue, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore });

        float middle = size.X / 2;
        Line(GameName, new Vector2(middle - 600 * u, 560 * u), new Vector2(1200, 90) * u, 66, Gold);
        Vector2 box;
        var save = _game.Campaign is null ? null : _game.ReadSave();
        var rows = new List<(string Text, Action Click)>();
        if (_choosing && save is not null)
        {
            foreach (var chapter in _game.Campaign!.Chapters.Where(c => save.Unlocked(c.Id))) rows.Add((chapter.Name, () => _game.ReplayChapter(chapter.Id)));
            rows.Add(("Back", () => { _choosing = false; Show("main"); }));
        }
        else
        {
            if (save is { Finished: false }) rows.Add(($"Continue: {_game.Campaign!.Find(save.Chapter)!.Name}", _game.ContinueCampaign));
            if (_game.Campaign is not null) rows.Add((save is null ? "Begin: Alliance" : "New campaign: Alliance", _game.BeginCampaign));
            if (save is not null && save.Entries.Count > 1) rows.Add(("Chapters", () => { _choosing = true; Show("main"); }));
            rows.Add(("Blackrock Depths", _game.EnterWorld));
            rows.Add(("Options", () => Show("options")));
            rows.Add(("Quit", () => GetTree().Quit()));
        }
        float pitch = Math.Min(70, 250f / Math.Max(1, rows.Count - 1)), top = 985 - 62 - pitch * (rows.Count - 1);
        box = new Vector2(430, 62) * u;
        Button first = null!;
        for (int i = 0; i < rows.Count; i++) { var b = Glue(rows[i].Text, new Vector2(middle - box.X / 2, (top + i * pitch) * u), box, 24, rows[i].Click); if (i == 0) first = b; }
        first.CallDeferred(Control.MethodName.GrabFocus);
        Line(Notice.Length > 0 ? Notice : "WASD  ·  Mouse  ·  1–9 weapons  ·  E use  ·  Space jump  ·  F9 back to your checkpoint",
            new Vector2(middle - 700 * u, 1000 * u), new Vector2(1400, 40) * u, 20, Notice.Length > 0 ? new Color(1, .35f, .25f) : Pale);

        // Whose voice you have. Cosmetic (DEC-051), and it answers when you choose it.
        string[] voice = _game.VoiceKey.Split('-');
        Vector2 card = new(56 * u, 850 * u);
        void Race(int step) { int i = Array.IndexOf(_races, voice[0]); _game.SelectVoice(_races[(i + step + _races.Length) % _races.Length], voice[1]); Show("main"); }
        root.AddChild(new TextureRect { Texture = _art.RacePortrait(_game.VoiceKey), Position = card, Size = new Vector2(112, 112) * u, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore });
        Arrow("left", card + new Vector2(122, -2) * u, 52 * u, "RaceBack", () => Race(-1));
        Line(RaceName(voice[0]), card + new Vector2(172, 2) * u, new Vector2(150, 44) * u, 26, Gold);
        Arrow("right", card + new Vector2(320, -2) * u, 52 * u, "RaceNext", () => Race(1));
        Glue(voice[1] == "male" ? "Male" : "Female", card + new Vector2(150, 52) * u, new Vector2(194, 58) * u, 22,
            () => { _game.SelectVoice(voice[0], voice[1] == "male" ? "female" : "male"); Show("main"); });
    }
}
