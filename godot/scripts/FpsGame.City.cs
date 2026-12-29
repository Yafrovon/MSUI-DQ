using Arpg.Client.World;
using Godot;

namespace Fps.Client;

/// <summary>DEC-109: Stormwind under the Scourge. The necropolis, the burning roofs and the plague in the streets, all set out behind the curtain.</summary>
public partial class FpsGame
{
    private const int NecropolisDisplay = 6678, CrystalDisplay = 6679;
    private const float DressingYards = 170;
    private Node3D? _necropolis;
    private readonly List<(Node3D Node, Vector3 At)> _dressing = [];
    private float _dressingClock;

    private void DressCity()
    {
        if (_chapter?.Sky != "scourge-storm" || _spellVisuals is null || _gameObjects is null) return;
        var root = new Node3D { Name = "Scourge" }; AddChild(root);
        Rect2 area = PlayArea(_chapter);
        var random = new RandomNumberGenerator { Seed = 1031 };
        _necropolis = _gameObjects.Instantiate(NecropolisDisplay);
        VanillaWorldMaterials.Apply(_necropolis);
        root.AddChild(_necropolis);
        // Over the canals, half again its source size: it has to read from the far gate, through the smoke.
        _necropolis.Scale = Vector3.One * 1.5f;
        _necropolis.GlobalPosition = At(-8635, 728, 232);
        _zoneSky!.StormCentre = _necropolis.GlobalPosition;
        _zoneSky.Thunder = () => { if (HasStarted || _filming) FilmSound("thunder_clap"); };

        Vector3[] stood = _stage!.SpawnPlaces().ToArray();
        // Roofs burn, streets fester: one look down from the sky for each cell of the city says which it is.
        int roofs = 0, streets = 0;
        for (float x = area.Position.X + 20; x < area.End.X - 20; x += 27)
            for (float z = area.Position.Y + 20; z < area.End.Y - 20; z += 27)
            {
                var at = new Vector3(x + random.RandfRange(-11, 11), 0, z + random.RandfRange(-11, 11));
                if (_zone!.Ground(at with { Y = 240 }) is not { } top) continue;
                // The navigation is not joined up yet; where the citizens stood says how high the street is here.
                Vector3 street = stood.MinBy(s => new Vector2(s.X - at.X, s.Z - at.Z).LengthSquared());
                float over = top - street.Y, aside = new Vector2(street.X - at.X, street.Z - at.Z).Length();
                float pick = random.Randf();
                string? effect = over is > 6 and < 34 && aside < 26 ? pick < .34f ? "city-fire" : pick < .44f ? "city-smoke" : null
                    : over < 2.5f && aside < 14 ? pick < .16f ? "plague-puffs" : pick < .22f ? "city-fire-small" : null : null;
                if (effect is null || _spellVisuals.World(effect) is not { } node) continue;
                root.AddChild(node);
                node.GlobalPosition = at with { Y = top };
                node.Rotation = new Vector3(0, random.RandfRange(0, Mathf.Tau), 0);
                _dressing.Add((node, node.GlobalPosition));
                if (over > 6) roofs++; else streets++;
            }
        // The roofs the opening looks across.
        foreach (var (x, y) in new[] { (-8812f, 596f), (-8788f, 618f), (-8806f, 632f), (-8762f, 606f) })
        {
            if (_zone!.Ground(At(x, y, 240)) is not { } roof || _spellVisuals.World("city-fire") is not { } blaze) continue;
            root.AddChild(blaze); blaze.GlobalPosition = At(x, y, 0) with { Y = roof }; _dressing.Add((blaze, blaze.GlobalPosition)); roofs++;
        }
        _audio?.PrepareCues([(int)Kit("thunder_clap"), (int)Kit("bell_alliance")]);
        TickDressing(1);
        GD.Print($"[city] necropolis up; {roofs} roofs burning, {streets} streets festering");
    }

    /// <summary>Only what the storm fog lets the player see is alive.</summary>
    private void TickDressing(float dt)
    {
        if (_dressing.Count == 0 || (_dressingClock -= dt) > 0) return;
        _dressingClock = .4f;
        Vector3 eye = GetViewport().GetCamera3D()?.GlobalPosition ?? _body!.GlobalPosition;
        foreach (var (node, at) in _dressing)
        {
            bool near = at.DistanceSquaredTo(eye) < DressingYards * DressingYards;
            if (node.Visible == near && (node.ProcessMode == ProcessModeEnum.Disabled) != near) continue;
            node.Visible = near; node.ProcessMode = near ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        }
    }

    // ── the name of the place, as the client writes it ───────────────────────

    /// <summary>ZoneTextFrame: the zone's name across the upper middle of the screen, then its line, then gone.</summary>
    private void ShowChapterCard()
    {
        if (_chapter is null || _ui?.Font("friz") is not { } font || _statusBar is null) return;
        var card = new Control { Name = "ChapterCard", MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0) };
        card.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _statusBar.GetParent().AddChild(card);
        Vector2 s = GetViewport().GetVisibleRect().Size;
        void Line(string text, float y, float size, Color color)
        {
            var l = new Label { Text = text, Position = new Vector2(s.X * .1f, s.Y * y), Size = new Vector2(s.X * .8f, s.Y * size * 1.4f), HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", (int)(s.Y * size)); l.AddThemeColorOverride("font_color", color);
            l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .9f)); l.AddThemeConstantOverride("outline_size", (int)(s.Y * size * .14f));
            card.AddChild(l);
        }
        Line(_chapter.Name, .165f, .076f, new Color(1, .82f, 0));
        Line(_chapter.Tagline, .275f, .030f, new Color(.96f, .92f, .82f));
        Tween show = card.CreateTween();
        show.TweenInterval(.3); show.TweenProperty(card, "modulate:a", 1f, .6); show.TweenInterval(3.6); show.TweenProperty(card, "modulate:a", 0f, 1.4); show.TweenCallback(Callable.From(card.QueueFree));
    }

    /// <summary>The first steps into a chapter: its film if it has one, then its name.</summary>
    private void OpenChapterPlay()
    {
        if (_chapter is null || _board is null) return;
        if (_freshChapter && _chapter.Intro is { } film) PlayFilm(film, ShowChapterCard);
        else ShowChapterCard();
        _freshChapter = false;
    }
    private bool _freshChapter;
}
