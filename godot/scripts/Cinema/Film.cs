using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Godot;

namespace Fps.Client.Cinema;

/// <summary>
/// DEC-109. A short film played in the live world with its own models: one clock drives timed shots, actor cues, letterbox and
/// captions, and any key ends it. The pattern (cue queue, eased camera per window, crowd in depth) follows SuperUI-War's
/// Northshire scene; the code is new. MOVE-04 keeps control with the player during play; a film runs only between chapters.
/// </summary>
public partial class Film : Node3D
{
    private sealed record Shot(double From, double To, Vector3 EyeA, Vector3 LookA, Vector3 EyeB, Vector3 LookB, float FovA, float FovB, bool Linear);
    private sealed record Line(double From, double To, string Who, string Words);
    private sealed class Cue(double at, Action run) { public readonly double At = at; public readonly Action Run = run; public bool Done; }
    public sealed class Actor
    {
        public required Node3D Root; public required Node3D Model; public int Display;
        internal readonly List<(double From, double To, Vector3 A, Vector3 B)> Path = [];
        internal string Moving = "Run", Resting = "Stand"; internal float Pace = 1; internal bool Walking, Down;
    }

    private readonly List<Shot> _shots = []; private readonly List<Line> _lines = []; private readonly List<Cue> _cues = []; private readonly List<Actor> _actors = [];
    private readonly CreatureVisual _creatures; private readonly Font _font; private readonly RandomNumberGenerator _random = new() { Seed = 5 };
    private Camera3D _camera = null!; private CanvasLayer _layer = null!; private ColorRect _top = null!, _bottom = null!, _black = null!; private Label _who = null!, _words = null!, _skip = null!;
    private double _t; private double _shakeUntil; private float _shake; private bool _over; private float _leaving;
    public double Length { get; private set; }
    public Action? Finished { get; set; }
    public Func<Vector3, float?>? Ground { get; set; }
    /// <summary>Where the film gives the camera back: the player's eye, for a scene that runs straight into play.</summary>
    public Camera3D? HandTo { get; set; }
    public double Clock => _t;
    public Camera3D Camera => _camera;

    public Film(CreatureVisual creatures, Font font) { _creatures = creatures; _font = font; Name = "Film"; ProcessMode = ProcessModeEnum.Always; }

    // ── the script ───────────────────────────────────────────────────────────
    public void Cut(double from, double to, Vector3 eyeA, Vector3 lookA, Vector3 eyeB, Vector3 lookB, float fovA = 50, float fovB = 0, bool linear = false)
    { _shots.Add(new(from, to, eyeA, lookA, eyeB, lookB, fovA, fovB <= 0 ? fovA : fovB, linear)); Length = Math.Max(Length, to); }
    public void Say(double from, double to, string who, string words) => _lines.Add(new(from, to, who, words));
    public void On(double at, Action run) => _cues.Add(new(at, run));
    public void Shake(double at, double seconds, float yards) => On(at, () => { _shakeUntil = _t + seconds; _shake = yards; });

