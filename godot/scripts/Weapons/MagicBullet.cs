using Fps.Core.Weapons;
using Godot;
using static System.MathF;

namespace Fps.Client.Weapons;

/// <summary>
/// DEC-101, PRES-05. The Workshop's magical bullet for the player's guns, after its Slug, Ironbolt, Scattershot
/// and Starforge. The rig decides what is hit and when; this only draws. A round leaves through a rune circle,
/// carries a tracer and a halo, rings every body it passes and ends in the manner of its own gun.
/// </summary>
public partial class MagicBullet : Node3D
{
    private enum Kind { Streak, Glow, Circle, Fire, Crescent }
    private const int MostAlive = 90;
    private static readonly Dictionary<Kind, Mesh> Shapes = new();
    private static readonly Dictionary<int, Mesh> Arcs = new();
    private static Shader? _shader, _relief;
    private static int _alive;
    /// <summary>The source SmokeToon01 card, darkened for soot.</summary>
    public static Texture2D? Smoke { get; set; }

    private sealed record Piece(Node3D Node, ShaderMaterial? Surface, float Start, float Seconds, Action<Node3D, float>? Move);
    private readonly List<Piece> _pieces = new();
    private readonly Random _random = new(unchecked(++_serial * 7919));
    private static int _serial;
    private OmniLight3D? _light;
    private float _age, _life = .3f, _lightEnergy;
    private bool _round;
    private Node3D? _follow;
    private Transform3D _held = Transform3D.Identity;
    private Vector3 _left;
    private Vector3 _from, _to;
    private float _speed;
    private Action? _arrive;

    internal static void Prepare()
    {
        _shader ??= GD.Load<Shader>("res://shaders/bullet.gdshader");
        _relief ??= GD.Load<Shader>("res://shaders/relief.gdshader");
        foreach (Kind kind in new[] { Kind.Streak, Kind.Glow, Kind.Circle, Kind.Fire }) Shape(kind);
    }

    internal static void ClearCache() { Shapes.Clear(); Arcs.Clear(); _shader = _relief = null; Smoke = null; _alive = 0; }

    // ── what the rig asks for ───────────────────────────────────────────────

    /// <summary>The round leaves: a circle opens at the barrel and a flash fills it.</summary>
    public static void Muzzle(Node3D root, ShotLook look, Color tint, Vector3 at, Vector3 dir)
    {
        if (look == ShotLook.None || New(root, at, .26f) is not { } fx) return;
        if (look == ShotLook.Quarrel) { fx.Glow(dir * .3f, tint, .3f, 0, .1f); fx.Light(tint, 2, 4); fx.Step(0); return; } // a string, not a charge
        float size = look == ShotLook.Starforge ? .62f : look == ShotLook.Scatter ? .5f : .38f;
        fx.Circle(dir * .25f, dir, tint, size * .5f, size, 0, .24f);
        if (look is ShotLook.Starforge or ShotLook.Seeker) fx.Circle(dir * .7f, dir, tint, size * .3f, size * .66f, .03f, .22f);
        fx.Glow(dir * .1f, tint, size * 1.1f, 0, .1f);
        fx.Light(tint, 5, 6);
        fx.Step(0);
    }

    /// <summary>An instant shot has already hit. Its round still crosses the room fast enough to follow.</summary>
    public static void Dart(Node3D root, ShotLook look, Color tint, Vector3 from, Vector3 to, float speed, float delay = 0, Action? arrive = null)
    {
        float reach = from.DistanceTo(to);
        if (look == ShotLook.None || reach < .05f || New(root, from, reach / speed + delay + .02f) is not { } fx) { arrive?.Invoke(); return; }
        fx._from = from; fx._to = to; fx._speed = speed; fx._arrive = arrive; fx._age = -delay;
        fx.Visible = delay <= 0;
        fx.LookAtFromPosition(from, to, Abs((to - from).Normalized().Y) > .98f ? Vector3.Right : Vector3.Up);
        fx.Round(look, tint, Min(1, reach / 4));
        fx.Step(0);
        // The line it drew hangs for a moment after it.
        if (New(root, from, .34f + delay) is not { } line) return;
        line._age = -delay;
        line.LookAtFromPosition(from, to, Abs((to - from).Normalized().Y) > .98f ? Vector3.Right : Vector3.Up);
        line.Streak(Vector3.Zero, Vector3.Forward * reach, tint, look == ShotLook.Seeker ? .09f : .06f, 0, .3f);
        line.Step(0);
    }

