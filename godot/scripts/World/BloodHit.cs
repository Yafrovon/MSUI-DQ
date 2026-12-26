using Godot;
namespace Fps.Client.World;
/// <summary>DEC-076 / WEAP-11: bounded directional sprays of the source BloodSpurt texture.</summary>
public partial class BloodHit:Node3D
{
    private readonly List<(Sprite3D sprite, Vector3 velocity)> _drops = [];
    private readonly Texture2D _texture;
    private readonly Vector3 _direction;
    private readonly bool _physical;
    private float _age;
    public BloodHit(Texture2D texture, Vector3 direction, bool physical)
    { _texture=texture; _direction=direction; _physical=physical; }
    public override void _Ready()
    {
        for(int i=0;i<(_physical?7:2);i++)
        {
            var sprite=new Sprite3D { Texture=_texture, Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,
                Shaded=false, PixelSize=_physical?.025f:.018f, NoDepthTest=false };
            AddChild(sprite);
            Vector3 scatter=new(GD.Randf()-.5f,GD.Randf()*.9f,GD.Randf()-.5f);
            _drops.Add((sprite,-_direction*.8f+scatter*(i==0?.3f:2.4f)));
        }
    }
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        float life=_physical?.65f:.3f, t=Math.Min(1,_age/life);
        foreach(var (sprite,velocity) in _drops)
        {
            sprite.Position=velocity*_age+Vector3.Down*(_age*_age*1.4f);
            sprite.Scale=Vector3.One*(.65f+t*.9f);
            sprite.Modulate=new Color(1,1,1,1-t*t);
        }
        if(t>=1)QueueFree();
    }
}
