using Godot;
using static System.MathF;
using static Godot.Vector3;

namespace Fps.Client.Weapons;

// PRES-05 / DEC-088. Local +Z faces the viewer at the start of the windup.
// Build once per moving assembly, including its inlay. UV2 holds the surface
// recipe and the phase of a piece within the assembly, never an actor ID.
internal sealed class ConjurationMesh
{
    internal enum Part
    {
        Zodiac, Orbit, Sun, Halo, Seal, Moon, Chain, Jaw, Claw, Ice, Spires,
        Hammer, Axe, Blades, Wing, Flame, Coil, Arcs, Crystal, Mirror, Vortex,
        Shards, Fracture, Needle, Cross, Flare, Motes, Ring, Furnace, Thunder
    }
    private enum Art { Stone, Edge, Glass, Gold, Rune, Flare, Eclipse, Corona, Feather, Crack, Ember, Silk, Flame, Sigil }
    private static readonly Dictionary<Part,ArrayMesh> Cache = new();
    internal static void Clear() => Cache.Clear();
    internal static ArrayMesh Get(Part key)
    {
        if (Cache.TryGetValue(key,out var mesh)) return mesh;
        var b = new ConjurationMesh();
        b.Build(key);
        var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = b._points.ToArray();
        data[(int)Mesh.ArrayType.Normal] = b._normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV] = b._uv.ToArray();
        data[(int)Mesh.ArrayType.TexUV2] = b._control.ToArray();
        mesh = new ArrayMesh { ResourceName = "Conjuration " + key };
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        return Cache[key] = mesh;
    }

    private readonly List<Vector3> _points = new(), _normals = new();
    private readonly List<Vector2> _uv = new(), _control = new();
    private float _phase;
    private void Face(Vector3 a,Vector3 b,Vector3 c,Art art,Vector2 u,Vector2 v,Vector2 w)
    {
        var n=(b-a).Cross(c-a).Normalized();
        void Point(Vector3 p,Vector2 t)
        {
            _points.Add(p); _normals.Add(n); _uv.Add(t); _control.Add(new((int)art,_phase));
        }
        Point(a,u);Point(b,v);Point(c,w);
    }
    private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Art art,float lo=0,float hi=1)
    {
        Face(a,b,c,art,new(lo,0),new(hi,0),new(hi,1));
        Face(a,c,d,art,new(lo,0),new(hi,1),new(lo,1));
    }
    private void Card(Vector3 at,Vector3 x,Vector3 y,Art art) =>
        Quad(at-x-y,at+x-y,at+x+y,at-x+y,art);
    private static Vector3 Polar(float a) => Right*Cos(a)+Up*Sin(a);
    private static Vector3 Radial(float a) => Right*Cos(a)+Back*Sin(a);
    private void Line(Vector3 a, Vector3 b,float width,Art art)
    {
        var n = (b-a).Normalized();
        var side = n.Cross(Abs(n.Z)>.96f ? Up : Back).Normalized()*width;
        Quad(a-side,b-side,b+side,a+side,art);
    }

    // Two crossed bands retain the profile of a ring edge-on.
    private void Hoop(Vector3 center,Vector3 x,Vector3 y,float width,Art art,
        float start=0,float span=Tau,int steps=64)
    {
        var normal=x.Cross(y).Normalized()*width*.65f;
        Vector3 D(float t) => x*Cos(t)+y*Sin(t);
        for(int j=0;j<steps;j++)
        {
            float s=(float)j/steps,t=(j+1f)/steps;
            var p=D(start+span*s); var q=D(start+span*t);
            var a=center+p;var b=center+q;
            var u=p.Normalized()*width;var v=q.Normalized()*width;
            Quad(a-u,b-v,b+v,a+u,art,s,t);
            Quad(a-normal,b-normal,b+normal,a+normal,art,s,t);
        }
    }
    private void Jewel(Vector3 a,Vector3 b,float width,Art art,float ridge=.45f,int sides=5)
    {
        Vector3 axis=(b-a).Normalized(), root=a.Lerp(b,ridge);
        Vector3 x=axis.Cross(Abs(axis.Z)>.95f ? Up : Back).Normalized()*width,y=x.Cross(axis);
        Vector3 P(int i)=>root+x*Cos(Tau*i/sides)+y*Sin(Tau*i/sides);
        for (int i=0;i<sides;i++)
        {
            Face(a,P(i+1),P(i),art,new(.5f,0),new(1,ridge),new(0,ridge));
            Face(b,P(i),P(i+1),art,new(.5f,1),new(0,ridge),new(1,ridge));
        }
    }
    private void Block(Vector3 c,float w,float h,float depth,Art art)
    {
        Vector3 x=Right*w,y=Up*h,z=Back*depth;
        Card(c+z,x,y,art);Card(c-z,x,y,art);
        Card(c+x,y,z,art);Card(c-x,y,z,art);
        Card(c+y,x,z,art);Card(c-y,x,z,art);
    }
    private void Build(Part part)
    {
        switch (part)
        {
            case Part.Zodiac:
            case Part.Sun:
                Hoop(Zero,Right,Up,.022f,Art.Edge);
                Hoop(Zero,Right*.93f,Up*.93f,.012f,Art.Gold);
                for (int j=0;j<24;j++)
                {
                    var d=Polar(Tau*j/24);
                    float tip=j%6==0?1.54f:j%2==0?1.31f:1.12f;
                    Jewel(d*.91f,d*tip,j%2==0?.059f:.027f,part==Part.Sun?Art.Gold:Art.Glass,.29f);
                    if(j%6==0)Card(d*1.17f,Right*.32f,Up*.32f,Art.Flare);
                }
                if(part==Part.Sun) Card(Zero,Right*.86f,Up*.86f,Art.Flare);
                break;
            case Part.Orbit:
                Hoop(Zero,Right,Up,.018f,Art.Edge);
                for (int i=0;i<3;i++)
                {
                    var c=Polar(i*Tau/3);
                    Jewel(c-Up*.132f,c+Up*.132f,.112f,Art.Gold);
                    Card(c,Right*.34f,Up*.34f,Art.Flare);
                }
                break;
            case Part.Seal:
            case Part.Halo:
                Hoop(Zero,Right*.88f,Up*.88f,.095f,Art.Rune);
                Hoop(Zero,Right,Up,.011f,Art.Edge);
                Hoop(Zero,Right*.76f,Up*.76f,.012f,Art.Gold);
                for(int i=0;i<8;i++)
                {
                    var d=Polar(Tau*i/8);
                    Jewel(d*.69f,d*1.09f,.051f,Art.Gold);
                    if(part==Part.Seal)Line(d*.74f,Polar(Tau*(i+3)/8)*.74f,.008f,Art.Edge);
                }
                break;
            case Part.Moon:
                Card(Zero,Right*1.56f,Up*1.56f,Art.Corona);
                Card(Back*.012f,Right,Up,Art.Eclipse);
                break;
            case Part.Chain:
                for(int i=0;i<10;i++)
                {
                    float f=(i+.5f)/10;
                    _phase=f;
                    Vector3 c=Right*(f*2.35f)+Up*(.15f*Sin(PI*f));
                    var y=(i%2==0 ? Up : Up*.43f+Back*.9f);
                    Hoop(c,Right*.147f,y*.086f,.024f,Art.Glass,steps:14);
                    if(i%3==0)Card(c,Right*.14f,Up*.14f,Art.Flare);
                }
                break;
            case Part.Jaw:
                for(int i=-4;i<=4;i++)
                {
                    var c=Right*(i*.28f)+Back*(.46f-.05f*i*i)+Up*(.025f*i*i);
                    float length=Abs(i)==3 ? 1.05f : .49f+.12f*Cos(i*2.7f);
                    Jewel(c+Up*.17f,c-Vector3.Up*length+Right*(i*.037f),.155f,Art.Glass,.23f);
                    Line(c+Back*.14f,c+Down*length+Right*(i*.037f),.027f,Art.Edge);
                    Card(c,Right*.3f,Up*.2f,Art.Flare);
                }
                break;
            case Part.Claw:
                for(int i=-1;i<=1;i++)
                {
                    _phase=(i+1)*.16f;
                    var d=Polar(-.68f+i*.11f);
                    Card(Polar(.89f)*i*.28f+Back*.07f*i,d*1.72f,Polar(.89f)*.14f,Art.Silk);
                }
                break;
            case Part.Ice:
            case Part.Spires:
            case Part.Shards:
                bool broken=part==Part.Shards;
                int count=broken?26:13;
                for(int i=0;i<count;i++)
                {
                    _phase=(i*13%17)/17f;
                    var dir=Radial(Tau*i/count);
                    float h=.72f+.41f*Cos(2.7f*i)+.58f*_phase;
                    var c=dir*(.55f+.37f*_phase);
                    var tip=c+Up*h+dir*(.16f+.38f*_phase);
                    if(broken)
                    {
                        c=dir*(.6f+_phase)+Up*(.22f+h);
                        tip=c+dir*.22f+Up*.13f*Cos(i);
                    }
                    Jewel(c-Up*(broken?.06f:.18f),tip,broken?.055f:.17f+.08f*_phase,
                        part==Part.Spires?Art.Stone:Art.Glass,.28f);
                    if(!broken)Line(c+dir*.13f,tip,.024f,Art.Edge);
                    Card(tip,Right*.24f,Up*.24f,Art.Flare);
                }
                break;
            case Part.Hammer:
            case Part.Axe:
                Weapon(part==Part.Axe);break;
            case Part.Blades:
                for(int i=-3;i<=3;i++)
                {
                    _phase=Abs(i)*.18f;
                    var d=Polar(PI*.5f+i*.46f);
                    Jewel(d*.68f,d*1.68f,.151f,Art.Glass,.29f);
                    Line(d*.76f+Back*.1f,d*1.68f,.026f,Art.Edge);
                    Jewel(d*.43f,d*.82f,.059f,Art.Stone);
                    var cross=d.Cross(Back)*.22f;
                    Line(d*.78f-cross,d*.78f+cross,.038f,Art.Gold);
                }
                break;
            case Part.Wing:
            case Part.Flame:
                for(int i=0;i<14;i++)
                {
                    _phase=i/14f;
                    float t=i/13f;
                    Vector3 d=Polar(-.44f+t*1.27f);
                    Vector3 a=Right*(.07f+t*.72f)+Up*(t*t*.47f)+Back*(Sin(PI*t)*.34f);
                    Vector3 b=a+d*(.88f+1.29f*t);
                    Vector3 side=d.Cross(Back)*(.14f+t*.07f);
                    Quad(a-side,b-side,b+side,a+side,part==Part.Wing?Art.Feather:Art.Flame);
                    Line(a,b,.008f,Art.Gold);
                }
                break;
            case Part.Coil:
            case Part.Vortex:
                for(int j=0;j<3;j++)
                for(int i=0;i<44;i++)
                {
                    Vector3 P(float t)
                    {
                        float a=Tau*j/3+t*(part==Part.Coil?6.5f:1.85f);
                        return Radial(a)*(.92f+.17f*Sin(t*PI))+Up*(part==Part.Coil?1.76f*t:.17f*j+.22f*Sin(a));
                    }
                    float u=i/44f,v=(i+1)/44f;
                    Vector3 n=Up*.18f;
                    Quad(P(u)-n,P(v)-n,P(v)+n,P(u)+n,Art.Silk,u,v);
                    if(i==43)Jewel(P(u),P(1)*1.14f,.112f,Art.Gold);
                }
                break;
            case Part.Arcs:
                for(int i=0;i<6;i++)
                {
                    _phase=i/6f;
                    Vector3 P(int k)
                    {
                        float t=k/14f;
                        return Polar(i*Tau/6+t*.81f)*(.1f+1.42f*t)
                            + new Vector3(Sin(i*85+k*73),Cos(i*36+k*14),Sin(k*7+i))*.153f;
                    }
                    for(int k=0;k<14;k++)
                    {
                        Line(P(k),P(k+1),.023f,Art.Edge);
                        if(k%4==2) Line(P(k),P(k)+Polar(k)*.33f,.012f,Art.Edge);
                    }
                    Card(P(14),Right*.27f,Up*.27f,Art.Flare);
                }
                break;
            case Part.Crystal:
                Jewel(Down*.81f,Up*.81f,.535f,Art.Glass);
                Card(Zero,Right,Up,Art.Flare);break;
            case Part.Mirror:
                for (int j=0;j<3;j++)
                {
                    var at=Polar(Tau*j/3+PI/2);
                    Jewel(at-Up*.54f,at+Up*.54f,.25f,Art.Glass);
                    Line(at,Polar(Tau*(j+1)/3+PI/2),.022f,Art.Edge);
                    Card(at,Right*.39f,Up*.39f,Art.Flare);
                }
                break;
            case Part.Fracture:
                Card(Zero,Right,Up,Art.Crack);break;
            case Part.Needle:
                Jewel(Forward,Back*.84f,.215f,Art.Glass,.65f);
                for(int j=0;j<3;j++)
                {
                    var d=Polar(Tau*j/3);
                    Jewel(Forward*.15f+d*.12f,Back*.8f+d*.34f,.077f,Art.Glass);
                }
                Card(Zero,Right*.45f,Up*.45f,Art.Flare);break;
            case Part.Cross:
                Card(Zero,Right*1.76f,Up*.16f,Art.Silk);
                Card(Zero,Right*.13f,Up*.87f,Art.Silk);
                goto case Part.Flare;
            case Part.Flare:
                Card(Zero,Right,Up,Art.Flare);break;
            case Part.Motes:
                for(int i=0;i<62;i++)
                {
                    _phase=(i+.5f)/62;
                    Vector3 d=Radial(i*2.4f);
                    var at=d*(.68f+.7f*Abs(Sin(i*.3f)));
                    var side=Right*(.01f+.017f*Abs(Sin(i*7)));
                    Card(at,side,Up*(.028f+.058f*Abs(Sin(i*3))),Art.Ember);
                }
                break;
            case Part.Furnace:
                for(int i=0;i<5;i++)
                {
                    _phase=i/5f;
                    var d=Radial(Tau*i/5);
                    Card(d*.99f+Up*.99f,d.Cross(Up)*1.07f,Up*.98f+d*.18f,Art.Flame);
                }
                break;
            case Part.Thunder:
                Card(Zero,Right,Up,Art.Sigil);break;
            case Part.Ring:
                Hoop(Zero,Right,Up,.026f,Art.Edge);break;
        }
    }

    private void Weapon(bool axe)
    {
        // The grip is the origin. The shaft, guard and head grow together about it.
        Block(Up*.79f,.066f,1.19f,.074f,Art.Stone);
        for(int i=0;i<10;i++)
            Block(Up*(-.27f+i*.19f),.085f,.024f,.09f,Art.Gold);
        Jewel(Down*.57f,Down*.22f,.137f,Art.Glass);
        var c=Up*1.87f;
        Block(c,.3f,.39f,.26f,Art.Stone);
        Jewel(c+Down*.31f+Back*.28f,c+Up*.31f+Back*.28f,.176f,Art.Glass);
        for(int sign=-1;sign<=1;sign+=2)
        {
            var x=Right*sign;
            if(!axe)
            {
                Block(c+x*.57f,.29f,.34f,.29f,Art.Stone);
                Block(c+x*.88f,.065f,.44f,.36f,Art.Gold);
                Block(c+x*.97f,.035f,.37f,.31f,Art.Glass);
                Card(c+x*.55f+Back*.295f,x*.295f,Up*.32f,Art.Sigil);
                Line(c+x*.27f+Up*.32f+Back*.31f,c+x*.81f+Up*.32f+Back*.31f,.035f,Art.Edge);
            }
            else
            {
                for(int j=0;j<22;j++)
                {
                    Vector3 P(float u,float v)
                    {
                        float a=(u-.5f)*1.92f;
                        return c+x*(.16f+v*(.42f+.46f*Cos(a)))+Up*(.23f+.8f*v)*Sin(a)+Back*(.23f*(1-v));
                    }
                    float u=j/22f,v=(j+1)/22f;
                    Quad(P(u,0),P(v,0),P(v,.84f),P(u,.84f),Art.Stone,u,v);
                    Quad(P(u,.84f),P(v,.84f),P(v,1),P(u,1),Art.Gold,u,v);
                    Line(P(u,1),P(v,1),.032f,Art.Edge);
                    Line(P(u,.73f),P(v,.73f),.012f,Art.Gold);
                    var back=Forward*.13f;
                    Quad(P(u,1),P(v,1),P(v,1)+back,P(u,1)+back,Art.Stone,u,v);
                }
            }
        }
        Jewel(c+Up*.32f,c+Up*.87f,.15f,Art.Gold);
        Card(c+Back*.47f,Right*.31f,Up*.4f,Art.Sigil);
    }
}
