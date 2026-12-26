using Fps.Client.Enemies;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartLoadoutQa()
    {
        string root=QaRoot("loadout-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;await Wait(.5f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.4f);Vector3 home=_body.GlobalPosition;
            var start=_rig.Arsenal.Save();bool starting=start.Held.Length==1&&_rig.Arsenal.Ammo(AmmoKind.Shot)==12&&start.Active=="starter-blunderbuss";
            SaveCheckpoint();SaveScreenshot(Path.Combine(root,"one-gun-six-rmb.png"));
            var targets=new List<Enemy>();
            for(int i=0;i<4;i++){var e=SpawnEnemy(_roster!.Find("anvilrage-overseer")!,home+forward*(8+i*2),80+i);e.SetPhysicsProcess(false);targets.Add(e);}
            await Wait(.3f);_body.AimAt(targets[0].HeadCenter);await Wait(.1f);
            int beforeInstant=_rig.ShotsFired;
            _rig.ScriptedInput=new ArsenalInput(false,true,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
            bool immediate=_rig.ShotsFired==beforeInstant+1&&targets.Take(3).All(e=>e.Dead);
            await Wait(.65f);var recovering=_statusBar!.SecondaryFeedback;
            SaveScreenshot(Path.Combine(root,"rmb-recovery-climbing.png"));
            await Wait(1.05f);var ready=_statusBar.SecondaryFeedback;
            SaveScreenshot(Path.Combine(root,"rmb-reactive-ready.png"));
            await Wait(1f);var expired=_statusBar.SecondaryFeedback;
            bool feedback=recovering.Fill>.25f&&recovering.Fill<.75f&&!recovering.Glow&&ready.Glow&&!expired.Glow;
            int ammoAfter=_rig.Arsenal.Ammo(AmmoKind.Shot);var health=targets.Select(e=>e.Health).ToArray();
            bool multi=targets.Take(3).All(e=>e.Dead)&&!targets[3].Dead&&ammoAfter==10;
            SaveScreenshot(Path.Combine(root,"three-target-slug.png"));foreach(var e in targets)RemoveEnemy(e);await Wait(.2f);
            // DEC-082: controlled world-layer obstruction must stop the instantaneous line.
            var wall=new StaticBody3D { CollisionLayer=Arpg.Client.World.RegionScene.WorldLayer };
            wall.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new Vector3(2,3,2) } });
            AddChild(wall);wall.GlobalPosition=home+forward*3+Vector3.Up;
            var blockedVictim=SpawnEnemy(_roster!.Find("anvilrage-overseer")!,home+forward*6,89);blockedVictim.SetPhysicsProcess(false);
            await Wait(.2f);_body.AimAt(blockedVictim.GlobalPosition+Vector3.Up*.45f);
            _rig.ScriptedInput=new ArsenalInput(false,true,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
            bool obstruction=blockedVictim.Health==60;
            wall.QueueFree();RemoveEnemy(blockedVictim);await Wait(.2f);
            _rig.Arsenal.Give("bow");RestoreCheckpoint();
            bool restored=_rig.Arsenal.Held.Count==1&&_rig.Arsenal.Ammo(AmmoKind.Shot)==12&&_rig.Arsenal.Ammo(AmmoKind.Arrows)==0;
            await Wait(6.1f); // The opening piercing headshot may already have spoken; respect its cooldown.
            var victim=SpawnEnemy(_roster!.Find("anvilrage-overseer")!,home+forward*5,90);victim.SetPhysicsProcess(false);victim.SetSpawnFacing(_body.Yaw+Mathf.Pi);await Wait(.3f);
            _body.AimAt(victim.HeadCenter);await Wait(.2f);int before=_audio!.HeadshotVoiceCount;
            _rig.ScriptedInput=new ArsenalInput(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.08f);
            bool spoken=_audio.HeadshotVoiceCount==before+1;bool throttled=!_audio.HeadshotReaction();
            SaveScreenshot(Path.Combine(root,"headshot-reaction.png"));
            RemoveEnemy(victim);await Wait(.8f);
            var bodyVictim=SpawnEnemy(_roster!.Find("anvilrage-overseer")!,home+forward*5,91);bodyVictim.SetPhysicsProcess(false);
            await Wait(.2f);_body.AimAt(bodyVictim.GlobalPosition+Vector3.Up*.35f);
            _rig.ScriptedInput=new ArsenalInput(false,true,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
            bool bodyOneShot=bodyVictim.Dead&&bodyVictim.HeadshotHits==0;
            RemoveEnemy(bodyVictim);await Wait(.2f);_rig.Arsenal.Restore(start);await Wait(.1f);
            int shotsBefore=_rig.ShotsFired;
            for(int i=0;i<6;i++)
            {
                _rig.ScriptedInput=new ArsenalInput(false,true,false);await Wait(.045f);
                _rig.ScriptedInput=ArsenalInput.None;await Wait(1.7f);
            }
            bool sixPaid=_rig.ShotsFired==shotsBefore+6&&_rig.Arsenal.Ammo(AmmoKind.Shot)==0;
            int dryBefore=_rig.ShotsFired;
            _rig.ScriptedInput=new ArsenalInput(false,true,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(1.7f);
            bool drySeventh=_rig.ShotsFired==dryBefore;
            _rig.ScriptedInput=new ArsenalInput(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.1f);
            bool freePrimary=_rig.ShotsFired==dryBefore+1&&_rig.Arsenal.Ammo(AmmoKind.Shot)==0;
            SaveScreenshot(Path.Combine(root,"dry-rmb-free-lmb.png"));
            var voices=_audio.AuditHeadshotVoices();bool pass=starting&&immediate&&multi&&bodyOneShot&&feedback&&obstruction&&restored&&spoken&&throttled&&sixPaid&&drySeventh&&freePrimary;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="_work/qa-profiles/fps-interface",inputSource="actual initial loadout; scripted paid alt through4frozen60HP source actors; direct checkpoint restore after giving bow; starter headshot through normal event path; all16source voice mappings and cached decodes",
                starting,immediate,multi,bodyOneShot,feedback,obstruction,recoveringFill=recovering.Fill,readyGlow=ready.Glow,expiredGlow=expired.Glow,ammoAfter,health,restored,spoken,throttled,sixPaid,drySeventh,freePrimary,voices,audio=_audio.Diagnostics()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[loadout-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
