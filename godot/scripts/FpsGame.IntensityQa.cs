using Arpg.Client.World;
using Fps.Client.Weapons;
using Fps.Core.Player;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;

public partial class FpsGame
{
    // DEC-076: isolated application-path shots/pickups and staged art; not route/difficulty evidence.
    private async void StartIntensityQa()
    {
        string root=QaRoot("intensity-qa");
        try
        {
            async Task Wait(float seconds)=>await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
            async Task Capture(string name)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                SaveScreenshot(Path.Combine(root,name+".png"));
            }
            _body!.Scripted=true;_rig!.Scripted=true;
            _body.SetSpeedBoost(25);
            await Wait(.5f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);
            await Wait(.4f);
            Vector3 home=_body.GlobalPosition;
            var row=_roster!.Find("anvilrage-overseer")! with{Health=600};
            var enemy=SpawnEnemy(row,home+forward*5,76);
            enemy.SetPhysicsProcess(false);
            enemy.SetSpawnFacing(_body.Yaw+Mathf.Pi);
            var hound=SpawnEnemy(_roster.Find("bloodhound")!,home+forward*7+_body.Camera.GlobalBasis.X*3,77);
            hound.SetPhysicsProcess(false);
            _body.AimAt(enemy.GlobalPosition+Vector3.Up*1.1f);
            await Wait(.5f);
            _rig.ScriptedInput=new ArsenalInput(true,false,false);
            await Wait(.14f);
            int gunHits=_rig.HitsLanded;
            int gunBlood=_fxRoot!.GetChildren().OfType<World.BloodHit>().Count();
            int gunSmoke=PackGltf.FindNodes<GunSmoke>(_viewModel!).Count();
            _rig.ScriptedInput=ArsenalInput.None;
            await Capture("gun-blood-smoke");
            await Wait(.22f);await Capture("gun-smoke-rising");
            await Wait(1.2f);
            _rig.Arsenal.Give("bow");_rig.Arsenal.AddAmmo(AmmoKind.Arrows,30);
            await Wait(.3f);
            _rig.ScriptedInput=new ArsenalInput(true,false,false);
            await Wait(.26f);
            int bowHits=_rig.HitsLanded-gunHits;
            int bowBlood=_fxRoot.GetChildren().OfType<World.BloodHit>().Count();
            _rig.ScriptedInput=ArsenalInput.None;
            await Capture("arrow-blood");
            await Wait(1);
            _rig.Arsenal.Select(1);
            _vitals.ResetToCheckpoint(75,0,ArmorTier.None);
            var health=SpawnPickup(_pickups!.Find("health-small")!,home+forward*30,false);
            int before=_audio!.PickupVoiceCount;
            var healthResult=Collect(health);health.QueueFree();
            bool healthVoice=healthResult.Consumed&&_audio.PickupVoiceCount==before+1;
            _vitals.ResetToCheckpoint(100,0,ArmorTier.None);
            var full=SpawnPickup(_pickups.Find("health-small")!,home+forward*30,false);
            int fullBefore=_audio.PickupVoiceCount;
            var fullResult=Collect(full);full.QueueFree();
            bool fullSilent=!fullResult.Consumed&&_audio.PickupVoiceCount==fullBefore;
            await Wait(8.2f);
            var weapon=SpawnPickup(_pickups.Weapon("fire-staff"),home+forward*30,true);
            before=_audio.PickupVoiceCount;
            var lootResult=Collect(weapon);weapon.QueueFree();
            bool lootVoice=lootResult.Consumed&&_audio.PickupVoiceCount==before+1;
            bool prison=_audio.PrisonPlaying&&InPrison;
            int ambient=_audio.AmbientVoiceCount;
            enemy.Hide();hound.Hide();
            _body.AimAt(home+forward*8+Vector3.Up*1.6f);
            foreach(var (offset,color,orb) in new[]{(-2f,new Color("#969dff"),false),(2f,new Color("#ff650d"),true)})
            {
                var accent=new FpsSpellAccent{Energy=4};_fxRoot.AddChild(accent);
                accent.GlobalPosition=home+forward*8+_body.Camera.GlobalBasis.X*offset+Vector3.Up*1.6f;
                accent.LookAt(accent.GlobalPosition-_body.Camera.GlobalBasis.X);
                if(orb)accent.Orb(accent.Position,Vector3.Zero,color,2);else accent.Bolt(color);
            }
            await Wait(.25f);await Capture("enemy-energy");
            bool bounds=PrisonContains(new Vector3(456,-100,-65)) && PrisonContains(new Vector3(300,-200,-65))
                && !PrisonContains(new Vector3(700,-200,-65));
            _body.Place(_coords!.FromWorld(700,-200,-65),_body.Yaw);_body.ProcessMode=ProcessModeEnum.Disabled;
            await Wait(2.3f);bool fadesOutside=!_audio.PrisonPlaying;
            _body.Place(home,_body.Yaw);await Wait(2.3f);bool resumes=_audio.PrisonPlaying;
            _audio.AuditDecoding(Path.Combine(root,"audio-decoding.json"));
            bool pass=gunHits>0&&gunBlood>0&&gunSmoke>0&&bowHits>0&&bowBlood>0&&healthVoice&&fullSilent&&lootVoice
                &&prison&&ambient>0&&bounds&&fadesOutside&&resumes&&Math.Abs(_body.Tuning.GroundSpeed-13.5f)<.001f;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,
                build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                profile="_work/qa-profiles/fps-interface",inputSource="isolated scripted gun/bow shots into frozen source actors with fixture health600; direct collection handler; staged enemy accents; prison boundary relocation; no route bot",
                gunHits,gunBlood,gunSmoke,bowHits,bowBlood,healthVoice,fullSilent,lootVoice,prison,ambient,bounds,fadesOutside,resumes,
                groundSpeed=_body.Tuning.GroundSpeed,audio=_audio.Diagnostics()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[intensity-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
