using System.Text.Json;
using Fps.Client.Weapons;
using Godot;
using Part=Fps.Client.Weapons.ConjurationMesh.Part;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-102. A turntable for the solid half of the spells: head-on, three-quarter and from the side. A shape that
    // vanishes or turns into a line at the third stop is a card and not a body.
    private async void StartReliefQa()
    {
        string root=QaRoot("relief-qa");
        try
        {
            Directory.CreateDirectory(root);
            async Task Frame(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            _body!.Scripted=_rig!.Scripted=true;
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            await Frame(40);
            Vector3 ahead=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            var table=new Node3D();_fxRoot!.AddChild(table);
            table.GlobalPosition=_body.Camera.GlobalPosition+ahead*3.3f;_body.AimAt(table.GlobalPosition);
            if(_viewModel is not null)_viewModel.ProcessMode=ProcessModeEnum.Disabled;
            Transform3D At(float x=0,float y=0,float z=0,float size=1,Basis? turn=null)=>new((turn??Basis.Identity).Scaled(Vector3.One*size),new Vector3(x,y,z));
            Basis over=new(Vector3.Back,MathF.PI);
            var studies=new (string Name,string Tint,(Part,Transform3D)[] Pieces)[]
            {
                ("jaws","#ff4a5c",[(Part.Jaw,At(y:.62f,turn:new Basis(Vector3.Right,-.3f))),(Part.Jaw,At(y:-.62f,size:.94f,turn:new Basis(Vector3.Right,.3f)*over))]),
                ("gun-dial","#ff8a3a",[(Part.DialRim,At()),(Part.DialCore,At(z:.32f))]),
                ("zodiac","#65dfff",[(Part.Zodiac,At(size:.85f)),(Part.Orbit,At(size:1.1f,turn:new Basis(Vector3.Right,1.1f)))]),
                ("sun","#ffd98a",[(Part.Sun,At(size:.85f))]),("halo","#ffe9b0",[(Part.Halo,At())]),("seal","#c08aff",[(Part.Seal,At())]),
                ("eclipse","#a35cff",[(Part.Moon,At(size:.8f)),(Part.Ring,At(turn:new Basis(Vector3.Right,1.2f)))]),
                ("thunder","#8fb8ff",[(Part.Thunder,At())]),("chain","#9adf6a",[(Part.Chain,At(x:-1.15f))]),
                ("ice","#7fe4ff",[(Part.Ice,At(y:-.7f,size:.9f))]),("crystal","#7fe4ff",[(Part.Crystal,At())]),
                ("blades","#cfdcff",[(Part.Blades,At(y:-.8f))]),("hammer","#ff9a3a",[(Part.Hammer,At(y:-1f,size:.8f))]),("axe","#ff5a3a",[(Part.Axe,At(y:-1f,size:.8f))]),
                ("trap","#9adf6a",[(Part.Trap,At(y:-.3f,turn:new Basis(Vector3.Right,-.7f))),(Part.Trap,At(y:-.3f,turn:new Basis(Vector3.Up,MathF.PI)*new Basis(Vector3.Right,-.7f)))]),
            };
            var toPlayer=Basis.LookingAt(ahead,Vector3.Up);
            var rows=new List<object>();bool pass=true;
            foreach(var (name,tint,pieces) in studies)
            {
                var fx=Conjuration.Study(table,new Color(tint),pieces);
                foreach(int degrees in new[]{0,45,90})
                {
                    table.GlobalBasis=toPlayer*new Basis(Vector3.Up,Mathf.DegToRad(degrees));table.ResetPhysicsInterpolation();
                    await Frame(4);
                    var image=GetViewport().GetTexture().GetImage();int side=(int)(image.GetHeight()*.86f);
                    var cut=image.GetRegion(new Rect2I((image.GetWidth()-side)/2,(int)(image.GetHeight()*.07f),side,side));cut.Resize(480,480);
                    cut.SaveJpg(Path.Combine(root,$"{name}-{degrees:D2}.jpg"),.92f);
                }
                Aabb box=fx.GetChildren().OfType<MeshInstance3D>().Select(m=>m.Transform*m.Mesh.GetAabb()).Aggregate((a,b)=>a.Merge(b));
                bool deep=box.Size.Z>Math.Min(box.Size.X,box.Size.Y)*.12f;pass&=deep;rows.Add(new{name,size=box.Size.ToString(),deep});
                table.RemoveChild(fx);fx.QueueFree();
            }
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,rows,build=GetType().Assembly.ManifestModule.ModuleVersionId},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[relief-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
