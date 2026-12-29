using Fps.Core.Enemies;
using Godot;
using static System.MathF;
using static Godot.Vector3;
using Part = Fps.Client.Weapons.ConjurationMesh.Part;

namespace Fps.Client.Weapons;

// DEC-088 / PRES-05. Inspired by the supplied Workshop's StudioSketch.Signatures,
// Conjurations and StudioSurfaces. All clocks are cosmetic. The brain owns the tell,
// the mover owns travel, and only simulation events can start a release or contact.
public partial class Conjuration : Node3D
{
    private enum Stage { Windup, Release, Flight, Contact, Mark, Spin, Crest }
    private static Shader? _shader;
    private readonly List<MeshInstance3D> _pieces = new();
    private ShaderMaterial _material = null!, _solid = null!;
    private static Shader? _relief;
    private OmniLight3D? _light;
    private SpellForm _form;
    private Stage _stage;
    private float _duration, _age, _height;
    private int _index;
    private bool _small;
    private float _reach, _strike, _full;
    private Vector3 _from;

    internal static void Prepare()
    {
        _shader ??= GD.Load<Shader>("res://shaders/conjuration.gdshader");
        _relief ??= GD.Load<Shader>("res://shaders/relief.gdshader");
        foreach (Part part in Enum.GetValues<Part>()) ConjurationMesh.Get(part);
    }

    internal static void ClearCache()
    {
        ConjurationMesh.Clear();
        _shader = _relief = null;
    }

    /// <summary>DEC-102. One set of pieces, whole and still, for the turntable.</summary>
    internal static Conjuration Study(Node3D parent,Color tint,params (ConjurationMesh.Part Part,Transform3D At)[] pieces)
    {
        var fx=Create(parent,Stage.Crest,SpellForm.None,tint,float.PositiveInfinity,true);
        foreach(var (part,at) in pieces){fx.Pose(part,at.Origin,at.Basis.Scale.X,at.Basis.Orthonormalized());}
        foreach(var half in new[]{fx._material,fx._solid}){half.SetShaderParameter("progress",.5f);half.SetShaderParameter("opacity",1f);half.SetShaderParameter("clock",1.3f);}
        fx.SetProcess(false);
        return fx;
    }

    private static Basis Facing(Vector3 dir) => dir.X*dir.X+dir.Z*dir.Z < .001f ?
        Basis.Identity : Basis.LookingAt((dir with {Y=0}).Normalized(),Up,true);

    public static void Cast(Node3D owner, EnemyAttack a, Vector3 feet, Vector3 aim, float eye, bool boss)
    {
        if (a.Signature == SpellForm.None) return;
        var fx = Create(owner,Stage.Windup,a.Signature,new Color(a.AccentColor),a.TellSeconds,!boss);
        float size=boss ? Math.Clamp(.83f+eye*.2f,1.06f,2.43f) : .49f;
        fx._height=eye/size;
        fx.GlobalTransform=new Transform3D(Facing(aim).Scaled(One*size),feet);
        fx.Animate();
    }

    public static void Release(Node3D root, EnemyAttack a, Vector3 feet,Vector3 aim,float eye,bool boss)
    {
        if (a.Signature == SpellForm.None) return;
        bool ground=!a.IsProjectile && !a.IsMark && a.Signature is not SpellForm.Lash;
        float size=boss ? Math.Clamp(.83f+eye*.2f,1.06f,2.43f) : .49f;
        var fx=Create(root,ground?Stage.Contact:Stage.Release,a.Signature,new Color(a.AccentColor),
            ground?.78f:.44f,!boss);
        fx._height=eye/size;
        fx.GlobalTransform=new Transform3D(Facing(aim).Scaled(One*size),feet);
        fx.Animate();
    }

