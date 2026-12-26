using System.Text.Json;
using Fps.Core.Player;
using Fps.Core.Weapons;
using Fps.Core.Enemies;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartPresentationQa()
    {
        string root=QaRoot("presentation-qa");
        try
        {
            async Task Physics(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Capture(string name){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root,name+".png"));}
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;_body.ScriptedInput=new Player.PlayerBody.ScriptedMove(0,0,false);
            await Physics(50);Vector3 home=_body.GlobalPosition;
            _shell!.Show("main");await Capture("main-menu");_shell.Show("pause");await Capture("pause-menu");_shell.Show("options");await Capture("options");_shell.Close();
            _vitals.ResetToCheckpoint(100,75,ArmorTier.Light);SelectVoice("orc","female");await Capture("portrait-orc-female");
            int vocals=_audio?.VocalCount??0;
            foreach(string race in new[]{"human","orc","dwarf","nightelf","scourge","tauren","gnome","troll"})foreach(string sex in new[]{"male","female"}){SelectVoice(race,sex);await Physics(12);}
            SelectVoice("human","male");
            _rig.Arsenal.Select(1);_rig.ScriptedInput=new ArsenalInput(false,true,false);
            await Physics(58);_rig.ScriptedInput=ArsenalInput.None;await Physics(3);await Capture("wand-cooldown");
            float wandCooldown=_rig.Arsenal.CooldownRemaining(ModeSlot.Secondary);
            await Physics(250);await Capture("hud-ready");
            foreach(string weapon in new[]{"fire-staff","frost-staff"})
            {
                _rig.Arsenal.Give(weapon);_rig.Arsenal.AddAmmo(AmmoKind.Mana,120);
                _body.AimAt(_body.GlobalPosition+Vector3.Forward*20+Vector3.Up*1.4f);
                _rig.ScriptedInput=new ArsenalInput(false,true,false);await Physics(12);await Capture(weapon+"-super");
                _rig.ScriptedInput=ArsenalInput.None;await Physics(35);
            }
            _vitals.ResetToCheckpoint(100,0,ArmorTier.None);_body.Place(home,0);
            var tremor=new EnemyRow{Id="roccor-ground-fixture",Name="Lord Roccor",Entry=9025,DisplayIds=new[]{5781},Archetype=EnemyArchetype.Elemental,Health=150,SpeedFactor=0,DetectionRange=20,
                Attack=new EnemyAttack{Archetype="Burst",SpellId=6524,TellSeconds=1,Damage=20,Range=12,GroundOnly=true,ArcDegrees=360,CadenceSeconds=2}};
            var roc=SpawnEnemy(tremor,home+Vector3.Forward*5,5555);_body.AimAt(roc.GlobalPosition+Vector3.Up);
            await Physics(140);int grounded=roc.GroundBurstHits;
            for(int i=0;i<300;i++){_body.ScriptedInput=new Player.PlayerBody.ScriptedMove(0,0,true);await Physics(1);}
            await Capture("tremor-jump");int jumps=roc.GroundBurstJumps;RemoveEnemy(roc);_body.ScriptedInput=new Player.PlayerBody.ScriptedMove(0,0,false);
            _vitals.ResetToCheckpoint(100,0,ArmorTier.None);int lavaLost=-1;
            if(_liquids?.FirstLava is {} lava)
            {
                _body.Place(lava-Vector3.Up*.2f,0);_body.ProcessMode=ProcessModeEnum.Disabled;_body.AimAt(lava+Vector3.Forward*12);
                await Physics(2);int before=PlayerDamageTaken;await Physics(60);lavaLost=PlayerDamageTaken-before;await Capture("lava-contact");
                _body.ProcessMode=ProcessModeEnum.Inherit;_body.Place(home,0);
            }
            _audio?.AuditDecoding(Path.Combine(root,"audio-decoding.json"));
            bool pass=wandCooldown>3&&grounded>0&&jumps>0&&lavaLost is >=29 and <=31&&_audio is {MusicPlaying:true}&&_audio.VocalCount-vocals>=16;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,inputSource="injected presentation input; lava uses a held standing pose on a source MLIQ quad",groundedTremors=grounded,jumpedTremors=jumps,lavaDamageIn60Ticks=lavaLost,vocals=(_audio?.VocalCount??0)-vocals,audio=_audio?.Diagnostics()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[presentation-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
