using Godot;

namespace Fps.Client.Weapons;

/// <summary>PRES-05, DEC-087. Studio's gathering, travel and secondary impact motion.
/// All strands share one draw per layer. Space and time belong to the real cast or collision.</summary>
public partial class SpellMotion : MeshInstance3D
{
    private enum Stage { Gather, Wake, Impact, Ground }
    private static readonly Dictionary<Stage, ImmediateMesh> Shapes = new();
    private static Shader? _shader;
    private ShaderMaterial _surface = null!;
    private OmniLight3D? _flash;
    private float _age, _duration, _energy;
    private Stage _stage;

    internal static void ClearCache()
    {
        Shapes.Clear();
        _shader = _groundShader = null;
        _plane = null;
    }

    // Every ribbon carries its longitudinal coordinate, side, and strand number.
    // The vertex shader bends it about the local direction of travel (+Z trails behind).
    private static ImmediateMesh Strands(Stage kind)
    {
        if (Shapes.TryGetValue(kind, out var cached)) return cached;
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        int strands = kind == Stage.Impact ? 32 : kind == Stage.Gather ? 9 : 19;
        int segments = kind == Stage.Impact ? 7 : 22;
        for (int i = 0; i < strands; i++)
        {
            void Point(float t, float side)
            {
                mesh.SurfaceSetUV(new Vector2(t, side));
                mesh.SurfaceAddVertex(new Vector3(t, side, i));
            }
            for (int j = 0; j < segments; j++)
            {
                float a = j / (float)segments, b = (j + 1) / (float)segments;
                Point(a,-1); Point(b,-1); Point(b,1);
                Point(a,-1); Point(b,1); Point(a,1);
            }
        }
        mesh.SurfaceEnd();
        return Shapes[kind] = mesh;
    }

    private const string Code = """
        shader_type spatial;
        render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
        uniform vec4 tint : source_color;
        uniform float age;
        uniform float seconds;
        uniform int stage;
        uniform int school;
        varying float gain;
        varying float seed;
        float rand(float n) { return fract(sin(n*17.41+41.2)*8345.73); }
        void vertex() {
            float t = UV.x;
            float i = VERTEX.z;
            float s = UV.y;
            seed = rand(i);
            float p = clamp(age / seconds, 0.0, 1.0);
            float a = i*2.39996;
            float radius = 0.0;
            float width = 0.0;
            vec3 pos = vec3(0.0);
            gain = 1.0;
            if (stage == 0) {
                // A broken, tilted cage draws in towards the release point.
                a += p*4.2 + t*2.7;
                radius = (0.22 + (1.0-p)*0.78) * (0.6+seed*0.6) * (0.4+t*0.6);
                width = 0.047 * sin(t*3.14159);
                pos = vec3(cos(a)*radius, sin(a)*radius, sin(i*3.0+t*3.8)*radius*.76);
                gain = (.35 + p) * smoothstep(0.0,.15,p);
            } else if (stage == 1) {
                // Frost has three interwoven needles. Combustion trails shed wider turbulent curls.
                a += age*8.0 + t*(school == 1 ? 7.5 : 4.8);
                radius = (.065+seed*.085) * (1.0-t);
                if (school == 0) radius += .06*sin(t*17.0+age*12.0+i);
                if (school == 2) radius *= 1.6;
                if (school == 3) radius *= 0.44;
                width = (i<1.0 ? .119 : .043)*(1.0-t);
                if (i<1.0) radius = 0.0;
                pos = vec3(cos(a)*radius,sin(a)*radius,t*(1.4+seed*1.2));
                gain = (1.0-t) * smoothstep(0.0,.065,age);
                if (i >= 5.) {
                    // Shreds split from the wake and slow relative to the leading core.
                    float life = fract(age*(1.8+seed*.85)+i*.618);
                    float u = life+.09*t;
                    a = i*2.4+life*1.15;
                    radius = (.12+.57*u)*(.53+.65*seed);
                    pos = vec3(cos(a)*radius,sin(a)*radius,u*(1.2+seed*2.25));
                    width = (.012+.021*seed)*sin(t*3.14159)*(1.-life);
                    gain = sin(life*3.14159);
                }
            } else {
                // The prompt core is followed by a slower spray falling back towards the floor.
                float q = clamp((p-.12*seed)*1.17,0.0,1.0);
                float f = max(0.0,q-t*(.07+seed*.19));
                float launch = 1.0-pow(1.0-f,3.0);
                radius = launch*(.35+1.1*seed);
                float h = f*(1.2+rand(i+72.0)*2.2)-3.15*f*f;
                if (school == 1) { h = launch*(.3+seed*1.35); radius *= .68; }
                if (school == 2) { a += f*2.9; h *= .62; }
                if (school == 3) { h *= .45; radius *= 1.27; }
                width = (school == 1 ? .105 : .033) * (1.0-q) * sin(t*3.14159);
                if (i<6.0) {
                    radius = f*5.2;
                    h = .045;
                    width = .11*(1.0-q);
                    a += .19*t;
                }
                pos = vec3(cos(a)*radius,h,sin(a)*radius);
                gain = (1.0-q)*smoothstep(0.0,.055,q);
            }
            vec3 tangent = stage == 2 ? vec3(-sin(a),.35,cos(a)) : vec3(cos(a),sin(a),.35);
            VERTEX = pos + s*width*tangent;
        }
        void fragment() {
            float edge = max(0.,1.0-abs(UV.y));
            float heat = pow(edge,4.0);
            float texture_grain = .82+.18*sin(seed*47.0+UV.x*25.0-age*19.0);
            ALBEDO = mix(tint.rgb,vec3(1.0),heat*.21)*(1.72+1.4*heat);
            ALPHA = gain*edge*texture_grain;
        }
        """;

