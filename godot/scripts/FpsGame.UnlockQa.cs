using System.Text.Json;
using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Client.World;
using Fps.Core.Player;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-093. Look at every station of the unlock cycle at its real place. Kills and placement are injected;
    // --campaign-qa proves the logic and the route bot proves the walk.
    private async void StartUnlockQa()
    {
        string root=QaRoot("unlock-qa");
        try
        {
            async Task Wait(double s)
            {
                for(double t=0;t<s;t+=.1){_vitals.ResetToCheckpoint(100,100,ArmorTier.Light);await ToSignal(GetTree().CreateTimer(.1),SceneTreeTimer.SignalName.Timeout);}
            }
            void Kill(Enemy e)=>e.Hit(new HitInfo(10000,e.GlobalPosition,Vector3.Up,Vector3.Forward,ShotArchetype.Burst,null));
            async Task Look(Vector3 at,Vector3 away,float distance,float height,string name)
            {
                var map=GetWorld3D().NavigationMap;
                Vector3 feet=NavigationServer3D.MapGetClosestPoint(map,at+away.Normalized()*distance);
                _body!.Place(OnFloor(feet)+Vector3.Up*.1f,0);
                await Wait(.5);_body.AimAt(at+Vector3.Up*height);await Wait(.35);
                SaveScreenshot(Path.Combine(root,name+".png"));
            }
            _body!.Scripted=_rig!.Scripted=true;_duelFixture=true;
            StageEpisode();
            foreach(var e in _enemies.Where(e=>e.Encounter is null).ToArray())RemoveEnemy(e);
            await Wait(2.5);
            var room=_episode!.Rooms.Single(r=>r.Encounter=="ring-of-law");
            Vector3 ring=_stage!.WorldToRegion(room.Waypoint);
            _body.Place(ring+Vector3.Up*.2f,0);await Wait(.4);
            bool pass=_ring!.State==Fps.Core.Encounters.RingState.Waves&&!_stage.Doors[15309].Open;
            TickRing(31);foreach(var mob in _ringMobs)Kill(mob);
            TickRing(9);TickRing(3);
            pass&=_ringChampions.Count==2;
            Vector3 forward=(ring-_stage.Doors[15309].GlobalPosition) with{Y=0};forward=forward.Normalized();
            for(int i=0;i<2;i++)_ringChampions[i].GlobalPosition=ring+forward*9+forward.Cross(Vector3.Up)*(i==0?-2.6f:2.6f)+Vector3.Up*.2f;
            _body.AimAt(ring+forward*9+Vector3.Up*1.3f);await Wait(.5);
            _body.AimAt(ring+forward*8+Vector3.Up*1.6f);SaveScreenshot(Path.Combine(root,"ring-pair.png"));
            Kill(_ringChampions[0]);await Wait(.4);SaveScreenshot(Path.Combine(root,"ring-one-left.png"));
            Kill(_ringChampions[1]);TickRing(.1f);await Wait(.3);

            Kill(BossFor("loregrain")!);await Wait(.4);
            var key=Pickups.Single(p=>p.Definition.KeyId=="shadowforge-key");
            var monument=GetChildren().OfType<Node3D>().Where(n=>n.Name.ToString().StartsWith("Scenery_")).OrderBy(n=>n.GlobalPosition.DistanceTo(key.GlobalPosition)).First();
            Vector3 front=(key.GlobalPosition-monument.GlobalPosition) with{Y=0};
            GD.Print($"[unlock-qa] key {key.GlobalPosition}, monument {monument.GlobalPosition}, {front.Length():F1} yd apart");
            await Look(key.GlobalPosition,front,7.5f,1.7f,"monument-key");
            pass&=front.Length()<9;

            Door giant=_stage.Doors[15576];Vector3 through=(giant.GlobalBasis*Vector3.Forward).Normalized();
            foreach(int side in new[]{1,-1})await Look(giant.GlobalPosition,through*side,24,2.5f,"giant-doors-shut-"+(side>0?"a":"b"));
            _run!.GiveKey("shadowforge-key");
            _body.Place(OnFloor(NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap,giant.GlobalPosition+through*(giant.HalfDepth+.9f)))+Vector3.Up*.1f,0);await Wait(.6);
            pass&=giant.Open;await Wait(3);
            await Look(giant.GlobalPosition,through,30,2.5f,"giant-doors-open");

            foreach(string done in _episode.Rooms.Select(r=>r.Encounter).OfType<string>().TakeWhile(k=>k!=_tomb[0]))if(BossFor(done) is {Dead:false} b){Kill(b);await Wait(.05);}
            await Wait(.3);
            Vector3 inward=(_tombInside-_tombDoor!.GlobalPosition) with{Y=0};
            await Look(_tombInside,-inward,13,2,"tomb-entered");
            await Wait(4.5);
            pass&=BossFor(_tomb[0])!.Encounter!.Woke&&!_tombDoor.Open;
            await Look(_tombDoor.GlobalPosition,inward,9,2,"tomb-door-shut");
            foreach(string member in _tomb)
            {
                for(int i=0;i<80&&BossFor(member)!.ActivationHeld;i++)await Wait(.1);
                if(member==_tomb[1]){await Wait(.6);var second=BossFor(member)!;await Look(second.GlobalPosition,second.FacingDirection,8,1,"tomb-second-rises");}
                pass&=!BossFor(member)!.ActivationHeld;Kill(BossFor(member)!);
            }
            await Wait(.6);
            await Look(_chest!.GlobalPosition,_chestFront-_chest.GlobalPosition,7,.6f,"chest-of-the-seven");
            pass&=_chest.Visible&&_tombDoor.Open&&_stage.Doors[15334].Open;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run.Seed,
                profile="isolated QA",input="injected kills and placement at source positions; health held; ordinary enemies removed"},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[unlock-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
