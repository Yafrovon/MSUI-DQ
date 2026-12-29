using Arpg.Client.World;
using Godot;

namespace Fps.Client.Enemies;

/// <summary>DEC-095 / PRES-05. The kennel's own DarkHound (display 8180), its source skin and clips, raised as an
/// apparition. Presentation only: the projectile or the cast that carries it owns every hit and every clock.</summary>
public partial class SpectralHound : Node3D
{
    public const int KennelDisplay = 8180;
    private static Shader? _shader;
    private readonly List<ShaderMaterial> _skins = new();
    private float _age, _rise, _fade;
    private float _dying = -1f;

    internal static void ClearCache() => _shader = null;

    public static SpectralHound? Raise(CreatureVisual visuals, Color tint, float scale, float riseSeconds, string clip, float clipSpeed = 1f, float stream = 0f)
    {
        if (!visuals.Has(KennelDisplay)) return null;
        _shader ??= GD.Load<Shader>("res://shaders/spectral.gdshader");
        var hound = new SpectralHound { _rise = Math.Max(.02f, riseSeconds) };
        Node3D model = visuals.Instantiate(KennelDisplay);
        hound.AddChild(model);
        model.Scale = Vector3.One * visuals.Scale(KennelDisplay) * scale;
        model.RotateY(Mathf.Pi / 2f); // the baked front is +X; a mover looks along -Z.
        foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(model))
        {
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var skin = new ShaderMaterial { Shader = _shader };
                skin.SetShaderParameter("tint", tint);
                skin.SetShaderParameter("stream", stream);
                if (mesh.GetActiveMaterial(i) is BaseMaterial3D { AlbedoTexture: { } texture }) skin.SetShaderParameter("skin", texture);
                skin.SetShaderParameter("form", 0f);
                mesh.SetSurfaceOverrideMaterial(i, skin);
                hound._skins.Add(skin);
            }
        }
        CreatureVisual.Play(model, clip, loop: clip is "Run" or "Stand", clipSpeed, restart: true);
        return hound;
    }

    public void Act(string clip, float speed = 1f) => CreatureVisual.Play(GetChild<Node3D>(0), clip, loop: false, speed, restart: true);

    /// <summary>Burn away in place. It leaves whatever carried it.</summary>
    public void Dissolve(Node3D root, float seconds)
    {
        if (_dying >= 0f) return;
        _dying = 0f;
        _fade = Math.Max(.02f, seconds);
        if (GetParent() is { } parent && parent != root) Reparent(root);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        float form = Mathf.SmoothStep(0f, 1f, Math.Min(1f, _age / _rise));
        if (_dying >= 0f)
        {
            _dying += (float)delta;
            if (_dying >= _fade) { QueueFree(); return; }
            form *= 1f - _dying / _fade;
        }
        foreach (ShaderMaterial skin in _skins) { skin.SetShaderParameter("form", form); skin.SetShaderParameter("clock", _age); }
    }
}