    /// <summary>The player's own missile (own) starts at arm's length, so it grows over its first yards.</summary>
    public static void Fly(Node3D mover,SpellForm form,Color color,float size,bool small,bool own=false)
    {
        if(form==SpellForm.None) return;
        var fx=Create(mover,Stage.Flight,form,color,float.PositiveInfinity,small);
        fx.Scale=One*size;
        if(own){fx._full=size;fx._from=mover.GlobalPosition;fx._solid.SetShaderParameter("near_fade",0f);fx.Scale=One*size*.1f;}
        fx.Animate();
    }

    /// <summary>DEC-094/095. A floor mark and its strike in one continuous motion. The radius is the hit radius.</summary>
    public static void Mark(Node3D mark,SpellForm form,Color color,float radius,float seconds,float after)
    {
        if(form==SpellForm.None) return;
        var fx=Create(mark,Stage.Mark,form,color,seconds+after,false);
        fx._reach=radius;fx._strike=seconds;
        fx.Position=Up*.03f;
        fx.Animate();
    }

    /// <summary>DEC-095. Chains that swing for as long as the spin hits, out to exactly its reach.</summary>
    public static void Spin(Node3D owner,Color color,float reach,float seconds,float height)
    {
        var fx=Create(owner,Stage.Spin,SpellForm.Lash,color,seconds,false);
        fx._reach=reach;fx._height=height;
        fx.Animate();
    }

    /// <summary>A standing ridge of flame for a boss's ground wave, lower than a jump. The wave scales it.</summary>
    public static Node3D Crest(Node3D wave,Color color,float arcDegrees,float seconds)
    {
        var fx=Create(wave,Stage.Crest,SpellForm.None,color,seconds,true);
        fx.AddChild(new MeshInstance3D { Mesh=ConjurationMesh.Crest((int)arcDegrees),MaterialOverride=fx._material,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,ExtraCullMargin=4 });
        fx.Animate();
        return fx;
    }

    public static void Hit(Node3D root,SpellForm form,Color color,Vector3 at,Vector3 normal,float size,bool fromFeet=false)
    {
        if(form==SpellForm.None) return;
        var fx=Create(root,Stage.Contact,form,color,size<.7f?.47f:.88f,size<.7f);
        // Erupt out of the struck plane. A wall or ceiling hit never acquires
        // a floating horizontal floor stamp. Roll faces the player's viewpoint.
        var toEye=(root.GetViewport().GetCamera3D()?.GlobalPosition ?? at+Back)-at;
        Vector3 up=normal.LengthSquared()>.01f ? normal.Normalized() : Up;
        var x=up.Cross(toEye).Normalized();
        if(x.LengthSquared()<.1f)x=up.Cross(Abs(up.Z)>.96f?Right:Back).Normalized();
        Basis orientation = form is SpellForm.Knives or SpellForm.Storm ?
            Facing(toEye) : new Basis(x,up,x.Cross(up));
        // A self-centred nova is seen from inside the crown. Keep the
        // prism tips below the player's sightline while preserving its spread.
        var scale=fromFeet ? new Vector3(size,.58f,size) : One*size;
        fx.GlobalTransform=new Transform3D(orientation.Scaled(scale),at+up*.05f);
        fx.Animate();
    }

    private static Conjuration Create(Node3D parent,Stage stage,SpellForm form,Color tint,float duration,bool small)
    {
        var mat=new ShaderMaterial { Shader=_shader };
        mat.SetShaderParameter("tint",tint);
        mat.SetShaderParameter("action",stage is Stage.Flight or Stage.Crest or Stage.Spin?2:stage is Stage.Windup or Stage.Mark?0:1);
        var solid=new ShaderMaterial { Shader=_relief ??= GD.Load<Shader>("res://shaders/relief.gdshader") };
        solid.SetShaderParameter("tint",tint);
        solid.SetShaderParameter("action",stage is Stage.Flight or Stage.Crest or Stage.Spin?2:stage is Stage.Windup or Stage.Mark?0:1);
        var fx=new Conjuration { _material=mat, _solid=solid, _form=form, _stage=stage, _duration=Max(.03f,duration), _small=small };
        parent.AddChild(fx);
        if(!small && stage is not (Stage.Flight or Stage.Crest))
        {
            fx._light=new OmniLight3D { LightColor=tint, OmniRange=6, ShadowEnabled=false };
            fx.AddChild(fx._light);
        }
        return fx;
    }

