// Borrowed from SuperUI-ARPG: godot/scripts/World/LootBeacon.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
namespace Arpg.Client.World;
public partial class LootBeacon : Node3D
{
    public Color Tint=Colors.Orange;
    public bool Selected;
    public Vector3 FloorNormal=Vector3.Up;
    private ShaderMaterial _beam=null!,_ground=null!;
    private MeshInstance3D _shaft=null!;
    private float _age;
    public float Age=>_age;
    public override void _Ready()
    {
        _beam=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/loot_light.gdshader")};
        _ground=(ShaderMaterial)_beam.Duplicate();_ground.SetShaderParameter("ground",true);
        foreach(var mat in new[]{_beam,_ground})mat.SetShaderParameter("tint",Tint);
        _shaft=new MeshInstance3D{Mesh=new QuadMesh{Size=new Vector2(1.5f,10)},Position=Vector3.Up*5,MaterialOverride=_beam,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};AddChild(_shaft);
        var glow=new MeshInstance3D{Mesh=new PlaneMesh{Size=new Vector2(3.2f,3.2f)},Position=Vector3.Up*.12f,MaterialOverride=_ground,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        glow.Basis=new Basis(new Quaternion(Vector3.Up,FloorNormal));AddChild(glow);
    }
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        if(GetViewport().GetCamera3D() is {} camera){var d=camera.GlobalPosition-GlobalPosition;_shaft.Rotation=new Vector3(0,Mathf.Atan2(d.X,d.Z),0);}
        _beam.SetShaderParameter("age",_age);_ground.SetShaderParameter("age",_age);
        _beam.SetShaderParameter("focus",Selected?1f:0f);_ground.SetShaderParameter("focus",Selected?1f:0f);
    }
}
