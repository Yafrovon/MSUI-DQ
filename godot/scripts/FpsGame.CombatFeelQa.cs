using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Fps.Core.Encounters;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartCombatFeelQa()
    {
        string root=QaRoot("combat-feel-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;await Wait(.5f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.4f);Vector3 home=_body.GlobalPosition;
            var results=new List<object>();bool pass=true;
            _rig.Arsenal.AddAmmo(AmmoKind.Shot,200);
            foreach(var (entry,display) in new[]{(8889,0),(8890,0),(8891,0),(8892,0),(8912,8790),(8912,9350),(8921,0)})
            {
                var row=_roster!.ByEntry(entry)!;
                if(display>0)row=row with{DisplayIds=new[]{display}};
                var enemy=SpawnEnemy(row,home+forward*5,77);enemy.SetPhysicsProcess(false);enemy.SetSpawnFacing(_body.Yaw+Mathf.Pi);
                _body.AimAt(enemy.GlobalPosition+Vector3.Up*(entry==8921?.1f:.45f));await Wait(.3f);
                async Task Shot(){_rig.ScriptedInput=new ArsenalInput(true,false,false);await Wait(.045f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.8f);}
                await Shot();float body1=enemy.Health;await Shot();bool body2=enemy.Dead;RemoveEnemy(enemy);await Wait(.1f);
                enemy=SpawnEnemy(row,home+forward*5,78);enemy.SetPhysicsProcess(false);enemy.SetSpawnFacing(_body.Yaw+Mathf.Pi);await Wait(.3f);
                Vector3 head=enemy.HeadCenter;_body.AimAt(head);await Wait(.2f);
                SaveScreenshot(Path.Combine(root,$"head-{entry}-{enemy.DisplayId}.png"));await Shot();bool head1=enemy.Dead;float headHealth=enemy.Health;
                results.Add(new{entry,display=enemy.DisplayId,body1,body2,head1,headHealth,head=head.ToString(),feet=enemy.GlobalPosition.ToString()});pass&=body1>0&&body2&&head1;
                RemoveEnemy(enemy);await Wait(.1f);
            }
            var melee=SpawnEnemy(_roster!.Find("anvilrage-overseer")! with{SpeedFactor=0},home+forward*10,79);
            _body.AimAt(melee.GlobalPosition+Vector3.Up);await Wait(6.5f);
            bool sword=melee.CastsBySpell.GetValueOrDefault(melee.Row.Attack.SpellId)>0;RemoveEnemy(melee);
            var def=_encounters["roccor"];
            var bossRow=new EnemyRow{Id="roccor-fixture",Name=def.Name,Entry=def.PrimaryEntry,DisplayIds=def.DisplayIds,Archetype=EnemyArchetype.Boss,
                Health=def.Health,SpeedFactor=0,Attack=def.Melee,CapsuleRadius=def.CapsuleRadius,CapsuleHeight=def.CapsuleHeight,EyeHeight=def.EyeHeight};
            var boss=new Enemy(bossRow,_creatures!,_body,(_,_)=>{},()=>_enemies,_spellVisuals,_fxRoot!,80){Encounter=new EncounterRunner(def)};
            AddChild(boss);boss.GlobalPosition=home+forward*12;_enemies.Add(boss);_body.AimAt(boss.GlobalPosition+Vector3.Up*1.5f);
            await Wait(4.4f);SaveScreenshot(Path.Combine(root,"roccor-tremor.png"));await Wait(11);
            bool third=boss.CastsBySpell.GetValueOrDefault(6524)>0 && boss.CastsBySpell.GetValueOrDefault(13729)>0 && boss.CastsBySpell.GetValueOrDefault(13728)>0;
            pass&=sword&&third&&boss.Health==def.Health;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="_work/qa-profiles/fps-interface",inputSource="scripted starter shots at5yd into frozen60HP source actors; stationary melee/boss fixtures; boss damage callback suppressed; no route or performance claim",
                results,sword,third,bossHealth=boss.Health,bossCasts=boss.CastsBySpell},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[combat-feel-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