    // The assembly topology is fixed for a given form and stage. Animate the
    // same nodes in place. A six-chain cast has six meshes, not sixty links.
    private void Pose(Part part, Vector3 center, float size, Basis basis, int motion=0)
    {
        if(_index==_pieces.Count)
        {
            var mesh=ConjurationMesh.Get(part);
            var piece=new MeshInstance3D { Mesh=mesh,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin=2 };
            AddChild(piece);
            for(int i=0;i<mesh.GetSurfaceCount();i++)
                piece.SetSurfaceOverrideMaterial(i,mesh.SurfaceGetName(i)==ConjurationMesh.SolidSurface?_solid:_material);
            if(motion!=0) piece.SetInstanceShaderParameter("motion",motion);
            _pieces.Add(piece);
        }
        _pieces[_index++].Transform=new Transform3D(basis.Scaled(One*Max(.001f,size)),center);
    }
    private static Basis Z(float angle)=>new(Back,angle);
    private static Basis X(float angle)=>new(Right,angle);
    private static Basis Y(float angle)=>new(Up,angle);
    private static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    /// <summary>DEC-102. A dial square to the eye is a disc of paper. Hold it leaning, and let the lean wander.</summary>
    private static Basis Lean(float t)=>Y(.52f*Sin(t*2.3f+.7f))*X(-.36f+.2f*Sin(t*1.7f));

    public override void _Process(double delta)
    {
        _age+=(float)delta;
        if (_age>=_duration) { QueueFree(); return; }
        if(_full>0)Scale=One*_full*Math.Clamp(GlobalPosition.DistanceTo(_from)/6,.1f,1);
        Animate();
    }
    private void Animate()
    {
        _index=0;
        float p=Min(_age/_duration,1);
        float opacity=_stage switch
        {
            Stage.Windup=>Ease(p*5),
            Stage.Flight=>1,
            Stage.Mark=>_age<_strike?Ease(_age/_strike*6):1-Ease(((_age-_strike)/(_duration-_strike)-.3f)/.7f),
            Stage.Spin or Stage.Crest=>Ease(p*9)*(1-Ease((p-.86f)/.14f)),
            _=>1-Ease((p-.43f)/.57f)
        };
        foreach(var half in new[]{_material,_solid})
        {
            half.SetShaderParameter("clock",_age);
            half.SetShaderParameter("progress",p);
            half.SetShaderParameter("opacity",opacity);
        }
        if (_light!=null)
        {
            _light.Position=Up*(_stage is Stage.Contact or Stage.Mark?.85f:_height);
            _light.LightEnergy=_stage switch
            {
                Stage.Windup=>1.7f*Ease(p*2),
                Stage.Spin=>1.9f,
                Stage.Mark=>_age<_strike?.9f*_age/_strike:4.2f*Exp(-9*(_age-_strike)),
                _=>3.7f*Exp(-5*p)
            };
        }
        switch (_stage)
        {
            case Stage.Flight: Flight();break;
            case Stage.Contact: Contact(p);break;
            case Stage.Mark: Marked();break;
            case Stage.Spin: Spun(p);break;
            case Stage.Crest: break;
            default: Form(p,_stage==Stage.Release);break;
        }
    }

    private static Basis Hinge(float theta)=>X(-theta);
    private void Trap(Vector3 at,float size,float theta,Basis turn)
    {
        Pose(Part.Trap,at,size,turn*Hinge(theta));
        Pose(Part.Trap,at,size,turn*Y(PI)*Hinge(theta));
    }

