using Godot;
using System.Text.Json;
namespace Fps.Client;

public partial class FpsGame
{
    private async void StartSourceMovementQa()
    {
        string root=QaRoot("movement-qa");
        try
        {
            _body!.Scripted=true;_rig!.Scripted=true;_body.ProcessMode=ProcessModeEnum.Disabled;
            _body.Place(new Vector3(0,1000,0),0); // perception target stays away; inspection camera is independent.
            var camera=new Camera3D{Current=true};AddChild(camera);
            var leader=_stage!.SourceEnemies[45898];
            camera.GlobalPosition=leader.GlobalPosition+new Vector3(4,4,9);camera.LookAt(leader.GlobalPosition+Vector3.Up);
            var start=_stage.SourceEnemies.ToDictionary(p=>p.Key,p=>p.Value.GlobalPosition);
            var maximum=start.ToDictionary(p=>p.Key,p=>0f);
            var trace=new List<object>();
            double elapsed=0,next=0;
            for(int frame=0;frame<2100;frame++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);elapsed+=1.0/60;
                foreach(var (guid,e) in _stage.SourceEnemies)
                    maximum[guid]=Math.Max(maximum[guid],e.GlobalPosition.DistanceTo(start[guid]));
                if(elapsed>=next)
                {
                    trace.Add(new{seconds=elapsed,spawns=_stage.SourceEnemies.Where(p=>p.Value.Patrol is not null||p.Value.Wander is not null||p.Value.FormationLeader is not null).Select(p=>new{guid=p.Key,feet=p.Value.GlobalPosition.ToString(),waypoint=p.Value.Patrol?.Index,destinations=p.Value.Wander?.Destinations,state=p.Value.CurrentState}).ToArray()});next+=2;
                }
                if(frame is 30 or 1200)
                {
                    camera.GlobalPosition=leader.GlobalPosition+new Vector3(4,4,9);camera.LookAt(leader.GlobalPosition+Vector3.Up);
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root,frame==30?"source-patrol-start.png":"source-patrol-moving.png"));
                }
            }
            var movers=_stage.SourceEnemies.Where(p=>p.Value.Patrol is not null||p.Value.Wander is not null||p.Value.FormationLeader is not null).ToArray();
            var records=movers.Select(p=>new{guid=p.Key,waypoints=p.Value.Patrol?.Count,visited=p.Value.Patrol?.Visited,stepUps=p.Value.StepUps,wanderRadius=p.Value.Wander?.Radius,formationLeader=p.Value.FormationLeader?.Invoke()?.SourceGuid,sourceWalkSpeed=p.Value.SourceWalkSpeed,maxDisplacement=maximum[p.Key],moved=maximum[p.Key]>1,diagnostic=p.Value.SourceMotionDiagnostics()}).ToArray();
            bool pass=records.Length>10&&records.All(r=>r.moved && (r.visited is null || r.visited>=Math.Min(3,r.waypoints!.Value)));
            File.WriteAllText(Path.Combine(root,"source-movement.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,inputSource="normal staged NPC physics; player moved out of perception range; independent inspection camera; 35 seconds fixed ticks",spawns=records,trace},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[movement-qa] {(pass?"PASS":"FAIL")} {records.Count(r=>r.moved)}/{records.Length} movers {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}