    /// <summary>The round rides a simulated projectile until that lands.</summary>
    public static void Ride(Node3D projectile, ShotLook look, Color tint)
    {
        if (look == ShotLook.None || New(projectile, null, float.PositiveInfinity) is not { } fx) return;
        fx.Round(look, tint, 1);
        fx.Light(tint, look == ShotLook.Starforge ? 3.2f : 1.4f, look == ShotLook.Starforge ? 8 : 4);
        fx.Step(0);
    }

    /// <summary>It went through a body.</summary>
    public static void Punch(Node3D root, ShotLook look, Color tint, Vector3 at, Vector3 dir, float delay)
    {
        if (New(root, at, .42f + delay) is not { } fx) return;
        fx._age = -delay;
        bool light = look == ShotLook.Quarrel;
        if (!light) fx.Circle(-dir * .1f, dir, tint, .2f, .95f, 0, .3f);
        fx.Circle(dir * .35f, dir, tint, .12f, light ? .42f : .6f, .04f, .3f);
        fx.Glow(Vector3.Zero, tint, light ? .6f : 1.15f, 0, .13f);
        for (int i = 0; i < 6; i++) fx.Shard(dir * .25f, (dir * 1.4f + fx.Around(dir) * .55f) * fx.Next(.7f, 1.5f), tint, .055f, .012f * i, .26f);
        fx.Step(0);
    }

    /// <summary>It ended. Every gun leaves its own mark.</summary>
    public static void Burst(Node3D root, ShotLook look, Color tint, Vector3 at, Vector3 normal, float radius)
    {
        if (look == ShotLook.None) return;
        bool big = look == ShotLook.Starforge;
        float life = big ? 1.25f : look == ShotLook.Tracer ? .95f : .5f;
        if (New(root, at + normal * .06f, life) is not { } fx) return;
        fx.Land(look, tint, normal, radius, life);
        fx.Step(0);
    }

    private void Land(ShotLook look, Color tint, Vector3 normal, float radius, float life)
    {
        var fx = this;
        bool big = look == ShotLook.Starforge;
        switch (look)
        {
            case ShotLook.Scatter:
                fx.Glow(Vector3.Zero, tint, .62f, 0, .12f);
                for (int i = 0; i < 3; i++) fx.Shard(Vector3.Zero, (normal + fx.Around(normal) * .9f) * fx.Next(.35f, .8f), tint, .035f, 0, .22f);
                return;
            case ShotLook.Seeker:
                fx.Circle(normal * .04f, normal, tint, .25f, 1.35f, 0, .42f);
                fx.Circle(normal * .2f, normal, tint, .9f, .15f, .03f, .3f);
                fx.Glow(Vector3.Zero, tint, 1.7f, 0, .16f);
                for (int i = 0; i < 9; i++) fx.Shard(Vector3.Zero, (normal * .5f + fx.Around(normal)) * fx.Next(.7f, 1.5f), tint, .05f, .01f * (i % 3), .3f);
                fx.Light(tint, 5, 7);
                return;
            case ShotLook.Tracer or ShotLook.Starforge:
                float size = Max(1.2f, radius * (big ? .46f : .5f));
                fx.Glow(Vector3.Zero, tint, size * 1.7f, 0, .15f);
                fx.Fire(normal * size * .3f, tint, size * .35f, size, 0, big ? .5f : .34f);
                if (big) fx.Fire(normal * size * .55f, new Color("ffd27a"), size * .2f, size * .62f, .05f, .34f);
                fx.Circle(normal * .05f, normal, tint, radius * .2f, radius, 0, big ? .55f : .4f);
                for (int i = 0; i < (big ? 18 : 12); i++)
                    fx.Shard(Vector3.Zero, (normal * .75f + fx.Around(normal)).Normalized() * radius * fx.Next(.5f, 1.05f), i % 3 == 0 ? tint : new Color("ffe2ac"), big ? .13f : .09f, .01f * (i % 4), big ? .4f : .28f);
                for (int i = 0; i < (big ? 9 : 6); i++)
                    fx.Soot(normal * size * .4f, (normal * fx.Next(.5f, 1.4f) + fx.Around(normal) * .7f) * size * .8f, size * (big ? .85f : .75f), .05f + .03f * i, life - .1f - .03f * i);
                fx.Light(tint, big ? 14 : 8, radius * 2.6f);
                return;
            default:
                fx.Glow(Vector3.Zero, tint, .95f, 0, .14f);
                fx.Circle(normal * .04f, normal, tint, .1f, .6f, 0, .28f);
                for (int i = 0; i < 6; i++) fx.Shard(Vector3.Zero, (normal + fx.Around(normal) * .8f) * fx.Next(.5f, 1.1f), tint, .045f, 0, .24f);
                return;
        }
    }

