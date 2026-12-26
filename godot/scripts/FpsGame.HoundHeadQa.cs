using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartHoundHeadQa()
    {
        string root=QaRoot("hound-head-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            _body!.Scripted=true;_rig!.Scripted=true;
            bool baseline=OS.GetCmdlineUserArgs().Contains("--hound-head-baseline");
            _body.SetSpeedBoost(baseline?0:25);await Wait(.4f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.4f);Vector3 home=_body.GlobalPosition;
            var rows=new List<object>();bool pass=true;int index=0;
            foreach(int entry in baseline?new[]{8921}:new[]{8921,8922})
            foreach(string pose in baseline?new[]{"Stand"}:new[]{"Stand","Run","AttackUnarmed","chase"})
            foreach(float angle in pose=="chase"?new[]{0f}:new[]{0f,Mathf.Pi/2})
            foreach(float range in new[]{5f,15f,25f})
            foreach(string target in baseline?new[]{"skull","muzzle"}:new[]{"skull","muzzle","snout"})
            {
                if(pose=="chase"&&range==5)continue;
                var e=SpawnEnemy(_roster!.ByEntry(entry)!,home+forward*range,86+index);
                var model=e.GetChildren().OfType<Node3D>().Single(n=>n.Name.ToString().StartsWith("Creature_"));
                e.SetSpawnFacing(_body.Yaw+Mathf.Pi+angle);
                if(pose!="chase")e.SetPhysicsProcess(false);else e.Alert();
                CreatureVisual.Play(model,pose=="chase"?"Run":pose,true,restart:true);
                await Wait(pose=="chase"?.3f:.22f+(index%3)*.13f);
                // Independent anatomical targets from the rendered source skeleton, never Enemy.HeadCenter.
                var skeleton=PackGltf.FindNodes<Skeleton3D>(model).First(s=>s.FindBone("Bone_22_k6")>=0);
                Vector3 skull=skeleton.ToGlobal(skeleton.GetBoneGlobalPose(skeleton.FindBone("Bone_22_k6")).Origin);
                Vector3 muzzle=((Node3D)model.FindChild("Attachment_17",true,false)).GlobalPosition;
                Vector3 snout=((Node3D)model.FindChild("Attachment_17",true,false)).ToGlobal(new Vector3(.2f,0,0));
                Vector3 aim=target=="skull"?skull:target=="snout"?snout:muzzle;
                _body.AimAt(aim);
                await Wait(.025f); // submit a rendered frame before an aim screenshot
                float mismatch=aim.DistanceTo(e.HeadCenter),distance=_body.GlobalPosition.DistanceTo(e.GlobalPosition);
                if(index<2 || (entry==8921&&pose=="Stand"&&angle!=0&&range==5&&target=="muzzle"))
                    SaveScreenshot(Path.Combine(root,$"aim-{index}-{target}.png"));
                _rig.ScriptedInput=new(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.03f);
                bool ok=e.Dead&&e.HeadshotHits>0;
                rows.Add(new{entry,pose,angle,range,target,distance,mismatch,aim=aim.ToString(),skull=skull.ToString(),muzzle=muzzle.ToString(),configuredHead=e.HeadCenter.ToString(),health=e.Health,critical=e.HeadshotHits,pass=ok});pass&=ok;
                if(!ok)GD.Print($"[hound-head-qa] FAIL {entry} {pose} {angle} {range} {target}: health{e.Health} crit{e.HeadshotHits} mismatch{mismatch}");
                if(index%20==19)GD.Print($"[hound-head-qa] checked{index+1} passSoFar={pass}");
                if(index<2)SaveScreenshot(Path.Combine(root,$"hit-{index}-{target}.png"));
                RemoveEnemy(e);await Wait(.72f);index++;
            }
            // Torso shots must remain body damage; do not make the whole hound a weak point.
            var body=SpawnEnemy(_roster!.ByEntry(8921)!,home+forward*5,986);body.SetPhysicsProcess(false);
            body.SetSpawnFacing(_body.Yaw+Mathf.Pi/2);await Wait(.3f);
            _body.AimAt(body.GlobalPosition+Vector3.Up*.5f);
            _rig.ScriptedInput=new(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.03f);
            bool bodyOk=body.Health==30&&body.HeadshotHits==0;pass&=bodyOk;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,baseline,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                inputSource="actual starter shots aimed at source skull bone22/key6, muzzle attachment17 or snout0.2localX, never configured head; normal HP; animated Stand/Run/Attack fixtures and live pursuit; no direct damage calls",
                profile="_work/qa-profiles/fps-interface",playerSpeed=_body.Tuning.GroundSpeed,bodyOk,bodyHealth=body.Health,rows},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[hound-head-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
