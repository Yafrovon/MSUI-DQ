// Source: SuperUI-ARPG/godot/scripts/World/AttackAccent.cs; orb/chain subset adapted for FPS ownership (DEC-049, PIPE-02).
using Godot;
namespace Arpg.Client.World;

/// <summary>Short, layered attack silhouettes complement the original animated spell kits.</summary>
public partial class FpsSpellAccent : Node3D
{
    // DEC-076: HDR energy raises magical readability without enlarging hitboxes or physical missiles.
    public float Energy {get;init;}=1;
    private float _age,_duration;
    private Vector3 _start,_end;
    private bool _projectile;
    private Node3D? _arc;
    private Node3D? _missileTwist;
    private readonly List<MeshInstance3D> _meshes=[];
    private static Shader? _shader;
    internal static void ClearCache() => _shader = _volumeShader = _envelopeShader = null;

    private ShaderMaterial Material(Color color)
    {
        _shader??=new Shader{Code="""
            shader_type spatial;
            render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
            uniform vec4 tint : source_color = vec4(1.0);
            uniform float fade = 1.0;
            uniform float energy = 1.0;
            uniform bool closed_ring=false;
            uniform bool particulate=false;
            void fragment() {
                float across = pow(max(0.0, sin(UV.y * 3.141593)), 1.5);
                float ends = closed_ring?1.0:smoothstep(0.0,0.1,UV.x)*(1.0-smoothstep(0.7,1.0,UV.x));
                ALBEDO=tint.rgb*(1.0+across)*energy; ALPHA=across*ends*tint.a*fade;
                if(particulate){
                    float grains=sin(UV.x*427.0+TIME*6.0+sin(UV.y*31.0))*sin(UV.x*197.0-TIME*9.0+UV.y*53.0);
                    ALPHA*=0.1+0.9*smoothstep(0.05,0.8,grains);
                }
            }
            """};
        var material=new ShaderMaterial{Shader=_shader};material.SetShaderParameter("tint",color);material.SetShaderParameter("energy",Energy);return material;
    }
    private MeshInstance3D Band(float radius,float width,float sweep,Color color)
    {
        var mesh=new ImmediateMesh();mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(float t,float side)=>new(MathF.Sin(t*sweep-sweep/2)*(radius+side*width),0,-MathF.Cos(t*sweep-sweep/2)*(radius+side*width));
        void V(float t,float side){mesh.SurfaceSetUV(new Vector2(t,side));mesh.SurfaceAddVertex(Point(t,side));}
        for(int i=0;i<48;i++){float a=i/48f,b=(i+1)/48f;V(a,0);V(b,0);V(b,1);V(a,0);V(b,1);V(a,1);}
        mesh.SurfaceEnd();var mat=Material(color);mat.SetShaderParameter("closed_ring",sweep>=Mathf.Tau-.01f);var instance=new MeshInstance3D{Mesh=mesh,MaterialOverride=mat,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};_meshes.Add(instance);return instance;
    }
    private static Shader? _volumeShader;
    // DEC-074: ARPG additive strip/volume vocabulary composed into a small luminous
    // head and two spiral trails. Local forward -Z; lifetime belongs to the projectile.
    public void Bolt(Color color)
    {
        _duration=float.PositiveInfinity;
        GlowMesh(new SphereMesh{Radius=.13f,Height=.26f,RadialSegments=12,Rings=6},Vector3.Zero,color.Lightened(.8f) with{A=.65f},this);
        GlowMesh(new SphereMesh{Radius=.27f,Height=.54f,RadialSegments=12,Rings=6},Vector3.Zero,color with{A=.18f},this);
        _missileTwist=new Node3D();AddChild(_missileTwist);
        void Ribbon(float phase,float width,Color tint,bool helix)
        {
            var mesh=new ImmediateMesh();mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            void Vertex(float t,float side)
            {
                float a=phase+t*Mathf.Tau*1.3f,r=helix?.06f+MathF.Sin(t*Mathf.Pi)*.16f:0;
                Vector3 p=new(MathF.Cos(a)*r,MathF.Sin(a)*r,.05f+t*1.9f);
                p+=new Vector3(MathF.Cos(a),MathF.Sin(a),0)*((side-.5f)*width);
                mesh.SurfaceSetUV(new Vector2(t,side));mesh.SurfaceAddVertex(p);
            }
            for(int i=0;i<24;i++){float a=i/24f,b=(i+1)/24f;Vertex(a,0);Vertex(b,0);Vertex(b,1);Vertex(a,0);Vertex(b,1);Vertex(a,1);}
            mesh.SurfaceEnd();var instance=new MeshInstance3D{Mesh=mesh,MaterialOverride=Material(tint),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            _missileTwist.AddChild(instance);_meshes.Add(instance);
        }
        Ribbon(0,.15f,color with{A=.6f},true);Ribbon(Mathf.Pi,.11f,color.Lightened(.45f) with{A=.45f},true);
        Ribbon(Mathf.Pi/2,.09f,color.Lightened(.85f) with{A=.55f},false);
    }
    public void GroundFront(float arcDegrees,Color color,bool particulate=false)
    {
        _duration=float.PositiveInfinity;
        // DEC-073 owner feedback: additive soft halo and a restrained fine core,
        // not a thick saturated strip as the wave grows to room scale.
        AddChild(Band(.98f,.04f,Mathf.DegToRad(arcDegrees),color with{A=color.A*.12f}));
        AddChild(Band(.996f,.008f,Mathf.DegToRad(arcDegrees),color with{A=color.A*.5f}));
        foreach(var mesh in _meshes)((ShaderMaterial)mesh.MaterialOverride!).SetShaderParameter("particulate",particulate);
    }
    // DEC-112. A short tilted edge sweeps through the actual melee sector.
    // Claws split into three narrow traces. Keep the impact at the attack's true tick.
    public void Swipe(float reach, float arcDegrees, bool claws, Color tint)
    {
        _duration = claws ? .18f : .23f;
        _arc = new Node3D { Rotation = new Vector3(0, -.55f, claws ? -.44f : .28f) };
        AddChild(_arc);
        float radius = Math.Clamp(reach * .68f, .72f, 2.25f);
        float arc = Mathf.DegToRad(Math.Clamp(arcDegrees * .64f, 36, 94));
        int count = claws ? 3 : 1;
        for (int i = 0; i < count; i++)
        {
            float y = (i - (count - 1) * .5f) * .095f;
            var edge = Band(radius, claws ? .045f : .066f, arc, tint.Lightened(.52f) with { A = .67f });
            edge.Position = Vector3.Up * y;
            _arc.AddChild(edge);
        }
        _arc.AddChild(Band(radius - .08f, .22f, arc, tint with { A = .23f }));
    }

    public void Whirlwind(float radius,Color color,float seconds)
    {
        _duration=seconds;_arc=new Node3D();AddChild(_arc);
        for(int i=0;i<3;i++){var band=Band(radius*(.88f+i*.035f),.18f,Mathf.Pi*1.3f,color with{A=.55f});
            band.Position=Vector3.Up*(.3f+i*.4f);band.Rotation=new Vector3(.08f*i,i*Mathf.Tau/3,.07f*i);_arc.AddChild(band);}
    }
    private static Shader? _envelopeShader;
    private static ShaderMaterial Envelope(Color color)
    {
        _envelopeShader ??= new Shader { Code = """
            shader_type spatial;
            render_mode unshaded, blend_mix, cull_back, depth_draw_never;
            uniform vec4 tint : source_color;
            uniform float fade = 1.0;
            varying vec3 domain;
            float hash(vec3 p) {
                p = fract(p*.1031);
                p += dot(p,p.yzx+33.33);
                return fract((p.x+p.y)*p.z);
            }
            float noise3(vec3 p) {
                vec3 a=floor(p), f=fract(p);
                f=f*f*(3.0-2.0*f);
                vec3 x=vec3(1.,0.,0.), y=x.zxy, z=x.yzx;
                return mix(mix(mix(hash(a),hash(a+x),f.x),mix(hash(a+y),hash(a+y+x),f.x),f.y),
                    mix(mix(hash(a+z),hash(a+z+x),f.x),mix(hash(a+z+y),hash(a+z+y+x),f.x),f.y),f.z);
            }
            void vertex() {
                domain = normalize(VERTEX);
                VERTEX *= .86+.25*noise3(domain*3.0-vec3(0.,0.,TIME*3.8));
            }
            void fragment() {
                vec3 p=domain*3.4-vec3(.32,.52,2.35)*TIME;
                float v=noise3(p);
                float eddy=noise3(p*2.3+v*2.);
                float veins=abs(v*.74+eddy*.26-.51);
                float crack=1.-smoothstep(.01,.105,veins);
                float core=1.-smoothstep(.0,.033,veins);
                float rim=pow(1.-clamp(dot(normalize(NORMAL),VIEW),0.,1.),1.8);
                ALBEDO=tint.rgb*(.09+v*.42+crack*2.2+rim*2.8)+vec3(.95,.74,.44)*core*.84;
                ALPHA=fade*clamp(.53+crack*.53+rim*.2,0.,1.);
            }
            """ };
        var material = new ShaderMaterial { Shader=_envelopeShader };
        material.SetShaderParameter("tint",color);
        return material;
    }
    public void Orb(Vector3 start,Vector3 end,Color color,int rank,float speed=.8f)
    {
        Position=start;
        _duration=float.PositiveInfinity; // follows the FPS projectile owner; collision retires it
        float radius=.32f+rank*.19f;
        // PRES-05. The inner shell recedes behind a torn, rolling envelope.
        // Keep the hot filament narrow so several overlapping missiles still read in HDR.
        var shell = new SphereMesh { Radius=radius, Height=radius*2, RadialSegments=36, Rings=18 };
        var envelope = new MeshInstance3D { Mesh=shell, MaterialOverride=Envelope(color),
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(envelope);
        _meshes.Add(envelope);
        GlowMesh(new SphereMesh{Radius=radius*.55f,Height=radius*1.1f,RadialSegments=16,Rings=8},
            Vector3.Zero,color.Lightened(.25f) with { A=.36f },this);
        _arc=new Node3D();AddChild(_arc);
        for(int i=0;i<(rank==3?3:1);i++)
        {
            var ring=Band(radius*1.43f,.055f,Mathf.Tau*.73f,color with {A=.46f});
            ring.Rotation=new Vector3(i*Mathf.Pi/3+.4f,0,.5f);_arc.AddChild(ring);
        }
    }
    public void Lightning(Vector3 start,Vector3 end,Color color,int rank)
    {
        // PRES-05. Three independent angular leads, one shared contact.
        // Keep short forks near their lead. No fork can deliver another hit.
        _duration=.149f;
        Position=start;
        var delta=end-start;
        if (delta.LengthSquared()<.0001f) return;
        var axis=delta.Normalized();
        var side=axis.Cross(Math.Abs(axis.Y)>.95f ? Vector3.Right : Vector3.Up).Normalized();
        var lift=side.Cross(axis);
        float phase=(Time.GetTicksMsec()%10000)*.091f;
        float spread=Math.Min(.72f,delta.Length()*.064f);
        const int steps=20;
        void Strands(float width,Color tint)
        {
            var mesh=new ImmediateMesh();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            void Vertex(Vector3 p,float u,float v)
            {
                mesh.SurfaceSetUV(new Vector2(u,v));
                mesh.SurfaceAddVertex(p);
            }
            void Segment(Vector3 a,Vector3 b,float u,float v,float thickness)
            {
                var tangent=b-a;
                var w=tangent.Cross(axis).Normalized();
                if(w.LengthSquared()<.1f)w=side;
                w*=thickness;
                Vertex(a-w,u,0);Vertex(b-w,v,0);Vertex(b+w,v,1);
                Vertex(a-w,u,0);Vertex(b+w,v,1);Vertex(a+w,u,1);
            }
            for(int j=0;j<rank;j++)
            {
                var prev=Vector3.Zero;
                float angle=j*Mathf.Tau/rank+phase*.033f;
                for(int k=1;k<=steps;k++)
                {
                    float t=k/(float)steps;
                    float a=angle+2.14f*t;
                    float jitter=phase+j*21+k*53.93f;
                    Vector3 bend=side*(MathF.Cos(a)+.42f*MathF.Sin(jitter))+
                        lift*(MathF.Sin(a)+.47f*MathF.Cos(jitter*1.72f));
                    var tip=k==steps ? delta : delta*t+bend*(spread*MathF.Pow(MathF.Sin(t*Mathf.Pi),.67f));
                    float w=width*(.35f+t);
                    Segment(prev,tip,t-1f/steps,t,w);
                    if(k%7==3)
                    {
                        var fork=tip+bend*.24f*spread+delta*.035f;
                        Segment(tip,fork,t,t+.04f,w*.45f);
                        Segment(fork,fork+side*.12f*spread+delta*.04f,t+.04f,.99f,w*.24f);
                    }
                    prev=tip;
                }
            }
            mesh.SurfaceEnd();
            var node=new MeshInstance3D{Mesh=mesh,MaterialOverride=Material(tint),
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            AddChild(node);
            _meshes.Add(node);
        }
        Strands(.102f,color with { A=.43f });
        Strands(.04f,color.Lightened(.52f));
    }

    private ShaderMaterial Volume(Color color)
    {
        _volumeShader??=new Shader{Code="""
            shader_type spatial;
            render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
            uniform vec4 tint : source_color = vec4(1.0);
            uniform float fade = 1.0;
            uniform float energy = 1.0;
            void fragment(){
                float rim=pow(1.0-abs(dot(normalize(NORMAL),normalize(VIEW))),2.0);
                float ends=sin(clamp(UV.y,0.0,1.0)*3.141593);
                ALBEDO=tint.rgb*energy; ALPHA=tint.a*fade*ends*(0.12+0.7*rim);
            }
            """};
        var material=new ShaderMaterial{Shader=_volumeShader};material.SetShaderParameter("tint",color);material.SetShaderParameter("energy",Energy);return material;
    }
    private void GlowMesh(Mesh mesh,Vector3 point,Color color,Node3D parent)
    {
        var instance=new MeshInstance3D{Mesh=mesh,Position=point,MaterialOverride=Volume(color),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};parent.AddChild(instance);_meshes.Add(instance);
    }
    public void OrbImpact(float radius,Color? tint=null)
    {
        _duration=.5f; _arc=new Node3D(); AddChild(_arc);
        Color ring=tint??new Color(.88f,.93f,1f,.9f);
        _arc.AddChild(Band(radius*.7f,.65f,Mathf.Tau,ring with{A=.12f}));
        _arc.AddChild(Band(radius*.7f,.12f,Mathf.Tau,ring with{A=.48f}));
        GlowMesh(new SphereMesh { Radius=radius*.3f,Height=radius*.6f,RadialSegments=20,Rings=10 },Vector3.Zero,tint??Colors.White,_arc);
    }
    public override void _Process(double delta)
    {
        _age+=(float)delta;float t=Math.Clamp(_age/_duration,0,1);
        _missileTwist?.RotateZ((float)delta*7);
        if(_projectile)Position=_start.Lerp(_end,t);
        if(_arc is not null){_arc.RotateY((float)delta*5);_arc.Scale=Vector3.One*(.8f+t*.45f);}
        foreach(var mesh in _meshes)if(mesh.MaterialOverride is ShaderMaterial material)material.SetShaderParameter("fade",MathF.Pow(1-t,.7f));
        if(t>=1)QueueFree();
    }
}
