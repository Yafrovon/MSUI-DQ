// Source: MSUIClient/World/WaterFoamLaw.cs and LiquidRenderer.cs. DEC-112, PRES-01.
// Adapted to Godot Y-up and the FPS physics clock. No runtime dependency on the reference client.
using Godot;

namespace Arpg.Client.World;

public partial class FpsLiquidWorld
{
    private readonly ShaderMaterial?[] _surfaces = new ShaderMaterial?[2];
    private bool _foamEnabled;
    private float _time;
    private const int SelfSlots = 14, Slots = 24;
    private int _selfCursor, _otherCursor, _sent;
    private readonly Random _variation = new(112);
    private readonly Dictionary<int, Emitter> _emitters = [];
    private readonly List<int> _stale = [];
    private readonly Mark[] _pool = new Mark[Slots];
    private readonly Vector4[] _poses = new Vector4[Slots], _shapes = new Vector4[Slots];
    private readonly record struct Emitter(Vector3 Position, float Yaw, bool Wading, float Ready, float Seen);
    private readonly record struct Mark(Vector4 Pose, float Surface, float Born, float Life, float Size, float Growth, float Peak, bool Ring);
    public int Rings { get; private set; }
    public int Wakes { get; private set; }

    private static Texture2D? Mask(string root, string name)
    {
        string file = Path.Combine(root, name + ".png");
        if (!File.Exists(file)) return null;
        using var image = Image.LoadFromFile(file);
        return ImageTexture.CreateFromImage(image);
    }

    public void SetColors(Vector3 oceanNear, Vector3 oceanFar, Vector3 riverNear, Vector3 riverFar)
    {
        _surfaces[0]?.SetShaderParameter("near_color", riverNear);
        _surfaces[0]?.SetShaderParameter("far_color", riverFar);
        _surfaces[1]?.SetShaderParameter("near_color", oceanNear);
        _surfaces[1]?.SetShaderParameter("far_color", oceanFar);
    }

    public void BeginWakes(float dt) => _time += dt;

    public void Wade(int id, Vector3 position, float yaw, float height)
    {
        if (!_foamEnabled || WaterOver(position) is not float surface) return;
        float depth = surface - position.Y, gate = Math.Max(1, height * 2);
        if (depth <= 0 || depth >= gate) return;
        bool wading = depth > .4f * height;
        bool known = _emitters.TryGetValue(id, out var last);
        float dt = _time - last.Seen;
        Vector3 delta = (position - last.Position) with { Y = 0 };
        bool crossing = wading != last.Wading;
        float ready = last.Ready;
        if (crossing || _time >= ready)
        {
            float speed = known && dt > 0 && delta.LengthSquared() < 4 ? delta.Length() / dt : 0;
            bool ring = crossing || speed <= .5f;
            float size = Math.Clamp(height / 6f * (.9f + _variation.NextSingle() * .2f), 1f / 3, 5f / 3);
            float life = .6f + _variation.NextSingle() * .1f;
            float growth = 1 + _variation.NextSingle() * .5f, peak = 1;
            if (!ring) growth *= Math.Min(speed, 20) / 2.5f;
            else if (!crossing && Math.Abs(Mathf.AngleDifference(last.Yaw, yaw)) <= .35f * dt)
            {
                size *= .6f;
                peak *= .8f;
                growth *= .25f;
            }
            float attenuation = Math.Min(1, 1.5f - depth / gate);
            float heading = ring ? _variation.NextSingle() * Mathf.Tau : Mathf.Atan2(delta.Z, delta.X);
            int slot = id == 0 ? _selfCursor++ % SelfSlots : SelfSlots + _otherCursor++ % (Slots - SelfSlots);
            _pool[slot] = new(new(position.X, position.Z, Mathf.Sin(heading), Mathf.Cos(heading)), surface,
                _time, life * attenuation, size * attenuation, growth, peak * attenuation, ring);
            if (ring) Rings++; else Wakes++;
            ready = _time + (crossing ? 0 : ring ? .4f + _variation.NextSingle() * .05f
                : .625f * (.9f + _variation.NextSingle() * .2f) / Math.Min(speed, 20));
        }
        _emitters[id] = new(position, yaw, wading, ready, _time);
    }

    public void EndWakes()
    {
        if (!_foamEnabled) return;
        foreach (var (id, emitter) in _emitters)
            if (emitter.Seen != _time) _stale.Add(id);
        foreach (int id in _stale) _emitters.Remove(id);
        _stale.Clear();
        int count = 0;
        foreach (var mark in _pool)
        {
            float age = _time - mark.Born;
            if (age >= mark.Life) continue;
            float t = age / mark.Life;
            float alpha = mark.Peak * (t < .4f ? t / .4f : (1 - t) / .6f);
            _poses[count] = mark.Pose;
            _shapes[count++] = new(mark.Size + mark.Growth * age, alpha, mark.Ring ? 1 : 0, mark.Surface);
        }
        if (_sent == 0 && count == 0) return;
        foreach (var material in _surfaces)
        {
            if (material == null) continue;
            if (_sent != count) material.SetShaderParameter("foam_count", count);
            if (count == 0) continue;
            material.SetShaderParameter("foam_pose", _poses);
            material.SetShaderParameter("foam_shape", _shapes);
        }
        _sent = count;
    }
}
