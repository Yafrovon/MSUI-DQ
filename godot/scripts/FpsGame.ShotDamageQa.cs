using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-083: check normal staged HP and real fire input at practical prison distances.
    private async void StartShotDamageQa()
    {
        string root=QaRoot("shot-damage-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            _body!.Scripted=true;_rig!.Scripted=true;StageEpisode();await Wait(.3f);
            int[] entries={8889,8890,8891,8892,8912,8921};
            var staged=_enemies.Where(e=>entries.Contains(e.Row.Entry)).GroupBy(e=>(e.Row.Entry,e.Health))
                .Select(g=>new{entry=g.Key.Entry,health=g.Key.Health,count=g.Count()}).ToArray();
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);await Wait(.3f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.3f);Vector3 home=_body.GlobalPosition;
            Vector3 right=forward.Cross(Vector3.Up);
            Vector3 Aim(Enemy e,bool head)=>head?e.HeadCenter:e.GlobalPosition+(e.Row.Entry==8921?Vector3.Up*.5f+right*.35f:Vector3.Up*.45f);
            var cases=new List<object>();bool pass=staged.Length>0&&staged.All(g=>g.health==60);int index=0;
            foreach(int entry in entries)
            foreach(float distance in new[]{5f,15f,25f})
            foreach(bool head in new[]{false,true})
            {
                var e=SpawnEnemy(_roster!.ByEntry(entry)!,home+forward*distance,700+index++);
                e.SetPhysicsProcess(false);e.SetSpawnFacing(_body.Yaw+Mathf.Pi);await Wait(.15f);
                _body.AimAt(Aim(e,head));
                var query=PhysicsRayQueryParameters3D.Create(_body.Camera.GlobalPosition,_body.Camera.GlobalPosition-_body.Camera.GlobalBasis.Z*200,WeaponRig.HitMask|EnemyHeadArea.HeadLayer);
                query.CollideWithAreas=true;query.HitFromInside=true;
                var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
                var collider=hit.Count>0?hit["collider"].As<GodotObject>():null;
                bool centered=collider==e||(collider is EnemyHeadArea h&&h.Target==e);
                var health=new List<float>();int shots=0;int damageEvents=0;
                e.HitPresented+=(_,_)=>damageEvents++;
                while(!e.Dead&&shots<3)
                {
                    // Re-aim between shots because source wound animation can move the head.
                    _body.AimAt(Aim(e,head));
                    _rig.ScriptedInput=new(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
                    shots++;health.Add(e.Health);
                    if(entry==8889&&distance==25&&shots==1)SaveScreenshot(Path.Combine(root,head?"centered-head-25yd.png":"centered-body-25yd.png"));
                    await Wait(.75f);
                }
                bool ok=centered&&shots==(head?1:2)&&e.Dead;
                if(!ok&&cases.Count<10)SaveScreenshot(Path.Combine(root,$"failure-{entry}-{distance}-{head}.png"));
                cases.Add(new{entry,display=e.DisplayId,distance,head,centered,initialHealth=e.Row.Health,health,shots,damageEvents,criticalHits=e.HeadshotHits,pass=ok});
                pass&=ok;RemoveEnemy(e);await Wait(.1f);
            }
            var moving=new List<object>();
            foreach(int entry in new[]{8889,8890,8921})
            foreach(bool head in new[]{false,true})
            {
                var e=SpawnEnemy(_roster!.ByEntry(entry)!,home+forward*14,800+index++);Vector3 from=e.GlobalPosition;e.Alert();await Wait(.7f);
                float beforeShotMovement=from.DistanceTo(e.GlobalPosition);var health=new List<float>();
                for(int shot=0;shot<(head?1:2);shot++)
                {
                    _body.AimAt(Aim(e,head));
                    _rig.ScriptedInput=new(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
                    health.Add(e.Health);await Wait(.75f);
                }
                moving.Add(new{entry,head,health,dead=e.Dead,beforeShotMovement,moved=from.DistanceTo(e.GlobalPosition),criticalHits=e.HeadshotHits});
                pass&=e.Dead;RemoveEnemy(e);await Wait(.1f);
            }
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                inputSource="normal episode staging HP audit; scripted aimed LMB into normal60HP source actors with physics frozen, source animation active; body/head at5/15/25yd, up to3shots; no direct damage calls",
                profile="_work/qa-profiles/fps-interface",weapon=_rig.Arsenal.Active,staged,cases,moving},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[shot-damage-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