    /// <summary>A cut through the air in front of the player, as wide and as far as it reaches.</summary>
    public static void Cut(Camera3D eye, Color tint, float degrees, float reach, float seconds, bool rising)
    {
        if (New(eye, null, seconds) is not { } fx) return;
        bool full = degrees >= 300;
        int span = full ? 330 : (int)Math.Clamp(degrees, 40f, 170f);
        if (!Arcs.TryGetValue(span, out var mesh)) Arcs[span] = mesh = Arc(span);
        // Low in the view and tipped up at the far edge, so the eye looks onto the flat of the cut and not along it.
        fx._held = new Transform3D(Basis.FromEuler(new Vector3(full ? .06f : rising ? .42f : .3f, 0, full ? 0 : rising ? -.34f : .2f)), Vector3.Down * (full ? .8f : .72f));
        var surface = Surface(Kind.Crescent, tint, fx.Next(0, 9));
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = surface, Scale = Vector3.One * reach * .62f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 3 };
        fx.AddChild(node);
        fx._pieces.Add(new Piece(node, surface, 0, seconds, null));
        fx.Step(0);
    }

    // ── the round ───────────────────────────────────────────────────────────

    private void Round(ShotLook look, Color tint, float tail)
    {
        float s = look switch { ShotLook.Starforge => 1.9f, ShotLook.Scatter => .4f, ShotLook.Gale => .62f, ShotLook.Ironbolt => .8f, _ => .85f };
        float always = float.PositiveInfinity;
        _round = true; _left = GlobalPosition;
        Streak(Vector3.Back * 3.4f * s * tail, Vector3.Forward * .3f * s, tint, .17f * s, 0, always);
        Streak(Vector3.Back * 1.6f * s * tail, Vector3.Forward * .3f * s, new Color(1, 1, 1), .06f * s, 0, always);
        Glow(Vector3.Zero, tint, .62f * s, 0, always);
        if (look == ShotLook.Scatter) return;
        if (look == ShotLook.Starforge) Fire(Vector3.Zero, tint, .24f, .24f, 0, always);
        // Two strands of light wind about the bore, so the round is seen to spin.
        int strands = look is ShotLook.Gale ? 3 : 2;
        for (int i = 0; i < strands; i++)
        {
            float phase = Tau * i / strands;
            Streak(Vector3.Back * 1.5f * s, Vector3.Zero, tint, .05f * s, 0, always, (node, t) =>
            {
                float a = phase + _age * 24f, r = .13f * s;
                node.Position = new Vector3(Cos(a) * r, Sin(a) * r, node.Position.Z);
                node.Rotation = new Vector3(-Sin(a) * .13f, Cos(a) * .13f, 0);
            });
        }
        if (look is ShotLook.Seeker or ShotLook.Starforge)
            Circle(Vector3.Back * .5f * s, Vector3.Forward, tint, .3f * s, .3f * s, 0, always);
    }

    // ── pieces ──────────────────────────────────────────────────────────────

    private void Streak(Vector3 tail, Vector3 head, Color tint, float width, float start, float seconds, Action<Node3D, float>? move = null)
    {
        Vector3 d = head - tail;
        float length = d.Length();
        if (length < .01f) return;
        var node = Add(Kind.Streak, tint, start, seconds, move);
        var dir = d / length;
        node.Transform = new Transform3D(Basis.LookingAt(-dir, Abs(dir.Y) > .98f ? Vector3.Right : Vector3.Up) * Basis.FromScale(new Vector3(width, width, length)), tail);
    }

    private void Shard(Vector3 from, Vector3 throwTo, Color tint, float width, float start, float seconds)
    {
        Vector3 dir = throwTo.Normalized();
        float length = throwTo.Length();
        var turn = Basis.LookingAt(-dir, Abs(dir.Y) > .98f ? Vector3.Right : Vector3.Up);
        var node = Add(Kind.Streak, tint, start, seconds, (n, t) =>
        {
            float gone = 1 - Pow(1 - t, 3);
            n.Transform = new Transform3D(turn * Basis.FromScale(new Vector3(width, width, Max(.02f, length * .5f * (1 - t * .6f)))), from + dir * length * gone * .6f + Vector3.Down * t * t * .35f);
        });
    }

    private void Glow(Vector3 at, Color tint, float size, float start, float seconds) =>
        Add(Kind.Glow, tint, start, seconds, null).Transform = new Transform3D(Basis.FromScale(Vector3.One * size), at);

    private void Circle(Vector3 at, Vector3 facing, Color tint, float from, float to, float start, float seconds)
    {
        var z = facing.LengthSquared() > .01f ? facing.Normalized() : Vector3.Up;
        var plane = Basis.LookingAt(z, Abs(z.Y) > .98f ? Vector3.Right : Vector3.Up);
        // DEC-102. Wrought, not printed: a rim with raised runes and an iris behind it turn against each other, leaning off square,
        // and the drawn circle stays only as the light they throw.
        float lean = Next(-1, 1) < 0 ? -1 : 1, turn = Next(0, 6);
        float Open(float t) => Mathf.Lerp(from, to, 1 - Pow(1 - t, 3));
        Relief(ConjurationMesh.Part.DialRim, tint, start, seconds, (n, t) => n.Transform = new Transform3D(
            plane * new Basis(Vector3.Up, lean * (.5f - .32f * t)) * new Basis(Vector3.Right, .3f) * new Basis(Vector3.Back, turn + _age * 2.6f) * Basis.FromScale(Vector3.One * Open(t)), at));
        Relief(ConjurationMesh.Part.DialCore, tint, start, seconds, (n, t) => n.Transform = new Transform3D(
            plane * new Basis(Vector3.Up, -lean * (.42f + .3f * t)) * new Basis(Vector3.Right, -.26f) * new Basis(Vector3.Back, turn - _age * 5.2f) * Basis.FromScale(Vector3.One * Open(t)), at + z * Open(t) * .32f));
        var light = Add(Kind.Circle, tint, start, seconds, (n, t) => n.Transform = new Transform3D(plane.Scaled(Vector3.One * Open(t) * 1.06f), at));
        ((ShaderMaterial)light.MaterialOverride).SetShaderParameter("gain", .22f);
    }

    private void Relief(ConjurationMesh.Part part, Color tint, float start, float seconds, Action<Node3D, float> move)
    {
        _relief ??= GD.Load<Shader>("res://shaders/relief.gdshader");
        var surface = new ShaderMaterial { Shader = _relief };
        surface.SetShaderParameter("tint", tint);
        surface.SetShaderParameter("near_fade", 0f);
        surface.SetShaderParameter("heat", 1.35f);
        surface.SetShaderParameter("action", 2);
        var node = new MeshInstance3D { Mesh = ConjurationMesh.Get(part), MaterialOverride = surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 1, Visible = start <= 0 };
        AddChild(node);
        _pieces.Add(new Piece(node, surface, start, seconds, (n, t) =>
        {
            move(n, t);
            surface.SetShaderParameter("opacity", Mathf.SmoothStep(0, 1, Min(1, .35f + t * 9)) * (1 - Mathf.SmoothStep(.5f, 1, t)));
        }));
    }

    private void Fire(Vector3 at, Color tint, float from, float to, float start, float seconds) =>
        Add(Kind.Fire, tint, start, seconds, (n, t) => n.Transform = new Transform3D(Basis.FromScale(Vector3.One * Mathf.Lerp(from, to, 1 - Pow(1 - t, 4))), at));

    private void Soot(Vector3 at, Vector3 drift, float size, float start, float seconds)
    {
        if (Smoke is null) return;
        var card = new Sprite3D { Texture = Smoke, Shaded = false, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = .016f, Visible = false };
        AddChild(card);
        float turn = Next(-1, 1);
        _pieces.Add(new Piece(card, null, start, seconds, (n, t) =>
        {
            n.Position = at + drift * (1 - Pow(1 - t, 2.4f)) + Vector3.Up * t * .5f;
            n.Scale = Vector3.One * size * (.45f + t * .9f);
            float hot = Max(0, 1 - t * 6);
            ((Sprite3D)n).Modulate = new Color(.1f + hot * .9f, .085f + hot * .38f, .08f + hot * .08f, .82f * Pow(1 - t, 1.3f));
            ((Sprite3D)n).FlipH = turn > 0;
        }));
    }

    private void Light(Color tint, float energy, float range)
    {
        _light = new OmniLight3D { LightColor = tint, LightEnergy = energy, OmniRange = range, ShadowEnabled = false };
        _lightEnergy = energy;
        AddChild(_light);
    }

    private MeshInstance3D Add(Kind kind, Color tint, float start, float seconds, Action<Node3D, float>? move)
    {
        var surface = Surface(kind, tint, Next(0, 9));
        var node = new MeshInstance3D { Mesh = Shape(kind), MaterialOverride = surface, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 2, Visible = start <= 0 };
        AddChild(node);
        _pieces.Add(new Piece(node, surface, start, seconds, move));
        return node;
    }

    private static ShaderMaterial Surface(Kind kind, Color tint, float seed)
    {
        _shader ??= GD.Load<Shader>("res://shaders/bullet.gdshader");
        var m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter("kind", (int)kind);
        m.SetShaderParameter("tint", tint);
        m.SetShaderParameter("seed", seed);
        return m;
    }

    private static Mesh Shape(Kind kind)
    {
        if (Shapes.TryGetValue(kind, out var mesh)) return mesh;
        if (kind == Kind.Fire) mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 20, Rings = 10 };
        else if (kind == Kind.Streak)
        {
            // Lies along +Z from tail to head.
            var s = new SurfaceTool();
            s.Begin(Mesh.PrimitiveType.Triangles);
            foreach (var (x, z) in new[] { (-1f, 0f), (1f, 0f), (1f, 1f), (-1f, 0f), (1f, 1f), (-1f, 1f) })
            { s.SetUV(new Vector2(x * .5f + .5f, z)); s.SetNormal(Vector3.Up); s.AddVertex(new Vector3(x, 0, z)); }
            mesh = s.Commit();
        }
        else mesh = new QuadMesh { Size = Vector2.One * 2 };
        return Shapes[kind] = mesh;
    }

    // A flat crescent ahead of the eye: UV.x runs from the right hand to the left, UV.y from the inside to the edge.
    private static Mesh Arc(int degrees)
    {
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 40;
        Vector3 Point(float u, float v)
        {
            float a = Mathf.DegToRad(degrees) * (.5f - u), thin = Sin(u * PI);
            float r = 1 - (1 - v) * (.1f + .42f * thin);
            return new Vector3(Sin(a) * r, .1f * Sin(u * 9) * (1 - v), -Cos(a) * r);
        }
        for (int i = 0; i < steps; i++)
        {
            float a = i / (float)steps, b = (i + 1f) / steps;
            foreach (var (u, v) in new[] { (a, 0f), (b, 0f), (b, 1f), (a, 0f), (b, 1f), (a, 1f) })
            { s.SetUV(new Vector2(u, v)); s.SetNormal(Vector3.Up); s.AddVertex(Point(u, v)); }
        }
        return s.Commit();
    }

    private Vector3 Around(Vector3 axis)
    {
        var v = new Vector3(Next(-1, 1), Next(-1, 1), Next(-1, 1));
        v -= axis * v.Dot(axis);
        return v.LengthSquared() > .01f ? v.Normalized() : Vector3.Right;
    }
    private float Next(float a, float b) => a + (b - a) * (float)_random.NextDouble();

    // ── time ────────────────────────────────────────────────────────────────

    private static MagicBullet? New(Node3D parent, Vector3? at, float life)
    {
        if (_alive >= MostAlive) return null; // a crowd of pellets may not cost the frame
        // Posed every frame, so the physics interpolation must leave it alone: it would stretch each new piece from the origin.
        var fx = new MagicBullet { _life = life, PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        if (at is null) { fx._follow = parent; fx.TopLevel = true; }
        parent.AddChild(fx);
        if (at is null) fx.GlobalTransform = parent.GlobalTransform;
        if (at is { } world) fx.GlobalPosition = world;
        return fx;
    }

    public override void _EnterTree() => _alive++;
    public override void _ExitTree() => _alive--;

    public override void _Process(double delta) => Step((float)delta);

    private void Step(float dt)
    {
        _age += dt;
        if (_age < 0) return;
        Visible = true;
        if (_speed > 0)
        {
            float gone = Min(1, _age * _speed / Max(.01f, _from.DistanceTo(_to)));
            GlobalPosition = _from.Lerp(_to, gone);
            if (gone >= 1) { var land = _arrive; _arrive = null; land?.Invoke(); QueueFree(); return; }
        }
        if (_age >= _life) { QueueFree(); return; }
        // It leaves an arm's length from the eye. Grow it over its first yards, or the whole screen is the round.
        if (_follow is not null) GlobalTransform = _follow.GetGlobalTransformInterpolated() * _held;
        if (_round) Scale = Vector3.One * Mathf.Clamp(.12f + GlobalPosition.DistanceTo(_left) / 7f, .12f, 1f);
        foreach (var piece in _pieces)
        {
            float t = float.IsInfinity(piece.Seconds) ? 0 : (_age - piece.Start) / piece.Seconds;
            piece.Node.Visible = t is >= 0 and < 1;
            if (!piece.Node.Visible) continue;
            piece.Move?.Invoke(piece.Node, t);
            piece.Surface?.SetShaderParameter("p", t);
            piece.Surface?.SetShaderParameter("clock", _age);
        }
        if (_light is not null && !float.IsInfinity(_life)) _light.LightEnergy = _lightEnergy * Exp(-_age * 11);
    }
}
