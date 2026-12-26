// Source: SuperUI-ARPG/godot/scripts/World/LiquidWorld.cs; global-WMO resident adaptation (PIPE-02/03).
using Godot;
using System.Text.Json.Nodes;
namespace Arpg.Client.World;

/// <summary>PRES-01/MOVE-07: exact MLIQ quads rendered with the source atlas; same quads define lava contact.</summary>
public partial class FpsLiquidWorld : Node3D
{
    private readonly List<Vector3[]> _lava = new();
    public int QuadCount { get; private set; }
    private readonly Dictionary<Vector2I,List<Vector3[]>> _cells = new();
    private static Vector2I Cell(Vector3 p) => new(Mathf.FloorToInt(p.X/8), Mathf.FloorToInt(p.Z/8));
    public Vector3? FirstLava => _lava.Count > 0 ? (_lava[0][0]+_lava[0][2])*.5f : null;
    public void Load(RegionPack pack)
    {
        if (!pack.Has("data/vanilla/liquids")) return;
        var index=pack.ReadJson("data/vanilla/liquids");
        var materials=new Dictionary<int,ShaderMaterial>();
        foreach(var info in index["textures"]!.AsArray())
        {
            var material=new ShaderMaterial { Shader=GD.Load<Shader>("res://shaders/liquid.gdshader") };
            material.SetShaderParameter("kind",info!["kind"]!.GetValue<int>());
            material.SetShaderParameter("frames",info["frames"]!.GetValue<int>());
            material.SetShaderParameter("animation_atlas",pack.LoadTexture(info["asset"]!.GetValue<string>(),mipmaps:false));
            materials.Add(info["kind"]!.GetValue<int>(),material);
        }
        foreach(var group in index["surfaces"]!.AsArray().GroupBy(s=>s!["kind"]!.GetValue<int>()))
        {
            var vertices=new List<Vector3>(); var uv=new List<Vector2>(); var depth=new List<Vector2>();
            foreach(var row in group)
            {
                var a=row!["vertices"]!.AsArray(); var v=new Vector3[4];
                for(int i=0;i<4;i++) v[i]=new(a[i*3]!.GetValue<float>(),a[i*3+1]!.GetValue<float>(),a[i*3+2]!.GetValue<float>());
                if(group.Key==2)
                {
                    _lava.Add(v);
                    var keys = v.Select(Cell).ToArray();
                    for (int x=keys.Min(k=>k.X); x<=keys.Max(k=>k.X); x++)
                    for (int z=keys.Min(k=>k.Y); z<=keys.Max(k=>k.Y); z++)
                    {
                        var key = new Vector2I(x,z);
                        if (!_cells.TryGetValue(key,out var bucket)) _cells[key]=bucket=new();
                        bucket.Add(v);
                    }
                }
                foreach(int i in new[]{0,1,2,0,2,3}) { vertices.Add(v[i]); uv.Add(new Vector2(v[i].X,v[i].Z)/12); depth.Add(new Vector2(3,0)); }
                QuadCount++;
            }
            var arrays=new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray(); arrays[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,vertices.Count).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]=uv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2]=depth.ToArray();
            var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            AddChild(new MeshInstance3D { Mesh=mesh,MaterialOverride=materials[group.Key],CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        }
        GD.Print($"[liquid] {QuadCount} source MLIQ quads, {_lava.Count} lava");
    }
    public bool InLava(Vector3 feet, bool submerged=false)
    {
        if (!_cells.TryGetValue(Cell(feet),out var quads)) return false;
        foreach(var q in quads)
        {
            float height=(q[0].Y+q[1].Y+q[2].Y+q[3].Y)*.25f;
            if(feet.Y>height+.1f || feet.Y<height-(submerged ? 50 : 4)) continue;
            var p=new Vector2(feet.X,feet.Z);
            if(InTriangle(p,q[0],q[1],q[2]) || InTriangle(p,q[0],q[2],q[3])) return true;
        }
        return false;
    }
    private static bool InTriangle(Vector2 p,Vector3 a,Vector3 b,Vector3 c)
    {
        float Cross(Vector3 u,Vector3 v)=>(v.X-u.X)*(p.Y-u.Z)-(v.Z-u.Z)*(p.X-u.X);
        float x=Cross(a,b),y=Cross(b,c),z=Cross(c,a);
        return !(x<0 || y<0 || z<0) || !(x>0 || y>0 || z>0);
    }
}
