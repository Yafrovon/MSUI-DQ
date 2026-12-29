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
        Shards, Fracture, Needle, Cross, Flare, Motes, Ring, Furnace, Thunder,
        Trap, Sweep, DialRim, DialCore
    }
    private enum Art { Stone, Edge, Glass, Gold, Rune, Flare, Eclipse, Corona, Feather, Crack, Ember, Silk, Flame, Sigil, Tooth, Glyph, Void, Bolt }
    /// <summary>DEC-102. What a hand could knock on. These write depth and take light; the rest is glow.</summary>
    private static bool Solid(Art art) => art is Art.Stone or Art.Edge or Art.Glass or Art.Gold or Art.Tooth or Art.Glyph or Art.Void;
    internal const string SolidSurface = "solid";
    private static readonly Dictionary<Part,ArrayMesh> Cache = new();
    private static readonly Dictionary<int,ArrayMesh> Crests = new();
    internal static void Clear() { Cache.Clear(); Crests.Clear(); }

    /// <summary>DEC-095. Overlapping flame sheets on a unit arc about -Z. The wave scales X and Z only, so it stays under a jump.</summary>
    internal static ArrayMesh Crest(int degrees)
    {
        if (Crests.TryGetValue(degrees,out var mesh)) return mesh;
        var b=new ConjurationMesh();
        float span=Mathf.DegToRad(Math.Clamp(degrees,10,360));
        int sheets=Math.Max(4,(int)(span/Tau*44));
        for(int i=0;i<sheets;i++)
        {
            float a=-PI/2+(-.5f+(i+.5f)/sheets)*span;
            b._phase=(i*7%sheets)/(float)sheets;
            var d=Radial(a);
            b.Card(d+Up*.5f,d.Cross(Up)*(span/sheets*1.05f),Up*.52f,Art.Flame);
        }
        return Crests[degrees]=b.Bake("Crest "+degrees);
    }
    internal static ArrayMesh Get(Part key)
    {
        if (Cache.TryGetValue(key,out var mesh)) return mesh;
        var b = new ConjurationMesh();
        b.Build(key);
        return Cache[key] = b.Bake(key.ToString());
    }
    private ArrayMesh Bake(string name)
    {
        var mesh = new ArrayMesh { ResourceName = "Conjuration " + name };
        foreach (var half in new[] { _solid, _glow })
        {
            if (half.Points.Count == 0) continue;
            var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = half.Points.ToArray();
            data[(int)Mesh.ArrayType.Normal] = half.Normals.ToArray();
            data[(int)Mesh.ArrayType.TexUV] = half.Uv.ToArray();
            data[(int)Mesh.ArrayType.TexUV2] = half.Control.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
            mesh.SurfaceSetName(mesh.GetSurfaceCount()-1, half == _solid ? SolidSurface : "glow");
        }
        return mesh;
    }

    private sealed class Half { public readonly List<Vector3> Points = new(), Normals = new(); public readonly List<Vector2> Uv = new(), Control = new(); }
    private readonly Half _solid = new(), _glow = new();
    private float _phase;
    private void Face(Vector3 a,Vector3 b,Vector3 c,Art art,Vector2 u,Vector2 v,Vector2 w)
    {
        var n=(b-a).Cross(c-a).Normalized();
        Round(a,b,c,n,n,n,art,u,v,w);
    }
    // The same, with a normal at each corner, for anything that is meant to look turned or grown and not cut.
    private void Round(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Art art,Vector2 u,Vector2 v,Vector2 w)
    {
        var half=Solid(art)?_solid:_glow;
        void Point(Vector3 p,Vector3 n,Vector2 t)
        {
            half.Points.Add(p); half.Normals.Add(n); half.Uv.Add(t); half.Control.Add(new((int)art,_phase));
        }
        Point(a,na,u);Point(b,nb,v);Point(c,nc,w);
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
        if ((b-a).LengthSquared()<1e-8f) return;
        var n = (b-a).Normalized();
        var side = n.Cross(Abs(n.Z)>.96f ? Up : Back).Normalized()*width;
        var depth = side.Cross(n);
        if (!Solid(art)) { Quad(a-side,b-side,b+side,a+side,art); Quad(a-depth,b-depth,b+depth,a+depth,art); return; }
        // A rod with six sides, so a line keeps its body from every angle.
        for(int i=0;i<6;i++)
        {
            Vector3 p=side*Cos(Tau*i/6)+depth*Sin(Tau*i/6),q=side*Cos(Tau*(i+1)/6)+depth*Sin(Tau*(i+1)/6);
            Vector3 np=p.Normalized(),nq=q.Normalized();
            Round(a+p,b+p,b+q,np,np,nq,art,new(0,0),new(1,0),new(1,1));
            Round(a+p,b+q,a+q,np,nq,nq,art,new(0,0),new(1,1),new(0,1));
        }
    }

    /// <summary>A bar with a rectangular body: half widths across and along up.</summary>
    private void Bar(Vector3 a,Vector3 b,float width,float height,Vector3 up,Art art)
    {
        var n=(b-a).Normalized();var x=n.Cross(up).Normalized()*width;var y=up.Normalized()*height;
        Quad(a-x+y,b-x+y,b+x+y,a+x+y,art);Quad(a-x-y,b-x-y,b+x-y,a+x-y,art);
        Quad(a-x-y,b-x-y,b-x+y,a-x+y,art);Quad(a+x-y,b+x-y,b+x+y,a+x+y,art);
        Quad(a-x-y,a+x-y,a+x+y,a-x+y,art);Quad(b-x-y,b+x-y,b+x+y,b-x+y,art);
    }

    /// <summary>A turned ring: a bevelled slab with an inside, an outside and a depth.</summary>
    private void Band(Vector3 center,float inner,float outer,float depth,Art art,int steps=72)
    {
        float e=Min((outer-inner)*.22f,depth*.6f);
        Vector2[] cut={new(inner+e,-depth),new(outer-e,-depth),new(outer,-depth+e),new(outer,depth-e),new(outer-e,depth),new(inner+e,depth),new(inner,depth-e),new(inner,-depth+e)};
        for(int k=0;k<8;k++)
        {
            Vector2 p=cut[k],q=cut[(k+1)%8],edge=(q-p).Normalized();var out2=new Vector2(edge.Y,-edge.X);
            for(int i=0;i<steps;i++)
            {
                float s=i/(float)steps,t=(i+1f)/steps;Vector3 ds=Polar(s*Tau),dt=Polar(t*Tau);
                Vector3 ns=ds*out2.X+Back*out2.Y,nt=dt*out2.X+Back*out2.Y;
                Vector3 a=center+ds*p.X+Back*p.Y,b=center+dt*p.X+Back*p.Y,c=center+dt*q.X+Back*q.Y,d=center+ds*q.X+Back*q.Y;
                Round(a,b,c,ns,nt,nt,art,new(s,0),new(t,0),new(t,1));Round(a,c,d,ns,nt,ns,art,new(s,0),new(t,1),new(s,1));
            }
        }
    }

    // Strokes of a rune in a unit box, x along the ring and y outward. Raised off both faces of the ring.
    private static readonly (float,float,float,float)[][] Strokes={
        new[]{(0f,-1f,0f,1f),(0f,.9f,.7f,.2f),(0f,.2f,.7f,-.4f)}, new[]{(-.6f,-1f,-.6f,1f),(.6f,-1f,.6f,1f),(-.6f,.5f,.6f,-.4f)},
        new[]{(0f,-1f,0f,1f),(-.7f,.4f,.7f,-.4f)}, new[]{(-.6f,-1f,.6f,1f),(.6f,-1f,-.6f,1f)}, new[]{(-.5f,-1f,-.5f,1f),(-.5f,1f,.5f,.5f),(-.5f,.2f,.5f,-.3f)},
        new[]{(0f,-1f,0f,1f),(-.6f,1f,0f,.3f),(.6f,1f,0f,.3f)}, new[]{(-.6f,-.6f,0f,.9f),(0f,.9f,.6f,-.6f),(-.3f,-.1f,.3f,-.1f)}, new[]{(-.5f,1f,.5f,.3f),(.5f,.3f,-.5f,-.3f),(-.5f,-.3f,.5f,-1f)} };
    private void Runes(Vector3 center,float radius,float size,float depth,int count)
    {
        for(int i=0;i<count;i++)
        {
            float a=Tau*i/count;Vector3 y=Polar(a)*size,x=Polar(a-PI/2)*size*.72f,at=center+Polar(a)*radius;
            foreach(var (x1,y1,x2,y2) in Strokes[(i*5+count)%Strokes.Length])
            foreach(float side in new[]{-1f,1f})
                Bar(at+x*x1+y*y1+Back*side*depth,at+x*x2+y*y2+Back*side*depth,size*.15f,size*.24f,Back*side,Art.Glyph);
        }
    }

    /// <summary>A tooth grown from a to b, bending toward bend, thick at the gum and round all the way.</summary>
    private void Fang(Vector3 a,Vector3 b,Vector3 bend,float width,int sides=12,int rings=12)
    {
        Vector3 mid=a.Lerp(b,.5f)+bend;
        Vector3 At(float t)=>a*(1-t)*(1-t)+mid*2*t*(1-t)+b*t*t;
        Vector3 Way(float t)=>((mid-a)*(1-t)+(b-mid)*t).Normalized();
        float Wide(float t)=>width*Pow(Max(0,1-t),.72f)*(1+.16f*Exp(-t*t*60));
        (Vector3 at,Vector3 n) P(float t,int i)
        {
            Vector3 w=Way(t),x=w.Cross(Abs(w.Z)>.95f?Up:Back).Normalized(),y=x.Cross(w);
            float f=Tau*i/sides;var r=x*Cos(f)*.82f+y*Sin(f);
            return (At(t)+r*Wide(t),(x*Cos(f)/.82f+y*Sin(f)+w*.3f).Normalized());
        }
        for(int k=0;k<rings;k++)
        for(int i=0;i<sides;i++)
        {
            float s=k/(float)rings,t=(k+1f)/rings,u=i/(float)sides,v=(i+1f)/sides;
            var (p1,n1)=P(s,i);var (p2,n2)=P(s,i+1);var (p3,n3)=P(t,i+1);var (p4,n4)=P(t,i);
            Round(p1,p2,p3,n1,n2,n3,Art.Tooth,new(u,s),new(v,s),new(v,t));
            Round(p1,p3,p4,n1,n3,n4,Art.Tooth,new(u,s),new(v,t),new(u,t));
        }
    }

    private void Ball(Vector3 center,float radius,Art art)
    {
        const int across=32,down=18;
        Vector3 P(int i,int k)=>new Vector3(Sin(PI*k/down)*Cos(Tau*i/across),Cos(PI*k/down),Sin(PI*k/down)*Sin(Tau*i/across));
        for(int k=0;k<down;k++)
        for(int i=0;i<across;i++)
        {
            Vector3 a=P(i,k),b=P(i+1,k),c=P(i+1,k+1),d=P(i,k+1);
            Round(center+a*radius,center+b*radius,center+c*radius,a,b,c,art,Vector2.Zero,Vector2.Right,Vector2.One);
            Round(center+a*radius,center+c*radius,center+d*radius,a,c,d,art,Vector2.Zero,Vector2.One,Vector2.Down);
        }
    }

    // A turned tube. The glowing arts keep two crossed bands, which hold the profile of a ring edge-on.
    private void Hoop(Vector3 center,Vector3 x,Vector3 y,float width,Art art,
        float start=0,float span=Tau,int steps=64)
    {
        var normal=x.Cross(y).Normalized()*width*.65f;
        Vector3 D(float t) => x*Cos(t)+y*Sin(t);
        if(Solid(art))
        {
            var face=x.Cross(y).Normalized();float thick=Max(width,.015f);const int sides=8;
            (Vector3 at,Vector3 n) P(float t,int k)
            {
                var d=D(t);var n=d.Normalized()*Cos(Tau*k/sides)+face*Sin(Tau*k/sides);
                return (center+d+n*thick,n);
            }
            for(int j=0;j<steps;j++)
            for(int k=0;k<sides;k++)
            {
                float s=j/(float)steps,t=(j+1f)/steps;
                var (a,na)=P(start+span*s,k);var (b,nb)=P(start+span*t,k);var (c,nc)=P(start+span*t,k+1);var (d,nd)=P(start+span*s,k+1);
                Round(a,b,c,na,nb,nc,art,new(s,0),new(t,0),new(t,1));Round(a,c,d,na,nc,nd,art,new(s,0),new(t,1),new(s,1));
            }
            return;
        }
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
                // An instrument in three depths: a heavy numbered rim, a gold train behind it, a bright one before it.
                Band(Zero,.8f,1.02f,.085f,Art.Stone);
                Runes(Zero,.91f,.058f,.093f,24);
                Hoop(Back*.05f,Right*1.03f,Up*1.03f,.026f,Art.Edge);
                Band(Forward*.2f,.62f,.7f,.05f,Art.Gold,48);
                for(int j=0;j<36;j++)Bar(Forward*.2f+Polar(Tau*j/36)*.69f,Forward*.2f+Polar(Tau*j/36)*.77f,.026f,.05f,Back,Art.Gold);
                Hoop(Back*.2f,Right*.55f,Up*.55f,.03f,Art.Edge);
                for(int j=0;j<4;j++){var d=Polar(Tau*(j+.5f)/4);Line(Back*.2f+d*.55f,Zero+d*.82f,.022f,Art.Gold);Line(Back*.2f+d*.55f,Forward*.2f+d*.63f,.022f,Art.Gold);}
                for (int j=0;j<24;j++)
                {
                    var d=Polar(Tau*j/24);
                    float tip=j%6==0?1.54f:j%2==0?1.31f:1.12f;
                    Jewel(d*.97f,d*tip,j%6==0?.095f:j%2==0?.064f:.032f,part==Part.Sun?Art.Gold:Art.Glass,.29f);
                    if(j%6==0)Card(d*1.17f,Right*.32f,Up*.32f,Art.Flare);
                }
                if(part==Part.Sun) Card(Zero,Right*.86f,Up*.86f,Art.Flare);
                break;
            case Part.Orbit:
                Hoop(Zero,Right,Up,.024f,Art.Edge);
                for (int i=0;i<3;i++)
                {
                    var c=Polar(i*Tau/3);
                    Jewel(c-Up*.132f,c+Up*.132f,.112f,Art.Gold);
                    Card(c,Right*.34f,Up*.34f,Art.Flare);
                }
                break;
            case Part.Seal:
            case Part.Halo:
                Band(Zero,.79f,.97f,.11f,Art.Stone);
                Runes(Zero,.88f,.06f,.117f,20);
                foreach(float side in new[]{-.075f,.075f})Hoop(Back*side,Right*1.0f,Up*1.0f,.03f,Art.Edge);
                Hoop(Zero,Right*.74f,Up*.74f,.045f,Art.Gold);
                for(int i=0;i<8;i++)
                {
                    var d=Polar(Tau*i/8);
                    Jewel(d*.69f,d*1.09f,.062f,Art.Gold);
                    if(part==Part.Seal)Line(d*.74f+Back*(i%2==0?.05f:-.05f),Polar(Tau*(i+3)/8)*.74f+Back*(i%2==0?.05f:-.05f),.019f,Art.Edge);
                }
                break;
            case Part.Moon:
                Card(Zero,Right*1.56f,Up*1.56f,Art.Corona);
                Ball(Zero,.95f,Art.Void);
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
                // A horseshoe jaw that comes forward out of the dark. Every tooth is round, grown from the bone and hooked inward.
                Vector3 Gum(float t)=>Right*(1.24f*Sin(t))+Back*(.98f*Cos(t)-.42f)+Up*(.2f*t*t*.45f);
                for(int i=0;i<30;i++)
                {
                    float s=Mathf.Lerp(-1.62f,1.62f,i/30f),t=Mathf.Lerp(-1.62f,1.62f,(i+1)/30f);
                    for(int k=0;k<10;k++)
                    {
                        (Vector3,Vector3) P(float at,int j)
                        {
                            Vector3 o=(Right*Sin(at)+Back*Cos(at)).Normalized(),n=o*Cos(Tau*j/10)+Up*Sin(Tau*j/10);
                            float r=.15f+.025f*Sin(at*22);
                            return (Gum(at)+Up*.13f+(o*Cos(Tau*j/10)*.85f+Up*Sin(Tau*j/10)*1.1f)*r,n);
                        }
                        var (p1,n1)=P(s,k);var (p2,n2)=P(t,k);var (p3,n3)=P(t,k+1);var (p4,n4)=P(s,k+1);
                        Round(p1,p2,p3,n1,n2,n3,Art.Stone,Vector2.Zero,Vector2.Right,Vector2.One);
                        Round(p1,p3,p4,n1,n3,n4,Art.Stone,Vector2.Zero,Vector2.One,Vector2.Down);
                    }
                }
                for(int i=-6;i<=6;i++)
                {
                    _phase=(i+6)/13f;
                    float at=i*.235f;var c=Gum(at);Vector3 o=(Right*Sin(at)+Back*Cos(at)).Normalized();
                    bool canine=Abs(i)==2;
                    float length=canine?1.24f:Abs(i)<2?.5f:.66f-.05f*Abs(i);
                    Fang(c+Up*.1f+o*.02f,c+Down*length-o*(canine?.3f:.12f),o*(canine?.3f:.12f),canine?.17f:.115f);
                }
                Card(Up*.1f+Back*.3f,Right*.9f,Up*.35f,Art.Flare);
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
                        Line(P(k),P(k+1),.023f,Art.Bolt);
                        if(k%4==2) Line(P(k),P(k)+Polar(k)*.33f,.012f,Art.Bolt);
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
                // The storm's seal, wrought: a double diamond frame with a bolt standing out of it.
                for(int i=0;i<4;i++)
                {
                    Vector3 d=Polar(Tau*i/4),e=Polar(Tau*(i+1)/4),face=Back;
                    Bar(d*.93f,e*.93f,.045f,.075f,face,Art.Stone);Bar(d*.74f+Back*.1f,e*.74f+Back*.1f,.02f,.03f,face,Art.Edge);
                    Jewel(d*.82f,d*1.2f,.09f,Art.Gold);
                }
                Vector3[] zig={new(.24f,.66f,.13f),new(-.2f,.02f,.16f),new(.16f,.06f,.16f),new(-.24f,-.66f,.13f)};
                for(int i=0;i<3;i++)Bar(zig[i],zig[i+1],i==1?.05f:.075f,.07f,Back,Art.Glyph);
                Card(Zero,Right*.8f,Up*.8f,Art.Flare);break;
            case Part.Ring:
                Hoop(Zero,Right,Up,.034f,Art.Edge);break;
            // DEC-102. The gun's rune circle, in two halves that turn against each other at different depths.
            case Part.DialRim:
                Band(Zero,.79f,.95f,.05f,Art.Stone,56);
                Runes(Zero,.87f,.056f,.057f,16);
                Hoop(Zero,Right*.97f,Up*.97f,.026f,Art.Edge,steps:56);
                for(int i=0;i<8;i++)Jewel(Polar(Tau*i/8)*.95f,Polar(Tau*i/8)*(i%2==0?1.2f:1.09f),i%2==0?.05f:.032f,Art.Edge,.3f);
                break;
            case Part.DialCore:
                Hoop(Zero,Right*.62f,Up*.62f,.03f,Art.Edge,steps:48);
                Band(Forward*.06f,.5f,.57f,.03f,Art.Gold,40);
                for(int i=0;i<24;i++)Bar(Forward*.06f+Polar(Tau*i/24)*.565f,Forward*.06f+Polar(Tau*i/24)*.61f,.022f,.03f,Back,Art.Gold);
                for(int i=0;i<6;i++)
                {
                    // Iris blades leaning into the bore.
                    Vector3 d=Polar(Tau*i/6),e=Polar(Tau*i/6+.95f);
                    Jewel(d*.52f,e*.27f+Back*.16f,.06f,Art.Glass,.35f);
                }
                break;
            case Part.Trap:
                // Half a hoop from +X round through +Z to -X, teeth up. Turned about X, two halves interlock.
                for(int i=0;i<20;i++)
                {
                    Vector3 P(int k,float r,float h)=>Radial(PI*k/20)*r+Up*h;
                    float u=i/20f,v=(i+1)/20f;
                    Quad(P(i,1,0),P(i+1,1,0),P(i+1,1,.09f),P(i,1,.09f),Art.Stone,u*5,v*5);
                    Quad(P(i,.91f,0),P(i+1,.91f,0),P(i+1,.91f,.09f),P(i,.91f,.09f),Art.Stone,u*5,v*5);
                    Quad(P(i,.91f,.09f),P(i+1,.91f,.09f),P(i+1,1,.09f),P(i,1,.09f),Art.Gold,u,v);
                    Line(P(i,1.01f,.045f),P(i+1,1.01f,.045f),.016f,Art.Edge);
                }
                for(int i=0;i<9;i++)
                {
                    var d=Radial(PI*(i+.5f)/9);
                    float h=.31f+(i%2)*.13f+(i is 1 or 7?.12f:0);
                    Jewel(d*.955f+Up*.05f,d*.8f+Up*h,.078f,Art.Glass,.2f);
                    Line(d*.96f+Up*.07f,d*.8f+Up*h,.018f,Art.Edge);
                    Card(d*.8f+Up*h,Right*.1f,Up*.1f,Art.Flare);
                }
                Jewel(Right*.9f+Up*.02f,Right*1.14f+Up*.02f,.1f,Art.Stone);
                Jewel(Left*.9f+Up*.02f,Left*1.14f+Up*.02f,.1f,Art.Stone);break;
            case Part.Sweep:
                for(int i=0;i<26;i++)
                {
                    float a=i/26f,b=(i+1)/26f;
                    Vector3 P(float t,float r)=>Radial(t*1.75f)*r+Up*.12f*Sin(t*5);
                    Quad(P(a,.62f),P(b,.62f),P(b,1),P(a,1),Art.Silk,1-a*.94f,1-b*.94f);
                }
                break;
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