    private void Marked()
    {
        float q=Min(_age/_strike,1),after=Max(0,(_age-_strike)/(_duration-_strike));
        float r=_reach;
        if(_form==SpellForm.Maw)
        {
            // Two iron half-hoops lie open on the floor, strain, and meet above whoever stayed.
            float strain=.1f+.2f*Ease(q*1.6f)+.018f*Sin(_age*47)*q;
            Trap(Up*.05f,r*(.55f+.45f*Ease(q*4.5f)),Mathf.Lerp(strain,1.47f,Ease((q-.87f)/.13f)),Y(.5f));
            Pose(Part.Fracture,Up*.045f,r*Ease(q*3.4f),X(-PI/2));
            Pose(Part.Motes,Up*.05f,r*.63f*Ease(q*3),Y(-q));
            Pose(Part.Cross,Up*r*.72f,after>0?r*.72f*(1-after):.001f,Basis.Identity);
            return;
        }
        // Stone lifts by its tips while the floor splits, then the whole crown is thrown up.
        float rise=after>0?Min(1,.36f+after*4.6f)*(1-Ease((after-.55f)/.45f)*.6f):.36f*q;
        _material.SetShaderParameter("progress",rise);_solid.SetShaderParameter("progress",rise);
        Pose(Part.Fracture,Up*.05f,r*(.35f+.75f*Ease(q*2.4f)),X(-PI/2));
        Pose(Part.Spires,Up*.04f,r*.79f,Y(.3f),2);
        Pose(Part.Motes,Up*.05f,r*.66f,Y(-q*.8f));
        Pose(Part.Furnace,Up*.02f,after>0?r*(.52f+.45f*after):r*.34f*Ease((q-.45f)*2),Y(-_age*1.7f));
        Pose(Part.Cross,Up*.7f,after>0?r*.6f*Max(0,1-after*2.4f):.001f,Basis.Identity);
    }

    private void Spun(float p)
    {
        float grown=Ease(p*7)*(1-.35f*Ease((p-.88f)/.12f));
        for(int i=0;i<3;i++)
        {
            Basis arm=Y(_age*Tau*1.35f+i*Tau/3)*Z(.05f*Sin(_age*9+i*2.1f));
            Vector3 root=Up*(_height+.12f*(i-1));
            Pose(Part.Chain,root,_reach*.94f/2.35f*grown,arm,5);
            Pose(Part.Sweep,root,_reach*grown,arm);
            Pose(Part.Crystal,root+arm*Right*_reach*.95f*grown,.5f*grown,arm*Z(PI/2));
        }
        Pose(Part.Motes,Up*.08f,_reach*.72f*grown,Y(_age*3.4f));
    }

