// Borrowed from SuperUI-ARPG/godot/scripts/World/ComposedSpell.cs and src/Arpg.Core/SpellComposition.cs.
// DEC-073: local Spell Creator renderer; source strip/fissure geometry, FPS radius/tell ownership.
using Fps.Core.Enemies;
using System.Text.Json;
using Godot;
namespace Arpg.Client.World;

/// <summary>Bounded authored geometry, with one timeline for live play and preview.</summary>
public partial class FpsBossComposition : Node3D
{
    private sealed record Part(SpellLayer Recipe,Node3D Node,ShaderMaterial Material,Vector3 Offset);
    private readonly List<Part> _parts=[];
    private float _age,_end;
    private static readonly Dictionary<bool,Shader> Shaders=new();
    private ImageTexture? _floorMap;
    private Vector2 _floorOrigin;
    private float _floorSpan;
    public int PartCount=>_parts.Count;
    public float Age=>_age;
    private static Dictionary<string,SpellLayer[]>? _recipes;
    public void Build(EnemyAttack attack,string phase)
    {
        _recipes??=JsonSerializer.Deserialize<Dictionary<string,SpellLayer[]>>(System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","data","game","boss-effects.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
        SetMeta("spell_effect",true);SetMeta("composition","detonation");
        // Project the warning onto the real uneven WMO floor once, then sample it in
        // the vertex shader as the countdown contracts. No per-frame physics queries.
        if(phase=="cast")
        {
            const int samples=25;_floorSpan=attack.Range*2.2f;
            _floorOrigin=new Vector2(GlobalPosition.X-_floorSpan/2,GlobalPosition.Z-_floorSpan/2);
            using var heights=Image.CreateEmpty(samples,samples,false,Image.Format.Rf);
            using var query=PhysicsRayQueryParameters3D.Create(Vector3.Zero,Vector3.Zero,RegionScene.WorldLayer|RegionScene.TerrainLayer);
            for(int z=0;z<samples;z++)for(int x=0;x<samples;x++)
            {
                Vector3 point=new(_floorOrigin.X+x*_floorSpan/(samples-1),GlobalPosition.Y,_floorOrigin.Y+z*_floorSpan/(samples-1));
                query.From=point+Vector3.Up*3;query.To=point-Vector3.Up*5;
                using var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
                float y=hit.Count>0?((Vector3)hit["position"]).Y:GlobalPosition.Y;
                heights.SetPixel(x,z,new Color(y,0,0));
            }
            _floorMap=ImageTexture.CreateFromImage(heights);
        }
        float clock=phase=="cast"?attack.TellSeconds:1f;
        foreach(var definition in _recipes["detonation"].Where(l=>l.Phase==phase))
        {
            var layer=definition with {Radius=definition.Radius*attack.Range,Delay=definition.Delay*clock,Duration=definition.Duration*clock};
            int count=Math.Clamp(layer.Count,1,16);
            for(int i=0;i<count;i++)
            {
                var offset=Vector3.Zero;var part=layer;
                if(layer.Shape=="fissure")
                {
                    float z=(i/3+1)/(float)((count+2)/3)*layer.Radius;
                    float angle=i*2.39996f;
                    offset=new Vector3(MathF.Sin(angle)*z,0,MathF.Cos(angle)*z);
                    part=part with{Radius=.18f+(i%3)*.08f,Height=.3f+(i%4)*.11f};
                }
                var node=new Node3D{Position=offset};AddChild(node);
                var color=new Color(layer.Color).Lerp(new Color(attack.AccentColor),.25f);color.A=part.Opacity;
                var material=Material(color,layer.Shape=="fissure");
                material.SetShaderParameter("particulate",attack.ParticleRing && layer.Shape!="fissure");
                material.SetShaderParameter("closed",layer.Shape is "boundary" or "countdown" or "ring");
                if(_floorMap is not null && layer.Shape is "boundary" or "countdown")
                {
                    material.SetShaderParameter("project_floor",true);material.SetShaderParameter("floor_map",_floorMap);
                    material.SetShaderParameter("floor_origin",_floorOrigin);material.SetShaderParameter("floor_span",_floorSpan);
                }
                Populate(node,part,material,i,count);node.Visible=false;
                _parts.Add(new(part,node,material,offset));_end=Math.Max(_end,part.Delay+part.Duration);
            }
        }
        Advance(0);
    }
    private static ShaderMaterial Material(Color color,bool solid)
    {
        if(!Shaders.TryGetValue(solid,out var shader))Shaders[solid]=shader=new Shader{Code=("""
            shader_type spatial;
            render_mode unshaded, blend_mix, cull_disabled, depth_draw_never;
            uniform vec4 tint : source_color=vec4(1.0);
            uniform float fade=1.0;
            uniform bool solid=false;
            uniform bool closed=false;
            uniform bool particulate=false;
            uniform bool project_floor=false;
            uniform sampler2D floor_map : filter_linear, repeat_disable;
            uniform vec2 floor_origin;
            uniform float floor_span=1.0;
            void vertex(){
                if(project_floor){
                    vec3 world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
                    vec2 uv=(world.xz-floor_origin)/floor_span;
                    uv=(uv*24.0+0.5)/25.0;
                    float height=textureLod(floor_map,uv,0.0).r;
                    VERTEX.y+=(height+0.16-world.y)/max(0.001,length(MODEL_MATRIX[1].xyz));
                }
            }
            void fragment(){
                // ARPG AttackAccent: feather the strip across its width, adding
                // light to the floor instead of covering the floor texture.
                float edge=solid?1.0:pow(max(0.0,sin(UV.y*3.141593)),1.5);
                float tips=solid||closed?1.0:smoothstep(0.0,0.07,UV.x)*(1.0-smoothstep(0.88,1.0,UV.x));
                ALBEDO=tint.rgb*(solid?1.0:1.0+edge);
                EMISSION=vec3(0.0);
                ALPHA=tint.a*fade*edge*tips;
                if(particulate){
                    float grains=sin(UV.x*427.0+TIME*6.0+sin(UV.y*31.0))*sin(UV.x*197.0-TIME*9.0+UV.y*53.0);
                    ALPHA*=0.12+0.88*smoothstep(0.05,0.8,grains);
                }
            }
            """).Replace("blend_mix",solid?"blend_mix":"blend_add")};
        var material=new ShaderMaterial{Shader=shader};material.SetShaderParameter("tint",color);material.SetShaderParameter("solid",solid);return material;
    }
    private static void Mesh(Node3D parent,Mesh mesh,Material material,Vector3 position=default,Vector3 rotation=default)
        =>parent.AddChild(new MeshInstance3D{Mesh=mesh,MaterialOverride=material,Position=position,Rotation=rotation,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    private static ImmediateMesh Strip(Func<float,Vector3> point,float width,int segments=32)
    {
        var mesh=new ImmediateMesh();mesh.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
        void V(float t,float side){var p=point(t);var tangent=point(Math.Min(1,t+.001f))-point(Math.Max(0,t-.001f));var across=tangent.Cross(Vector3.Up).Normalized();if(across.LengthSquared()<.1f)across=Vector3.Right;mesh.SurfaceSetUV(new Vector2(t,side));mesh.SurfaceAddVertex(p+across*((side-.5f)*width));}
        for(int i=0;i<segments;i++){float a=i/(float)segments,b=(i+1)/(float)segments;V(a,0);V(b,0);V(b,1);V(a,0);V(b,1);V(a,1);}mesh.SurfaceEnd();return mesh;
    }
    private static void Populate(Node3D node,SpellLayer l,ShaderMaterial m,int index,int count)
    {
        float r=l.Radius;
        switch(l.Shape)
        {
            case "crescent":
                Mesh(node,Strip(t=>{float a=(t-.5f)*l.Arc;return new(MathF.Sin(a)*r,0,-MathF.Cos(a)*r);},l.Width),m);break;
            case "slash":
                Mesh(node,Strip(t=>new((t-.5f)*r,l.Height*(t-.5f),-r*.45f),l.Width,8),m);break;
            case "fissure":case "ice-fan":case "lance":
                Mesh(node,new CylinderMesh{TopRadius=0,BottomRadius=r,Height=l.Height,RadialSegments=5,Rings=1},m,new(0,l.Height/2,0),l.Shape=="lance"?new(-Mathf.Pi/2,0,0):new(.12f*(index%3),index*1.7f,.15f*(index%2)));break;
            case "hammer":
                // A recognizable haft, cross-head and two bevel caps; no orb
                // borrowed from Judgment pretending to be a hammer.
                var solid=Material(new Color(l.Color) with{A=l.Opacity},true);
                Mesh(node,new BoxMesh{Size=new(.16f,1.15f,.16f)},solid,new(0,-.22f,0));
                Mesh(node,new BoxMesh{Size=new(1.1f,.42f,.42f)},solid,new(0,.32f,0));
                Mesh(node,new BoxMesh{Size=new(.17f,.56f,.52f)},solid,new(-.5f,.32f,0));
                Mesh(node,new BoxMesh{Size=new(.17f,.56f,.52f)},solid,new(.5f,.32f,0));
                // Use the tracked material on all pieces so expiry fades them.
                foreach(var child in node.GetChildren().OfType<MeshInstance3D>())child.MaterialOverride=m;
                m.SetShaderParameter("solid",true);break;
            case "seal":
                Mesh(node,Strip(t=>new(MathF.Sin(t*Mathf.Tau)*r,0,MathF.Cos(t*Mathf.Tau)*r),l.Width,48),m);
                for(int i=0;i<4;i++){float a=i*Mathf.Pi/2;Vector3 p=new(MathF.Sin(a)*r*.7f,.01f,MathF.Cos(a)*r*.7f);Mesh(node,Strip(t=>{float b=t*Mathf.Tau;return p+new Vector3(MathF.Sin(b)*r*.12f,0,MathF.Cos(b)*r*.2f);},l.Width*.65f,12),m);}
                break;
            case "spokes":
                float angle=index*Mathf.Tau/count;Vector3 d=new(MathF.Sin(angle),0,MathF.Cos(angle));
                Mesh(node,Strip(t=>d*(r*(.18f+t*.8f))+Vector3.Up*(MathF.Sin(t*Mathf.Pi)*.12f),l.Width,8),m);break;
            case "pillar":
                Mesh(node,Strip(t=>Vector3.Up*(t*l.Height),l.Width,8),m);break;
            case "boundary":case "countdown":case "ring":
                Mesh(node,Strip(t=>new(MathF.Sin(t*Mathf.Tau)*r,0,MathF.Cos(t*Mathf.Tau)*r),l.Width,48),m);break;
            default:throw new InvalidDataException("Unknown spell shape: "+l.Shape);
        }
    }
    private void Advance(float age)
    {
        foreach(var part in _parts)
        {
            var l=part.Recipe;float t=Math.Clamp((age-l.Delay)/l.Duration,0,1);
            part.Node.Visible=age>=l.Delay&&age<l.Delay+l.Duration;
            if(!part.Node.Visible)continue;
            float fade=l.Phase=="cast"?1f:Math.Min(1,t/.09f)*MathF.Pow(1-t,1.15f);
            part.Material.SetShaderParameter("fade",fade);
            float growth=l.Shape=="countdown"?1-t:l.Shape is "ring" or "spokes"?.25f+.75f*t:1;
            part.Node.Scale=l.Shape is "fissure" or "ice-fan"?new Vector3(1,Math.Min(1,t*7),1):new Vector3(growth,1,growth);
            part.Node.Position=part.Offset+new Vector3(0,l.Shape is "fissure" or "ice-fan"?-.05f:l.Height,-l.Start-l.Travel*t);
            part.Node.Rotation=new Vector3(0,0,l.Shape=="hammer"?t*Mathf.Tau:0);
            if(l.Shape is "crescent" or "slash")part.Node.Rotation=new Vector3(0,l.Turn*(t-.5f),0);
        }
    }
    public override void _Process(double delta){_age+=(float)delta;Advance(_age);if(_age>=_end)QueueFree();}
}

public sealed record SpellLayer
{
    public string Phase {get;init;}="cast";
    public string Shape {get;init;}="crescent";
    public string Color {get;init;}="#ffffff";
    public float Delay {get;init;}
    public float Duration {get;init;}=.3f;
    public float Radius {get;init;}=1;
    public float Width {get;init;}=.1f;
    public float Arc {get;init;}=2.1f;
    public float Height {get;init;}=.7f;
    public float Start {get;init;}
    public float Travel {get;init;}
    public float Turn {get;init;}
    public float Opacity {get;init;}=.7f;
    public int Count {get;init;}=1;
}
