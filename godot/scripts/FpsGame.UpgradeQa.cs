using System.Text.Json;
using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Core.Player;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-099/100. The save that waits for the fight, then every forced swap at the boss that carries it.
    // Boss deaths, placement and the first weapons are injected. The swap itself, the flight and the shots are the game's own.
    private async void StartUpgradeQa()
    {
        string root=QaRoot("upgrade-qa");
        try
        {
            var problems=new List<string>();var swaps=new List<object>();
            void Need(bool ok,string what){if(!ok){problems.Add(what);GD.PrintErr("[upgrade-qa] "+what);}}
            async Task Wait(double s){for(double t=0;t<s;t+=.05){if(!_dead)_vitals.ResetToCheckpoint(Math.Max(1,_holdHealth),100,ArmorTier.Light);await ToSignal(GetTree().CreateTimer(.05),SceneTreeTimer.SignalName.Timeout);}}
            void Kill(Enemy e)=>e.Hit(new HitInfo(10000,e.GlobalPosition,Vector3.Up,Vector3.Forward,ShotArchetype.Burst,null));
            async Task Press(bool secondary,double hold){_rig!.ScriptedInput=new ArsenalInput(!secondary,secondary,false);await Wait(hold);_rig.ScriptedInput=ArsenalInput.None;}
            _body!.Scripted=_rig!.Scripted=true;_duelFixture=true;
            StageEpisode();
            foreach(var e in _enemies.Where(e=>e.Encounter is null).ToArray())RemoveEnemy(e);
            foreach(var w in _table!.Weapons)_rig.Arsenal.Give(w.Id);
            await Wait(2.5);

            // A hound is awake eight yards away: the save must wait, and must come once it is dead.
            var home=_body.GlobalPosition;Vector3 ahead=-_body.Camera.GlobalBasis.Z with{Y=0};ahead=ahead.Normalized();
            var hound=SpawnEnemy(_roster!.Find("bloodhound")! with{SpeedFactor=0,Health=4000},home+ahead*8+Vector3.Up*.2f,5);
            await Wait(.4);hound.AlertFromGroup();await Wait(.3);
            RequestCheckpoint();await Wait(1.6);
            Need(hound.Awake,"the hound never woke");Need(_checkpointPending,"a checkpoint saved beside an awake hound");
            Kill(hound);await Wait(1.5);
            Need(!_checkpointPending,"the checkpoint did not save once the hound was dead");
            GD.Print($"[upgrade-qa] safe checkpoint {(problems.Count==0?"PASS":"FAIL")}");

            foreach(string key in _episode!.Rooms.Select(r=>r.Encounter).OfType<string>().TakeWhile(k=>k!="magmus"))
            {
                var up=_table.UpgradeFrom(key);
                bool tomb=_tomb.Contains(key);
                Vector3 seven=_tombInside;
                if(key=="ring-of-law"){_run!.CountKill("boss:ring-of-law");_run.BossDefeated();continue;}
                var boss=BossFor(key);
                if(boss is null){Need(false,key+" is not staged");continue;}
                if(up is not null||key==_tomb[0])
                {
                    Vector3 at=tomb?seven:boss.GlobalPosition;
                    Vector3 feet=NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap,at+(tomb?Vector3.Zero:boss.FacingDirection*6));
                    _body.Place(OnFloor(feet)+Vector3.Up*.1f,0);await Wait(.3);
                }
                for(int i=0;i<60&&boss.ActivationHeld;i++){_tombRest=Math.Min(_tombRest,.01f);await Wait(.05);}
                if(up is not {} better){Kill(boss);await Wait(.05);continue;}
                string id=better.Weapon.Id;int before=ItemOf(id),slot=better.Weapon.Slot;
                if(key=="angerforge")SaveCheckpoint();
                var beforeFight=(_checkpoint,_worldState);
                _body.AimAt(boss.GlobalPosition+Vector3.Up*1.2f);await Wait(.1);
                Kill(boss);await Wait(.75);
                SaveScreenshot(Path.Combine(root,$"{key}-1-rises.png"));
                double took=0;while(took<4&&_rig.Arsenal.UpgradeOf(id)!=better.Upgrade.ItemEntry){await Wait(.05);took+=.05;}
                Need(_rig.Arsenal.UpgradeOf(id)==better.Upgrade.ItemEntry&&_rig.Arsenal.ActiveId==id,$"{key}: {better.Upgrade.Name} did not take slot {slot}");
                if(key=="angerforge")
                {
                    (_checkpoint,_worldState)=beforeFight; // the kill saved a newer one
                    RestoreCheckpoint();await Wait(.4);
                    Need(ItemOf(id)==before&&_viewItem==ItemOf(_rig.Arsenal.ActiveId!),"a rewind kept the General's axe");
                    boss=BossFor(key)!;Need(!boss.Dead,"a rewind left the General dead");Kill(boss);
                    for(took=0;took<4&&_rig.Arsenal.UpgradeOf(id)is null;took+=.05)await Wait(.05);
                }
                await Wait(.35);
                Need(_viewItem==better.Upgrade.ItemEntry&&_viewModel!.MeshCount>0,$"{key}: the hand does not hold {better.Upgrade.Name}");
                Vector3 aim=_body.Camera.GlobalPosition-_body.Camera.GlobalBasis.Z with{Y=0}*8;_body.AimAt(aim with{Y=aim.Y-.8f});await Wait(.15);
                SaveScreenshot(Path.Combine(root,$"{key}-2-held.png"));
                int shots=_rig.ShotsFired;await Press(false,.14);SaveScreenshot(Path.Combine(root,$"{key}-3-primary.png"));await Wait(.9);
                if(key=="flamelash")Need(BurningFields()>0,"Flame Wrath's fireball left no fire");
                await Press(true,.1);await Wait(.45);SaveScreenshot(Path.Combine(root,$"{key}-4-secondary.png"));await Wait(.5);
                Need(_rig.ShotsFired>=shots+2,$"{key}: {better.Upgrade.Name} fired {_rig.ShotsFired-shots} times");
                swaps.Add(new{boss=key,slot,from=before,to=better.Upgrade.ItemEntry,better.Upgrade.Name});
                GD.Print($"[upgrade-qa] {key}: slot {slot} {before} -> {better.Upgrade.ItemEntry} {better.Upgrade.Name}");
            }
            // The scythe drinks. Forty health, one enemy in reach, one swing.
            _holdHealth=0;ahead=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            var target=SpawnEnemy(_roster.Find("anvilrage-guardsman")! with{SpeedFactor=0,Health=4000},_body.GlobalPosition+ahead*2.4f+Vector3.Up*.2f,6);
            await ToSignal(GetTree().CreateTimer(.2),SceneTreeTimer.SignalName.Timeout);_body.AimAt(target.GlobalPosition+Vector3.Up*1.1f);
            _vitals.ResetToCheckpoint(40,0,ArmorTier.None);_rig.ScriptedInput=new ArsenalInput(true,false,false);
            await ToSignal(GetTree().CreateTimer(.1),SceneTreeTimer.SignalName.Timeout);_rig.ScriptedInput=ArsenalInput.None;
            int life=_vitals.Health;Need(life==43,$"the Wraith Scythe returned {life-40} life instead of 3");
            Need(swaps.Count==10,$"{swaps.Count} of 10 swaps happened");
            bool pass=problems.Count==0;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,problems,swaps,build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="isolated QA",input="injected boss deaths, placement and first weapons; scripted fire; health held except for the life test"},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[upgrade-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
    private int _holdHealth=100;
    private int BurningFields()=>_fxRoot!.GetChildren().OfType<DamageField>().Count();
}
