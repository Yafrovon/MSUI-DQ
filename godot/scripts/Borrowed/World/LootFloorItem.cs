// Borrowed from SuperUI-ARPG: godot/scripts/World/LootFloorItem.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
namespace Arpg.Client.World;

/// <summary>A brief toss and settle of the original client floor representation.</summary>
public partial class LootFloorItem : Node3D
{
    public int Seed;
    private float _age;
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        float t=Math.Clamp(_age/.42f,0,1),angle=(Seed%17)*Mathf.Tau/17;
        float bounce=_age<.42f?4*t*(1-t)*.7f:_age<.58f?Mathf.Sin((_age-.42f)/.16f*Mathf.Pi)*.09f:0;
        Position=new Vector3(Mathf.Cos(angle)*(1-t)*.35f,bounce,Mathf.Sin(angle)*(1-t)*.35f);
        Rotation=new Vector3(0,(1-t)*.65f,0);
        if(_age>=.58f){Position=Vector3.Zero;Rotation=Vector3.Zero;SetProcess(false);}
    }
}