    private void Form(float p,bool releasing)
    {
        float g=releasing?1-Ease(p):Ease(p*2.15f);
        float t=releasing?1+p*.5f:p;
        float bloom=releasing?1+.48f*Ease(p*2):.14f+.86f*g;
        float lift=_small?.2f:.73f;
        Vector3 c=Up*(_height+lift+.43f*g)+Back*.22f;
        Vector3 focus=Up*(_height-.13f)+Back*.42f;
        Vector3 high=c.Lerp(focus,releasing?.65f+.35f*Ease(p*1.6f):Ease((p-.77f)*4.35f)*.65f);
        float s=releasing?Max(.001f,g):bloom;
        if(!_small)
        {
            if (_form is SpellForm.Solar or SpellForm.Seraph or SpellForm.Mirror or SpellForm.Shackles or SpellForm.Eclipse)
                Pose(Part.Halo,Up*.09f,bloom*1.12f,X(-PI/2)*Z(t*.7f));
            if(_form is SpellForm.Kiln or SpellForm.Rift or SpellForm.Pinion or SpellForm.Hammer or SpellForm.Cleaver or SpellForm.Glacier)
                Pose(Part.Motes,Up*.14f,bloom*1.59f,Y(-t*.54f));
            if(_form is not (SpellForm.Fangs or SpellForm.Cleaver or SpellForm.Hammer or SpellForm.Vortex))
                Pose(Part.Flare,high,s*.78f,Basis.Identity);
        }
        switch(_form)
        {
            case SpellForm.Shackles:
                // Six strands converge and then pull three shackles tight.
                for(int i=0;i<6;i++)
                {
                    Basis axis=Z(i*Tau/6+t*.54f)*Y((i%2==0?1:-1)*.32f);
                    float gap=releasing?.12f+p*1.5f:1.08f-.98f*Ease((p-.13f)*1.23f);
                    Pose(Part.Chain,high+axis*Right*gap,s*.78f,axis,5);
                }
                for(int i=-1;i<=1;i++)
                    Pose(Part.Ring,high+Up*i*.24f*s,.8f*s,Z(t*1.58f)*X(.94f+i*.18f));
                break;
            case SpellForm.Eclipse:
                Pose(Part.Moon,high,s*1.12f,Z(-t));
                Pose(Part.Ring,high,s*1.48f,Z(.25f+t*.45f)*X(1.23f));
                Pose(Part.Cross,high+Back*.23f,1.8f*(releasing?1-p:Ease((p-.79f)*5)),Basis.Identity);
                break;
            case SpellForm.Glacier:
                Pose(Part.Ice,Up*.06f,1.42f*bloom,Y(.35f),2);
                Pose(Part.Crystal,high,.86f*s,Y(t*4));
                Pose(Part.Orbit,high,s*1.1f,Z(t*2)*X(1.18f));break;
            case SpellForm.Orrery:
                Pose(Part.Crystal,high,s,Y(t*4));
                Pose(Part.Zodiac,high,s,Lean(t)*Z(-t*.9f));
                for(int i=-1;i<=1;i+=2)
                    Pose(Part.Orbit,high,s*1.31f,Z(t*1.5f+i*.79f)*X(i*.95f)*Z(i*3.5f*t));
                break;
            case SpellForm.Hammer:
            case SpellForm.Cleaver:
                // Grip stays planted on the striking side as the head grows.
                float slam=Ease((t-.69f)/.31f);
                Basis swing=Y(-.46f+slam*.9f)*X(-.53f+.34f*g+slam*2.04f)*Z(-.49f+.31f*g);
                Vector3 grip=focus+Right*.37f;
                Pose(_form==SpellForm.Hammer?Part.Hammer:Part.Axe,grip,s*1.22f,swing);
                Pose(Part.Cross,grip+swing*Up*2.28f*s,s*.74f,Z(t*.23f));
                break;
            case SpellForm.Fangs:
                float gapY=1.04f+.19f*Sin(p*PI)-.87f*Ease((p-.72f)*3.57f);
                var maw=focus+Up*.54f+Back*.37f;
                // The skull behind the teeth swings a little, and the jaws hinge at the back instead of sliding.
                Basis skull=Y(.34f*Sin(t*3.3f+.5f));float hinge=.1f+.34f*Min(1,gapY);
                Pose(Part.Jaw,maw+Up*gapY,s,skull*X(-hinge));
                Pose(Part.Jaw,maw-Vector3.Up*gapY+skull*Back*.06f,s*.94f,skull*X(hinge)*Z(PI));break;
            case SpellForm.Solar:
                Pose(Part.Sun,high,s,Lean(t)*Z(t*.93f));
                Pose(Part.Halo,high,s*.5f,Lean(t+1.9f)*Y(.6f)*Z(-t*2.2f));
                for(int i=0;i<3;i++)
                    Pose(Part.Ring,Up*(_height*(.19f+i*.55f)+t*.35f),s*(1.24f-i*.17f),X(1.47f));
                break;
            case SpellForm.Seraph:
            case SpellForm.Pinion:
                for(int i=-1;i<=1;i+=2)
                {
                    var wings=Z(i*(.28f-.33f*t))*Y(i*(.7f-.9f*g+.22f*Sin(t*7)));
                    if(i<0)wings*=Y(PI);
                    Pose(_form==SpellForm.Seraph?Part.Wing:Part.Flame,
                        c+Right*i*.23f-Vector3.Up*.37f,s*.97f,wings,4);
                }
                Pose(_form==SpellForm.Seraph?Part.Sun:Part.Crystal,high,s*.61f,Lean(t)*Z(-t*1.3f));
                break;
            case SpellForm.Rift:
                Pose(Part.Spires,Up*.06f,1.71f*bloom,Y(.3f),2);
                Pose(Part.Fracture,Up*.1f,2.34f*bloom,X(PI/2));
                Pose(Part.Coil,Up*.08f,s*1.57f,Y(-t*2));break;
            case SpellForm.Kiln:
                Pose(Part.Fracture,Up*.081f,bloom*1.96f,X(-PI/2));
                Pose(Part.Furnace,Up*.04f,bloom*1.54f,Y(-t*1.4f));
                Pose(Part.Coil,Up*.07f,s*1.37f,Y(-t*3.7f));
                Pose(Part.Sun,high,s*1.15f,Lean(t)*Z(t*1.47f));
                Pose(Part.Vortex,high,s*1.31f,Z(-.42f)*Y(t*4));break;
            case SpellForm.Storm:
                Pose(Part.Thunder,high,s*1.2f,Y(.5f*Sin(t*3.1f))*X(-.2f)*Z(-.14f));
                Pose(Part.Arcs,high,s*1.27f,Z(t*2),6);
                Pose(Part.Mirror,high,s*.77f,Z(-t*1.3f));break;
            case SpellForm.Knives:
                Pose(Part.Blades,c,s*1.28f,Z(-.66f+.72f*t)*X(-.25f+t*.48f),4);break;
            case SpellForm.Vortex:
                Pose(Part.Vortex,Up*.74f,s*1.61f,Y(-t*5));
                Pose(Part.Vortex,Up*1.48f,s*1.33f,Z(.3f)*Y(t*7));break;
            case SpellForm.Mirror:
                Pose(Part.Mirror,high,s*1.12f,Z(t*1.92f));
                Pose(Part.Halo,high,s*.79f,Lean(t)*Z(-t*2));break;
            case SpellForm.Serpent:
                Pose(Part.Coil,Up*.06f,s*1.41f,Y(-t*4));
                Pose(Part.Arcs,high,s*.95f,Z(t),6);
                Pose(Part.Jaw,high+Up*.42f,s*.61f,Y(.4f*Sin(t*3))*X(-.25f));break;
            case SpellForm.Pack:
                // The kennel seal opens under him; the real hounds stand in it (SpectralHound).
                Pose(Part.Seal,Up*.07f,bloom*1.86f,X(-PI/2)*Z(t*.6f));
                Pose(Part.Furnace,Up*.03f,bloom*1.62f,Y(-t*1.1f));
                Pose(Part.Claw,high,s*1.16f,Z(-.96f),3);break;
            case SpellForm.Maw:
                float bite=.24f+1.2f*Pow(Abs(Sin(t*PI*2.5f)),3);
                Trap(high+Vector3.Down*.45f*s,s*.92f,releasing?1.46f:bite,Y(.25f)*X(.3f));
                Pose(Part.Ring,Up*.08f,bloom*1.3f,X(PI/2));break;
            case SpellForm.Lash:
                for(int i=0;i<3;i++)
                {
                    Basis arm=Y(t*t*11+i*Tau/3)*Z(-1.15f*(1-Ease((p-.2f)*1.4f)));
                    Vector3 hand=Up*_height*.8f;
                    Pose(Part.Chain,hand,s*.86f,arm,5);
                    Pose(Part.Crystal,hand+arm*Right*2.02f*s,.25f*s,arm*Z(PI/2));
                }
                break;
            case SpellForm.Howl:
                for(int i=0;i<4;i++)
                {
                    float u=(t*1.7f+i*.25f)%1;
                    Pose(Part.Ring,high+Back*(.2f+u*1.5f),s*(.3f+u*1.55f),Z(i*.7f));
                }
                Pose(Part.Halo,high,s*.62f,Lean(t)*Z(-t*1.4f));break;
        }
    }

