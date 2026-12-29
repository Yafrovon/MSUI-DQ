// Borrowed from SuperUI-ARPG: godot/scripts/ClassicLoadingCurtain.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
// Local edits: no game title over the art; the fill is a sprite, so Advance can redraw it while the world loads on the main thread.
using Godot;
namespace Arpg.Client;
/// <summary>MSUIClient build-5875 4:3 loading canvas and two-layer bar, independent of world readiness.</summary>
public partial class ClassicLoadingCurtain : Control
{
    public Texture2D? Art { get; init; }
    public Texture2D? Border { get; init; }
    public Texture2D? Fill { get; init; }
    public double Progress { get; private set; }
    private readonly Sprite2D _fill = new() { Centered = false, Name = "Fill" };
    private readonly Control _frame = new() { MouseFilter = MouseFilterEnum.Ignore };

    private Rect2 Box(float x, float y, float w, float h)
    {
        float height = Math.Min(Size.Y, Size.X * .75f), width = height * 4 / 3;
        Vector2 origin = (Size - new Vector2(width, height)) * .5f;
        return new Rect2(origin + new Vector2(x * width, y * height), new Vector2(w * width, h * height));
    }
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ProcessMode = ProcessModeEnum.Always;
        _fill.Texture = Fill; AddChild(_fill);
        _frame.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(_frame);
        _frame.Draw += () => { if (Border is not null) _frame.DrawTextureRect(Border, Box(.2f, .9f, .6f, .05f), false); };
        Resized += Lay; Lay();
    }
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        if (Art is not null) DrawTextureRect(Art, Box(0, 0, 1, 1), false);
    }
    private void Lay()
    {
        QueueRedraw(); _frame.QueueRedraw();
        if (Fill is null) return;
        Rect2 bar = Box(.2375f, .9125f, .525f, .025f);
        _fill.Position = bar.Position;
        // A Node2D's transform reaches the renderer at once; a redraw would wait for the next idle frame.
        _fill.Scale = new Vector2(bar.Size.X * (float)Progress / Fill.GetWidth(), bar.Size.Y / Fill.GetHeight());
        _fill.Visible = Progress > 0;
    }
    /// <summary>Set the bar (0 to 1) and draw one frame now, from inside a blocking load.</summary>
    public void Advance(double progress)
    {
        Progress = Math.Clamp(progress, 0, 1); Lay();
        RenderingServer.ForceDraw();
    }
}
