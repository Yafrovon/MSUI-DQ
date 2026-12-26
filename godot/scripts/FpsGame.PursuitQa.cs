using Fps.Client.Enemies;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartPursuitQa()
    {
        string root=QaRoot("pursuit-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;await Wait(.5f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.4f);Vector3 home=_body.GlobalPosition;
            var shots=new List<object>();bool pass=true;
            foreach(var (entry,distance,moving) in new[]{(8889,5f,false),(8889,10f,false),(8889,15f,false),(8912,10f,true),(8921,8f,true)})
            {
                var row=_roster!.ByEntry(entry)! with{Health=600,PainChance=0};
                var e=SpawnEnemy(row,home+forward*distance,79);
                if(!moving)e.SetPhysicsProcess(false);e.SetSpawnFacing(_body.Yaw+Mathf.Pi);await Wait(.35f);
                _body.AimAt(e.HeadCenter);float atDistance=e.GlobalPosition.DistanceTo(_body.GlobalPosition);
                _rig.ScriptedInput=new ArsenalInput(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;
                await Wait(.04f);SaveScreenshot(Path.Combine(root,$"head-{entry}-{distance}.png"));
                float damage=600-e.Health;int crits=e.HeadshotHits;pass&=crits>0&&damage>30;
                shots.Add(new{entry,distance,moving,atDistance,damage,criticalPellets=crits});RemoveEnemy(e);await Wait(.85f);
            }
            foreach(int i in new[]{0,1,2})
            {
                var row=_roster!.Find("bloodhound")!;
                var e=SpawnEnemy(row with{Attack=row.Attack with{Damage=0}},home+forward*(10+i*2)+Vector3.Back*i,100+i);
                e.Alert();
            }
            int before=_audio!.HoundSnarls,active=0,samples=0,maxVoices=0;
            for(int i=0;i<120;i++){await Wait(.1f);samples++;if(_audio.ActiveHoundVoices>0)active++;maxVoices=Math.Max(maxVoices,_audio.ActiveHoundVoices);}
            int snarls=_audio.HoundSnarls-before;
            GetTree().Paused=true;await Wait(.2f);int pausedBefore=_audio.HoundSnarls;await Wait(.8f);
            bool paused=_audio.HoundSnarls==pausedBefore;GetTree().Paused=false;
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);await Wait(.2f);bool stopped=_audio.ActiveHoundVoices==0;
            pass&=snarls>=8&&active>=samples*.7&&maxVoices<=2&&paused&&stopped&&_audio.HoundVariants.Count>=3;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="_work/qa-profiles/fps-interface",inputSource="scripted starter head aim at5/10/15yd plus moving human/hound; fixture600HP/pain0; three live chasing hounds with damage0 for12s; pause/remove checks; no route or performance claim",
                shots,snarls,active,samples,maxVoices,paused,stopped,audio=_audio.Diagnostics()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[pursuit-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
