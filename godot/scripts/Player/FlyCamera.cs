using Godot;

namespace Fps.Client;

/// <summary>M0 free-fly camera for standing in the baked world. Raw relative mouse deltas,
/// no smoothing (MOVE-05 already applies to this camera); WASD flies, shift is fast. The Quake
/// body replaces it at M1; this class stays as the QA/debug camera.</summary>
public partial class FlyCamera : Camera3D
{
    public float Sensitivity { get; set; } = 0.0025f; // radians per count
    public float Speed { get; set; } = 12f;
    public float FastSpeed { get; set; } = 40f;
    public float Yaw { get; private set; }
    public float Pitch { get; private set; }

    public override void _Ready() => ApplyRotation();

    public void Place(Vector3 position, float yaw)
    {
        Position = position;
        Yaw = yaw;
        Pitch = 0f;
        ApplyRotation();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseMotion motion when Input.MouseMode == Input.MouseModeEnum.Captured:
                Yaw -= motion.Relative.X * Sensitivity;
                Pitch = Mathf.Clamp(Pitch - motion.Relative.Y * Sensitivity, Mathf.DegToRad(-89f), Mathf.DegToRad(89f));
                ApplyRotation();
                break;
        }
    }

    public override void _Process(double delta)
    {
        var wish = Vector3.Zero;
        if (Input.IsPhysicalKeyPressed(Key.W)) wish -= Transform.Basis.Z;
        if (Input.IsPhysicalKeyPressed(Key.S)) wish += Transform.Basis.Z;
        if (Input.IsPhysicalKeyPressed(Key.A)) wish -= Transform.Basis.X;
        if (Input.IsPhysicalKeyPressed(Key.D)) wish += Transform.Basis.X;
        if (Input.IsPhysicalKeyPressed(Key.Space)) wish += Vector3.Up;
        if (Input.IsPhysicalKeyPressed(Key.Ctrl)) wish -= Vector3.Up;
        if (wish.LengthSquared() > 0f)
        {
            float speed = Input.IsPhysicalKeyPressed(Key.Shift) ? FastSpeed : Speed;
            Position += wish.Normalized() * speed * (float)delta;
        }
    }

    private void ApplyRotation()
    {
        Basis = Basis.Identity.Rotated(Vector3.Up, Yaw).Rotated(Basis.Identity.Rotated(Vector3.Up, Yaw).X, Pitch);
    }
}
