using Godot;

namespace Fps.Client.Hud;

/// <summary>A small fixed crosshair with a ≤ 100 ms hit tick and a full-screen red damage flash
/// (FPS-LAW HUD-05). No hit-marker X, no damage numbers.</summary>
public partial class Crosshair : Control
{
    private double _hitUntil, _headUntil;
    public void HeadshotConfirm(){_headUntil=Time.GetTicksMsec()/1000.0+.3;HitConfirm();}
    private double _damageUntil;
    private Vector2 _center;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void HitConfirm() => _hitUntil = Time.GetTicksMsec() / 1000.0 + 0.1;

    /// <summary>Direction is the world-space vector from the player toward the attacker.</summary>
    public void Damaged(Vector3 fromDirection, Basis cameraBasis)
    {
        _damageUntil = Time.GetTicksMsec() / 1000.0 + 0.3;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        Vector2 size = GetViewportRect().Size;
        _center = size * 0.5f;
        double now = Time.GetTicksMsec() / 1000.0;
        float flash = (float)Math.Clamp((_damageUntil - now) / 0.3, 0, 1);
        if (flash > 0) DrawRect(new Rect2(Vector2.Zero, size), new Color(.95f, .015f, .005f, .38f * flash));
        float gap = now < _headUntil ? 9f : now < _hitUntil ? 7f : 4f;
        float len = 6f;
        var color = now < _headUntil ? new Color(1f,.35f,.1f) : now < _hitUntil ? new Color(1f, 0.9f, 0.5f) : new Color(1f, 1f, 1f, 0.9f);
        DrawLine(_center + new Vector2(-gap - len, 0), _center + new Vector2(-gap, 0), color, 2f);
        DrawLine(_center + new Vector2(gap, 0), _center + new Vector2(gap + len, 0), color, 2f);
        DrawLine(_center + new Vector2(0, -gap - len), _center + new Vector2(0, -gap), color, 2f);
        DrawLine(_center + new Vector2(0, gap), _center + new Vector2(0, gap + len), color, 2f);

    }
}