    public Actor Cast(int display, Vector3 at, float yaw, string rest = "Stand", float scale = 1, int entry = 0, int equipment = 0)
    {
        var root = new Node3D(); AddChild(root);
        Node3D model = _creatures.Instantiate(display);
        if (entry != 0) _creatures.Equip(model, new EnemyRow { Entry = entry, SourceEquipmentId = equipment == 0 ? null : equipment, DisplayIds = [display] });
        model.Scale = Vector3.One * _creatures.Scale(display) * scale;
        model.Basis = new Basis(Vector3.Up, Mathf.Pi / 2) * model.Basis; // the source faces +X; an actor faces −Z
        root.AddChild(model); VanillaWorldMaterials.Apply(model);
        root.Position = Snap(at); root.Rotation = new Vector3(0, yaw, 0);
        var actor = new Actor { Root = root, Model = model, Display = display, Resting = rest };
        _actors.Add(actor); CreatureVisual.Play(model, rest, true, _random.RandfRange(.9f, 1.1f));
        foreach (var player in PackGltf.FindNodes<AnimationPlayer>(model)) if (player.CurrentAnimation != "") player.Seek(_random.Randf() * player.CurrentAnimationLength, true);
        return actor;
    }
    private Vector3 Snap(Vector3 p) => Ground?.Invoke(p) is { } y ? p with { Y = y } : p;
    public void Walk(Actor a, double from, double to, Vector3 b, string clip = "Run", float pace = 1) { Vector3 start = a.Path.Count > 0 ? a.Path[^1].B : a.Root.Position; a.Path.Add((from, to, start, b)); a.Moving = clip; a.Pace = pace; }
    public void Act(double at, Actor a, string clip, bool loop = false, float speed = 1) => On(at, () => { if (!a.Down) CreatureVisual.Play(a.Model, clip, loop, speed, restart: true); });
    public void Fall(double at, Actor a) => On(at, () => { a.Down = true; CreatureVisual.Play(a.Model, "Death", false, 1, restart: true); });
    public void Face(double at, Actor a, Vector3 toward) => On(at, () => Turn(a, toward));
    private static void Turn(Actor a, Vector3 toward) { Vector3 d = (toward - a.Root.GlobalPosition) with { Y = 0 }; if (d.LengthSquared() > .01f) a.Root.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0); }

    // ── the projector ────────────────────────────────────────────────────────
    public override void _Ready()
    {
        _camera = new Camera3D { Name = "FilmCamera", Near = .08f, Far = 1200, Fov = 50 }; AddChild(_camera); _camera.MakeCurrent();
        _layer = new CanvasLayer { Layer = 80 }; AddChild(_layer);
        ColorRect Bar() { var r = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore }; _layer.AddChild(r); return r; }
        _black = Bar(); _top = Bar(); _bottom = Bar();
        Label Text(Color color, float outline) { var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore }; l.AddThemeFontOverride("font", _font); l.AddThemeColorOverride("font_color", color); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .9f)); l.AddThemeConstantOverride("outline_size", (int)outline); _layer.AddChild(l); return l; }
        _who = Text(new Color(1, .82f, 0), 5); _words = Text(new Color(.95f, .92f, .84f), 5); _skip = Text(new Color(.8f, .76f, .66f, .75f), 3);
        _skip.Text = "Any key skips";
        Layout(); Frame(0);
    }
    private void Layout()
    {
        Vector2 s = GetViewport().GetVisibleRect().Size; float bar = Math.Max(0, (s.Y - s.X / 2.35f) / 2);
        // The bars slide in, and out again as the film hands the picture over.
        float show = Mathf.SmoothStep(0, 1, Math.Clamp((float)_t / .7f, 0, 1)) * (1 - Mathf.SmoothStep(0, 1, Math.Clamp(((float)_t - (float)Length + .9f) / .9f, 0, HandTo is null ? 0 : 1)));
        _black.Size = s; _top.Size = new Vector2(s.X, bar * show); _bottom.Size = new Vector2(s.X, bar * show); _bottom.Position = new Vector2(0, s.Y - bar * show);
        int px = (int)(s.Y * .030f);
        _who.AddThemeFontSizeOverride("font_size", (int)(px * .82f)); _words.AddThemeFontSizeOverride("font_size", px); _skip.AddThemeFontSizeOverride("font_size", (int)(px * .55f));
        _words.Size = new Vector2(s.X * .74f, px * 2.6f); _words.Position = new Vector2(s.X * .13f, s.Y - Math.Max(bar, px * 2.8f) + px * .15f);
        _who.Size = new Vector2(s.X * .74f, px * 1.2f); _who.Position = _words.Position - new Vector2(0, px * 1.15f);
        _skip.Size = new Vector2(px * 9, px); _skip.Position = new Vector2(s.X - px * 9.4f, px * .5f);
    }

    public override void _Process(double delta)
    {
        if (_over) return;
        // A slow frame must not swallow a scene.
        _t += Math.Min(delta, 1 / 12.0);
        foreach (var cue in _cues) if (!cue.Done && cue.At <= _t) { cue.Done = true; cue.Run(); }
        foreach (var a in _actors) Step(a);
        Frame(_t); Layout();
        if (_t >= Length) End();
    }
    private void Step(Actor a)
    {
        if (a.Down) return;
        bool moving = false;
        foreach (var (from, to, p, q) in a.Path)
        {
            if (_t < from) break;
            float k = (float)Math.Clamp((_t - from) / Math.Max(.01, to - from), 0, 1);
            a.Root.GlobalPosition = Snap(p.Lerp(q, k)); if (_t < to) { moving = true; Turn(a, q); }
        }
        if (moving == a.Walking) return;
        a.Walking = moving; CreatureVisual.Play(a.Model, moving ? a.Moving : a.Resting, true, moving ? a.Pace : 1);
    }
    private void Frame(double t)
    {
        Shot? s = _shots.LastOrDefault(x => t >= x.From) ?? _shots.FirstOrDefault(); if (s is null) return;
        float k = (float)Math.Clamp((t - s.From) / (s.To - s.From), 0, 1); if (!s.Linear) k = k * k * (3 - 2 * k);
        Vector3 eye = s.EyeA.Lerp(s.EyeB, k), look = s.LookA.Lerp(s.LookB, k); float fov = Mathf.Lerp(s.FovA, s.FovB, k);
        if (HandTo is { } hand && s == _shots[^1])
        {
            // The last shot lands in the player's own eye, at its own lens.
            eye = s.EyeA.Lerp(hand.GlobalPosition, k); look = s.LookA.Lerp(hand.GlobalPosition - hand.GlobalBasis.Z * 30, k); fov = Mathf.Lerp(s.FovA, hand.Fov, k);
        }
        if (t < _shakeUntil) { float f = _shake * (float)Math.Min(1, (_shakeUntil - t) * 2); eye += new Vector3(_random.Randf() - .5f, _random.Randf() - .5f, _random.Randf() - .5f) * f; }
        _camera.GlobalPosition = eye; if (eye.DistanceSquaredTo(look) > .001f) _camera.LookAt(look, Vector3.Up); _camera.Fov = fov;
        float cut = (float)(t - s.From), dark = Math.Max(Math.Clamp(1 - (float)t / .8f, 0, 1), s.From > 0 ? Math.Clamp(1 - cut / .10f, 0, 1) * .55f : 0);
        if (HandTo is null) dark = Math.Max(dark, Math.Clamp(((float)t - (float)Length + 1.2f) / 1.2f, 0, 1));
        _black.Color = new Color(0, 0, 0, dark);
        Line? line = _lines.LastOrDefault(l => t >= l.From && t < l.To);
        float alpha = line is null ? 0 : (float)Math.Min(Math.Clamp((t - line.From) / .25, 0, 1), Math.Clamp((line.To - t) / .3, 0, 1));
        _who.Text = line?.Who ?? ""; _words.Text = line?.Words ?? ""; _who.Modulate = _words.Modulate = new Color(1, 1, 1, alpha);
        _skip.Modulate = new Color(1, 1, 1, (float)Math.Clamp(Math.Min(t - 1.2, 6 - t), 0, 1));
    }

    public override void _Input(InputEvent e)
    {
        if (_over || _t < .8) return;
        if (e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }) { GetViewport().SetInputAsHandled(); GD.Print($"[film] skipped at {_t:F1} s"); End(); }
    }
    public void End() { if (_over) return; _over = true; HandTo?.MakeCurrent(); Finished?.Invoke(); QueueFree(); }
}
