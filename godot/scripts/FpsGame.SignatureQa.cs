using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Encounters;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // DEC-088. Isolate a real pattern at fighting distance. --reel captures
    // every presented frame. The ordinary run samples the same animation.
    private async void StartSignatureQa()
    {
        string root=QaRoot("signature-qa");
        GD.Print($"[signature] {root}");
        try
        {
            var args=OS.GetCmdlineUserArgs();
            bool reel=args.Contains("--reel");
            var filter=args.FirstOrDefault(a=>a.StartsWith("--forms="))?[8..].Split(',');
            var selected=new HashSet<SpellForm>();
            var rows=new List<object>();
            int frame=0;
            _body!.Scripted=_rig!.Scripted=true;
            async Task Render() => await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            for(int i=0;i<18;i++) await Render();
            float yaw=_body.Yaw;
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with {Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,yaw);
            for(int i=0;i<12;i++) await Render();
            var feet=_body.GlobalPosition;
            string[] order=["gerstahn","stilgiss","angerforge","grebmar","roccor","moira","argelmach",
                "flamelash","hurley","dagran","dope","fineous","incendius","loregrain","verek"];
            bool pass=DisplayServer.GetName()!="headless";
            foreach(var key in order)
            foreach(var pattern in _encounters[key].Patterns)
            {
                var form=pattern.Attack.Signature;
                if (filter!=null && !filter.Contains(form.ToString())) continue;
                if (form==SpellForm.Hammer && key!="roccor") continue;
                if (form==SpellForm.None || !selected.Add(form)) continue;
                var def=_encounters[key];
                var row=new EnemyRow
                {
                    Id=key,Name=def.Name,Entry=def.PrimaryEntry,DisplayIds=def.DisplayIds,
                    Archetype=EnemyArchetype.Boss,Health=def.Health,Attack=def.Melee,SpeedFactor=0,
                    CapsuleRadius=def.CapsuleRadius,CapsuleHeight=def.CapsuleHeight,EyeHeight=def.EyeHeight
                };
                var solo=new Encounter { Key=key, PrimaryEntry=def.PrimaryEntry, Health=def.Health,
                    Patterns=[pattern with { InitialDelaySeconds=.15f, CadenceSeconds=20 }],
                    Phases=[new EncounterPhase { Id="solo",Patterns=[pattern.Id] }] };
                var actor=new Enemy(row,_creatures!,_body,(_,_)=>{},()=>_enemies,_spellVisuals,_fxRoot!,88)
                    { Encounter=new EncounterRunner(solo) };
                _body.Place(feet,yaw);
                AddChild(actor);
                actor.GlobalPosition=feet+forward*Math.Clamp(actor.CastHeight*2.58f,8.5f,21f);
                actor.SetSpawnFacing(yaw+Mathf.Pi);
                _enemies.Add(actor);
                BindVoice(actor);
                _body.AimAt(actor.GlobalPosition+Vector3.Up*(actor.CastHeight+.41f));
                int start=frame,tell=-1,release=-1;
                actor.TellStarted+=_=> { if(tell<0)tell=frame; };
                actor.Fired+=_=> { if(release<0)release=frame; };
                actor.Brain.Alert();
                bool dodged=false, visible=false;
                for(int i=0;i<180 && (release<0 || frame-release<32);i++,frame++)
                {
                    await Render();
                    if (!visible && tell>=0 && release<0 && actor.FindChildren("*","Node3D",true,false).OfType<Conjuration>().Any())
                        visible=true;
                    if (DisplayServer.GetName()!="headless" && (reel || (tell>=0 && (frame-tell==9 || frame-tell==(int)(pattern.Attack.TellSeconds*21))) ||
                        (release>=0 && frame-release is 2 or 7 or 14 or 24)))
                    {
                        using var img=GetViewport().GetTexture().GetImage();
                        string name=reel?$"frame{frame:D5}.jpg":$"{form}-{frame-start:D3}.jpg";
                        if(img.SaveJpg(Path.Combine(root,name),.96f)!=Error.Ok)throw new IOException(name);
                    }
                    if(!dodged && actor.Brain.State==BrainState.Dash)
                    {
                        dodged=true;
                        _body.Place(feet+forward.Cross(Vector3.Up)*Math.Max(6.4f,actor.CastHeight*1.65f),yaw);
                    }
                    if(dodged)_body.AimAt(actor.GlobalPosition+Vector3.Up*actor.CastHeight);
                }
                rows.Add(new {key,pattern.Id,form=form.ToString(),start,tell,release,end=frame,visible});
                GD.Print($"[signature] {key} {form} {start} -> {tell} -> {release} -> {frame}, present {visible}");
                pass &= release>tell && tell>=0 && visible;
                RemoveEnemy(actor);
                foreach(Node n in _fxRoot!.GetChildren())n.QueueFree();
                await Render();
            }
            pass &= selected.Count==(filter?.Length??Enum.GetValues<SpellForm>().Length-1);
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new {
                build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,profile="isolated QA",
                input="one real pattern per form, forced alert, fixed range, scripted sidestep, damage suppressed",
                reel,frame,pass,rows
            },new JsonSerializerOptions {WriteIndented=true}));
            GetTree().Quit(pass?0:1);
        }
        catch(Exception ex) { GD.PrintErr(ex); GetTree().Quit(1); }
    }
}