    public static Color Element(int kit) => kit switch
    {
        116 or 120 or 122 or 403 or 13748 => new Color("65dfff"),
        133 or 2948 or 11366 or 2120 => new Color("ff682a"),
        845 or 15580 or 15589 or 2643 or 19434 => new Color("ffcb74"),
        _ => new Color("a986ff")
    };

    private static Shader? _groundShader;
    private static PlaneMesh? _plane;
    public static MeshInstance3D Ground(Node3D owner, Color tint, float radius, float seconds, bool gathering)
    {
        _plane ??= new PlaneMesh { Size=Vector2.One*2 };
        _groundShader ??= GD.Load<Shader>("res://shaders/spell_ground.gdshader");
        var mat=new ShaderMaterial { Shader=_groundShader };
        mat.SetShaderParameter("tint",tint);
        mat.SetShaderParameter("seconds",seconds);
        mat.SetShaderParameter("gathering",gathering);
        mat.SetShaderParameter("frost",tint.B>tint.R && tint.G>tint.R);
        mat.SetShaderParameter("shadow",tint.B>tint.R && tint.G<=tint.R);
        var floor=new SpellMotion { _stage=Stage.Ground, _duration=seconds, _surface=mat, Mesh=_plane, MaterialOverride=mat, Scale=Vector3.One*radius,
            Position=Vector3.Up*.085f, CastShadow=ShadowCastingSetting.Off };
        owner.AddChild(floor);
        return floor;
    }

    public static void Gather(Node3D caster, Vector3 origin, Color color, float time, float scale)
        => Create(caster,origin,color,Stage.Gather,time,scale);
    public static void Wake(Node3D projectile,Color color,float scale)
        => Create(projectile,Vector3.Zero,color,Stage.Wake,1,scale);
    public static void Impact(Node3D world,Vector3 point,Color color,float scale)
        => Create(world,world.ToLocal(point),color,Stage.Impact,.51f,scale);

    private static void Create(Node3D parent, Vector3 local, Color color, Stage stage, float seconds, float size)
    {
        _shader ??= new Shader { Code = Code };
        var surface = new ShaderMaterial { Shader = _shader };
        surface.SetShaderParameter("age",0f);
        surface.SetShaderParameter("tint",color);
        surface.SetShaderParameter("seconds",Math.Max(.03f,seconds));
        surface.SetShaderParameter("stage",(int)stage);
        surface.SetShaderParameter("school",color.B > color.R ? (color.G > color.R ? 1 : 2) : color.G > .65f ? 3 : 0);
        var fx = new SpellMotion
        {
            _stage=stage, _duration=seconds, _surface=surface, Mesh=Strands(stage), MaterialOverride=surface,
            Position=local, Scale=Vector3.One*size, CastShadow=ShadowCastingSetting.Off,
            CustomAabb=new Aabb(-Vector3.One*6, Vector3.One*12)
        };
        parent.AddChild(fx);
        if (stage != Stage.Impact || size < .9f) return;
        fx._energy = 2.4f;
        fx._flash = new OmniLight3D { LightColor=color, LightEnergy=fx._energy, OmniRange=3.8f*size,
            ShadowEnabled=false, Position=Vector3.Up*.35f };
        fx.AddChild(fx._flash);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_stage != Stage.Wake && _age >= _duration) { QueueFree(); return; }
        _surface.SetShaderParameter("age", _age);
        if (_flash != null) _flash.LightEnergy = _energy * Mathf.Exp(-_age*15);
    }
}
