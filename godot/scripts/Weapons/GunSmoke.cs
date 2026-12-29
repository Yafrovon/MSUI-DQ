using Godot;
namespace Fps.Client.Weapons;

/// <summary>DEC-076: source SmokeToon01 alpha artwork, short rising wisps at the actual barrel.</summary>
public partial class GunSmoke : Node3D
{
    private readonly Texture2D _texture;
    private float _age;
    public GunSmoke(Texture2D texture) => _texture=texture;
    public override void _Ready()
    {
        for(int i=0;i<4;i++) AddChild(new Sprite3D { Texture=_texture, Shaded=false,
            Billboard=BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize=.007f, NoDepthTest=false });
    }
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        for(int i=0;i<GetChildCount();i++)
        {
            var puff=GetChild<Sprite3D>(i); float t=Math.Max(0,_age-i*.055f);
            puff.Position=new Vector3(MathF.Sin(i*2.1f+t*3)*t*.045f,t*.38f,-t*.22f);
            puff.Scale=Vector3.One*(.35f+t*1.1f);
            puff.Modulate=new Color(1,1,1,Math.Min(1,t/.14f)*Math.Max(0,1-t/.85f)*.6f);
            puff.Visible=_age>=i*.055f;
        }
        if(_age>=1.05f)QueueFree();
    }
}
