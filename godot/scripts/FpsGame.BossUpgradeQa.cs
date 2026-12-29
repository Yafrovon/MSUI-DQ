using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Fps.Core.Encounters;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartBossUpgradeQa()
    {
        string root=QaRoot("boss-upgrade-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            _body!.Scripted=true;_rig!.Scripted=true;_rig.DamagePlayer=null;
            StageEpisode();
            Vector3 entrance=_body.GlobalPosition;float yaw=_body.Yaw;
            var roccor=_arenas.Single(a=>a.encounter.Key=="roccor").boss;
            var first=_arenas.Single(a=>a.encounter.Key=="gerstahn").boss;
            foreach(var e in _enemies)if(e!=roccor)e.SetPhysicsProcess(false);
            Vector3 start=roccor.GlobalPosition;
            roccor.AlertFromGroup();await Wait(5);
            float drift=((roccor.GlobalPosition-start) with{Y=0}).Length();
            bool held=roccor.ActivationHeld && !roccor.Encounter!.Woke && drift<.01f;
            // Actual starter shot into the source-staged first boss, held still for the aim fixture.
            _body.Place(first.GlobalPosition+Vector3.Right*5,yaw);SettleOnFloor();
            _body.AimAt(first.GlobalPosition+Vector3.Up*.8f);await Wait(.3f);
            _rig.ScriptedInput=new(true,false,false);await Wait(.05f);_rig.ScriptedInput=ArsenalInput.None;
            bool heldDuringFight=first.Encounter!.Woke && roccor.ActivationHeld;
            var before=_run!.Save();
            var previous=_rig.Arsenal.Save();
            _run.CountKill("boss:gerstahn");
            bool awaitingStaff=roccor.ActivationHeld;
            _rig.Arsenal.Give(_run.DropOrder[0]);
            bool opened=heldDuringFight && awaitingStaff && !roccor.ActivationHeld;
            roccor.ProcessMode=ProcessModeEnum.Inherit;
            _campaignClock=2;
            await Wait(.7f);float releasedMotion=((roccor.GlobalPosition-start) with{Y=0}).Length();
            _run.Restore(before);_rig.Arsenal.Restore(previous);first.ResetToSpawn();roccor.ResetToSpawn();await Wait(.3f);
            bool relocked=roccor.ActivationHeld;
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body.Place(entrance,yaw);SettleOnFloor();await Wait(.4f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,yaw);await Wait(.3f);Vector3 home=_body.GlobalPosition;
            var dwarf=SpawnEnemy(_roster!.ByEntry(8889)!,home+forward*5,85);
            dwarf.SetPhysicsProcess(false);dwarf.SetSpawnFacing(yaw+Mathf.Pi);await Wait(.3f);
            _body.AimAt(dwarf.HeadCenter);await Wait(.15f);
            int flashes=_messages!.HeadshotFlashes;
            _rig.ScriptedInput=new(true,false,false);await Wait(.06f);_rig.ScriptedInput=ArsenalInput.None;await Wait(.12f);
            bool headshot=dwarf.Dead && _messages.HeadshotVisible && _messages.HeadshotFlashes>flashes;
            SaveScreenshot(Path.Combine(root,"headshot.png"));RemoveEnemy(dwarf);await Wait(1.2f);
            bool headExpired=!_messages.HeadshotVisible;
            var attacks=new List<object>();var volleyTimes=new List<float>();var counted=new HashSet<ulong>();bool radial=true;int whirlPulses=0,shoutShots=0;
            foreach(string key in new[]{"grebmar","roccor"})
            {
                var def=_encounters[key];
                var row=new EnemyRow{Id=key+"-fixture",Name=def.Name,Entry=def.PrimaryEntry,DisplayIds=def.DisplayIds,
                    Archetype=EnemyArchetype.Boss,Health=def.Health,SpeedFactor=0,Attack=def.Melee,
                    CapsuleRadius=def.CapsuleRadius,CapsuleHeight=def.CapsuleHeight,EyeHeight=def.EyeHeight};
                _body.Place(home,yaw);await Wait(.2f);
                var boss=new Enemy(row,_creatures!,_body,(_,_)=>{},()=>_enemies,_spellVisuals,_fxRoot!,85){Encounter=new EncounterRunner(def)};
                AddChild(boss);boss.GlobalPosition=home+forward*12;_enemies.Add(boss);BindVoice(boss);
                var captures=new Queue<(string name,float due)>();var captured=new HashSet<string>();
                boss.Fired+=b=>
                {
                    var a=b.Brain.CurrentAttack;float at=b.Encounter!.Elapsed;
                    var projectiles=_fxRoot!.GetChildren().OfType<EnemyProjectile>().Where(p=>ReferenceEquals(p.Attack,a) && counted.Add(p.GetInstanceId())).ToArray();
                    attacks.Add(new{key,at,a.SpellId,a.Accent,a.WaveSpeed,projectiles=projectiles.Length});
                    if(a.SpinSpeedFactor>0)whirlPulses++;
                    if(a.Signature==Fps.Core.Enemies.SpellForm.Pack)shoutShots+=projectiles.Length;
                    if(a.Accent=="boulder")
                    {
                        if(volleyTimes.Count==0||at-volleyTimes[^1]>5)volleyTimes.Add(at); // two salvos, one volley
                        radial&=projectiles.Length==24 && projectiles.Select(p=>p.FlightVelocity.Normalized()).Distinct().Count()==24;
                        radial&=projectiles.All(p=>p.GetChildCount()>0 && Math.Abs(p.FlightVelocity.Y)<.001f);
                    }
                    string name=a.Accent=="boulder"?"boulders":a.SpinSpeedFactor>0?"whirlwind":a.LaneSpacing>0?"pack":a.IsMark?"marks":a.Accent=="detonation"?"detonation":a.WaveSpeed>0?"ground-wave":"";
                    if(name.Length>0 && captured.Add(key+name))captures.Enqueue((key+"-"+name,at+(a.Accent=="boulder"?.55f:a.WaveSpeed>0||a.LaneSpacing>0?.5f:a.IsMark?a.MarkSeconds+.05f:.12f)));
                };
                _camera!.Current=true;
                for(int i=0;i<(key=="roccor"?720:280);i++)
                {
                    _body.AimAt(boss.GlobalPosition+Vector3.Up*(key=="roccor"?1.1f:.8f));
                    _camera.GlobalPosition=boss.GlobalPosition-forward*16+Vector3.Up*7;
                    _camera.LookAt(boss.GlobalPosition+Vector3.Up*.8f);
                    await Wait(.05f);
                    if(captures.TryPeek(out var capture) && boss.Encounter!.Elapsed>=capture.due)
                    {SaveScreenshot(Path.Combine(root,capture.name+".png"));captures.Dequeue();}
                }
                RemoveEnemy(boss);await Wait(.2f);
                foreach(var fx in _fxRoot!.GetChildren())fx.QueueFree();await Wait(.2f);
            }
            bool pass=held&&opened&&releasedMotion>.1f&&relocked&&headshot&&headExpired&&radial&&volleyTimes.Count>=2&&whirlPulses>=6&&shoutShots>=3;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="_work/qa-profiles/fps-interface",inputSource="source-stage activation check with other actors frozen; actual shotgun engagement and headshot; isolated source boss timelines, chase speed0, boss damage callback suppressed, raised inspection camera for boss captures; no route/performance claim",
                held,drift,heldDuringFight,awaitingStaff,opened,releasedMotion,relocked,headshot,headExpired,radial,volleyTimes,whirlPulses,shoutShots,attacks},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[boss-upgrade-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
