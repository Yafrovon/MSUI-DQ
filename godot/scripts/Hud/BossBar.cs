using Godot;

namespace Fps.Client.Hud;

/// <summary>The boss bar (FPS-LAW HUD-06): top-centre, a UI-StatusBar fill in the dark-iron dialog border with the
/// boss's name (no portrait ring, DEC-040); appears on wake, greys while the boss is invulnerable, leaves on death.
/// Trash never gets one.</summary>
public partial class BossBar : Control
{
    private readonly UiArt _art;
    private TextureRect _fill = null!;
    private Label _name = null!;
    private float _fillWidth;
    private Func<(string name, float fraction, bool invulnerable, bool alive)>? _source;

    private readonly int _row;
    public BossBar(UiArt art, int row = 0) { _art = art; _row = row; }

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.TopWide);
        MouseFilter = MouseFilterEnum.Ignore;
        Vector2 viewport = GetViewportRect().Size;
        float width = MathF.Round(viewport.X * 0.34f);
        float height = MathF.Round(viewport.Y * 0.05f);
        var frame = new Control { Position = new Vector2((viewport.X - width) * 0.5f, viewport.Y * 0.06f + _row * height * 1.5f), Size = new Vector2(width, height), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(frame);
        var back = new TextureRect { Texture = _art.Texture("status-bar"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Modulate = new Color(0.25f, 0.1f, 0.1f), MouseFilter = MouseFilterEnum.Ignore };
        back.SetAnchorsPreset(LayoutPreset.FullRect);
        frame.AddChild(back);
        _fillWidth = width - 8;
        _fill = new TextureRect { Texture = _art.Texture("status-bar"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Position = new Vector2(4, 4), Size = new Vector2(_fillWidth, height - 8), Modulate = new Color(0.95f, 0.15f, 0.1f), MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(_fill);
        var border = new Arpg.Client.FrameXmlPanel { Border = _art.Texture("dialog-border"), MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(0.75f, 0.55f, 0.45f) };
        border.SetAnchorsPreset(LayoutPreset.FullRect);
        border.OffsetLeft = -10; border.OffsetRight = 10; border.OffsetTop = -10; border.OffsetBottom = 10;
        frame.AddChild(border);
        _name = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _name.SetAnchorsPreset(LayoutPreset.FullRect);
        if (_art.Font("friz") is { } friz) _name.AddThemeFontOverride("font", friz);
        _name.AddThemeFontSizeOverride("font_size", (int)(height * 0.55f));
        _name.AddThemeColorOverride("font_color", new Color(1f, 0.85f, 0.5f));
        _name.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.9f));
        _name.AddThemeConstantOverride("shadow_offset_x", 2);
        _name.AddThemeConstantOverride("shadow_offset_y", 2);
        frame.AddChild(_name);
        Visible = false;
    }

    public void Show(Func<(string name, float fraction, bool invulnerable, bool alive)> source)
    {
        _source = source;
        Visible = true;
    }

    public new void Hide()
    {
        _source = null;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if (_source is null) return;
        var (name, fraction, invulnerable, alive) = _source();
        _name.Text = name;
        _fill.Size = new Vector2(_fillWidth * Mathf.Clamp(fraction, 0f, 1f), _fill.Size.Y);
        _fill.Modulate = invulnerable ? new Color(0.5f, 0.5f, 0.55f) : new Color(0.95f, 0.15f, 0.1f);
        if (!alive) Hide();
    }
}