    private void Flight()
    {
        float t=_age;
        if (_small)
        {
            Pose(Part.Needle,Zero,1,Z(t*5));
            return;
        }
        if(_form==SpellForm.Eclipse)
        {
            Pose(Part.Moon,Zero,1,Z(t));
            Pose(Part.Ring,Zero,1.31f,Z(t*2)*X(1.14f));
        }
        else if(_form==SpellForm.Hammer)
            Pose(Part.Hammer,Down*.63f,.73f,X(t*6));
        else
        {
            Pose(Part.Orbit,Zero,1.23f,Z(t*2)*Y(.97f)*Z(t*3));
            Pose(Part.Ring,Zero,1.05f,Z(-t*2)*X(.74f));
        }
    }

    private void Contact(float p)
    {
        float spread=1-Pow(1-p,4);
        float w=.13f+spread;
        Vector3 c=Up*.1f;
        if(!_small)
        {
            bool sacred=_form is SpellForm.Solar or SpellForm.Seraph or SpellForm.Orrery or SpellForm.Mirror;
            Pose(sacred?Part.Seal:Part.Fracture,c,w*2.2f,X(PI/2)*Z(p*.32f));
            Pose(Part.Shards,c,1,Y(.37f),1);
            Pose(Part.Cross,Up*.41f,Max(0,1-p*2.2f)*1.44f,Basis.Identity);
            if(_form is SpellForm.Kiln or SpellForm.Hammer or SpellForm.Rift or SpellForm.Glacier)
                Pose(Part.Motes,Up*.1f,1.44f*w,Y(-p*.5f));
        }
        switch(_form)
        {
            case SpellForm.Orrery:
            case SpellForm.Glacier:
                Pose(Part.Ice,c,w*1.38f,Y(.14f),2);break;
            case SpellForm.Rift:
            case SpellForm.Kiln:
            case SpellForm.Hammer:
                Pose(Part.Furnace,c,w*1.59f,Y(p*.69f));
                Pose(Part.Spires,c,w*1.23f,Y(.32f),2);
                Pose(Part.Vortex,c,w*1.91f,Y(-p*5));break;
            case SpellForm.Seraph:
            case SpellForm.Solar:
                Pose(Part.Sun,Up*(.5f+spread),w*1.24f,Z(-p*1.45f));
                Pose(Part.Halo,Up*(.3f+spread),w*.85f,Z(2*p)*Y(p));break;
            case SpellForm.Shackles:
            case SpellForm.Eclipse:
                Pose(Part.Moon,Up*(.45f+w),w*(1-Ease((p-.28f)*1.55f)),Z(-p));
                Pose(Part.Cross,Up*(.45f+w),1.62f*Ease((p-.3f)*4),Basis.Identity);break;
            case SpellForm.Storm:
            case SpellForm.Serpent:
                Pose(Part.Arcs,Up*.74f,w*1.22f,Z(p*.4f),6);break;
            case SpellForm.Mirror:
                Pose(Part.Mirror,Up*.77f,w*1.1f,Z(p*3));break;
            case SpellForm.Howl:
                for(int i=0;i<4;i++)
                {
                    float u=Ease(p*1.5f-i*.13f);
                    Pose(Part.Ring,Up*(_height*.85f)+Back*u*2.4f,.25f+u*(1.1f+i*.42f),Z(i*.7f));
                }
                break;
            case SpellForm.Pack:
            case SpellForm.Maw:
            case SpellForm.Lash:
                break;
            case SpellForm.Vortex:
            case SpellForm.Pinion:
                Pose(Part.Coil,c,w*1.2f,Y(-p*5));break;
            default:
                Pose(Part.Claw,Up*(_height>0?_height:.2f)+Back*(_height>0?.92f:0),1.18f,Z(-.96f),3);break;
        }
    }
}
