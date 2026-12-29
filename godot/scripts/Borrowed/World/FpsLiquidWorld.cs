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
    /// <summary>For the lava fixture: a pool beside a floor. The deep lake lies under the fall line (y -150), which kills before the lava can.</summary>
    public Vector3? FirstLava => _lava.FirstOrDefault(q => q[0].Y > -140) is { } q ? (q[0]+q[2])*.5f : null;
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
    /// <summary>DEC-106: a terrain world's water, one file per tile in map space (TiledWorldBake).</summary>
    public void Load(string root, IReadOnlySet<(int Col, int Row)> tiles, float originX, float originZ)
    {
        var index = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "index.json")))!;
        var materials = new Dictionary<int, ShaderMaterial>();
        var wake = Mask(root, "wake");
        var ring = Mask(root, "splash");
        _foamEnabled = wake != null && ring != null;
        if (!_foamEnabled) GD.PushWarning("Rebuild the campaign tiles to enable water wakes and rings.");
        foreach (var info in index["textures"]!.AsArray())
        {
            using var image = Image.LoadFromFile(Path.Combine(root, info!["file"]!.GetValue<string>()));
            int kind = info["kind"]!.GetValue<int>();
            var material = new ShaderMaterial { Shader = GD.Load<Shader>(kind < 2
                ? "res://shaders/campaign_water.gdshader" : "res://shaders/liquid.gdshader") };
            if (kind < 2)
            {
                _surfaces[kind] = material;
                if (wake != null && ring != null)
                {
                    material.SetShaderParameter("wake_mask", wake);
                    material.SetShaderParameter("ring_mask", ring);
                }
            }
            material.SetShaderParameter("kind", info["kind"]!.GetValue<int>());
            material.SetShaderParameter("frames", info["frames"]!.GetValue<int>());
            if (kind < 2)
            {
                // DEC-112. Give each frame its own wrapping edge and mip chain. Clamping
                // atlas UVs to pixel centres leaves a seam every 6.25 yards.
                int frames = info["frames"]!.GetValue<int>();
                var layers = new Godot.Collections.Array<Image>();
                for (int i = 0; i < frames; i++)
                {
                    var frame = image.GetRegion(new Rect2I(i % 6 * 128, i / 6 * 128, 128, 128));
                    frame.GenerateMipmaps();
                    layers.Add(frame);
                }
                var animation = new Texture2DArray();
                if (animation.CreateFromImages(layers) != Error.Ok)
                    throw new InvalidDataException("Invalid campaign water sequence " + kind);
                material.SetShaderParameter("water_frames", animation);
                foreach (var frame in layers) frame.Dispose();
            }
            else material.SetShaderParameter("animation_atlas", ImageTexture.CreateFromImage(image));
            materials.Add(info["kind"]!.GetValue<int>(), material);
        }
        foreach (var tile in index["tiles"]!.AsArray())
        {
            if (!tiles.Contains((tile!["col"]!.GetValue<int>(), tile["row"]!.GetValue<int>()))) continue;
            foreach (var surface in JsonNode.Parse(File.ReadAllText(Path.Combine(root, tile["file"]!.GetValue<string>())))!.AsArray())
            {
                int kind = surface!["Kind"]!.GetValue<int>();
                float[] v = surface["Vertices"]!.AsArray().Select(n => n!.GetValue<float>()).ToArray(), d = surface["Depth"]!.AsArray().Select(n => n!.GetValue<float>()).ToArray();
                var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var depth = new List<Vector2>();
                for (int q = 0; q < d.Length / 4; q++)
                {
                    var p = Enumerable.Range(0, 4).Select(i => new Vector3(v[(q * 4 + i) * 3] - originX, v[(q * 4 + i) * 3 + 1], v[(q * 4 + i) * 3 + 2] - originZ)).ToArray();
                    if (kind < 2)
                    {
                        // Deep ocean quads can span an entire 33-yard chunk. Index every touched cell.
                        var lo = Cell(new Vector3(p.Min(a => a.X), 0, p.Min(a => a.Z)));
                        var hi = Cell(new Vector3(p.Max(a => a.X), 0, p.Max(a => a.Z)));
                        for (int x = lo.X; x <= hi.X; x++)
                        for (int z = lo.Y; z <= hi.Y; z++)
                        {
                            var key = new Vector2I(x, z);
                            if (!_water.TryGetValue(key, out var bucket)) _water[key] = bucket = [];
                            bucket.Add(p);
                        }
                    }
                    foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) { vertices.Add(p[i]); uv.Add(new Vector2(p[i].X, p[i].Z) / 12); depth.Add(new Vector2(d[q * 4 + i], 0)); }
                    QuadCount++;
                }
                var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(Vector3.Up, vertices.Count).ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2] = depth.ToArray();
                var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = materials[kind], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
        }
        GD.Print($"[liquid] {QuadCount} source water quads");
    }
    private readonly Dictionary<Vector2I, List<Vector3[]>> _water = new();
    /// <summary>MOVE-08: the surface of the water a body at these feet is standing or floating in, or null.</summary>
    public float? WaterOver(Vector3 feet)
    {
        float? best = null;
        var home = Cell(feet); var p = new Vector2(feet.X, feet.Z);
        if (!_water.TryGetValue(home, out var quads)) return null;
        foreach (var q in quads)
        {
            float height = (q[0].Y + q[1].Y + q[2].Y + q[3].Y) * .25f;
            if (height < feet.Y || height - feet.Y > 60 || height <= best) continue;
            if (InTriangle(p, q[0], q[1], q[2]) || InTriangle(p, q[0], q[2], q[3])) best = height;
        }
        return best;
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
