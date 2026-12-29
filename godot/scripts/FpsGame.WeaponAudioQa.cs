using Arpg.Client.World;
using Fps.Client.Weapons;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    // DEC-096. Every weapon and mode through real fire input. A shot has to be heard while the finger is still down,
    // so the first 120 ms are measured on the live combat bus, then the held primary for how much of it is audible.
    private async void StartWeaponAudioQa()
    {
        string root=QaRoot("weapon-audio-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            async Task Frame()=>await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;_rig.DamagePlayer=null;await Wait(.4f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.3f);
            // Record the bus itself. Polling its peak once per rendered frame misses a 30 ms bow twang behind any hitch.
            int bus=AudioServer.GetBusIndex(Arpg.Client.GameAudio.CombatBus);
            // A capture that has overflowed stays full, so every measurement gets its own.
            int slot=AudioServer.GetBusEffectCount(bus);AudioEffectCapture tape=new(){BufferLength=3};AudioServer.AddBusEffect(bus,tape);
            void Record(){AudioServer.RemoveBusEffect(bus,slot);tape=new(){BufferLength=4};AudioServer.AddBusEffect(bus,tape);}
            float rate=AudioServer.GetMixRate();
            float[] Take(){int n=tape.GetFramesAvailable();return tape.GetBuffer(n).Select(f=>Math.Max(Math.Abs(f.X),Math.Abs(f.Y))).ToArray();}
            float Db(IEnumerable<float> s)=>Mathf.LinearToDb(Math.Max(1e-5f,s.DefaultIfEmpty(0).Max()));
            var rows=new List<object>();bool pass=_audio is not null&&DisplayServer.GetName()!="headless";
            // Each kit alone first: its loudness and its delay without a hitch, an impact or a shout on top.
            var alone=new List<object>();
            var only=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--weapons="))?[10..].Split(',');
            // --items: every first weapon and every upgrade in turn, not only this run's own.
            var tested=(OS.GetCmdlineUserArgs().Contains("--items")?StageEveryItem().Select(v=>(v.Weapon with{Modes=v.Item.Modes},v.Item.ItemEntry)):_table!.Weapons.Select(w=>(w,0)))
                .Where(v=>only is null||only.Contains(v.Item1.Id)).ToArray();
            foreach(int kit in tested.SelectMany(v=>v.Item1.Modes).SelectMany(m=>new[]{m.FireSoundKitId,m.LayerSoundKitId}).Where(k=>k>0).Distinct())
            for(int n=0;n<3;n++)
            {
                Record();_audio!.WeaponFire((uint)kit);await Wait(.5f);
                float[] sample=Take();int first=Array.FindIndex(sample,s=>s>.063f);float peak=Db(sample.Take((int)(rate*.16f)));
                bool ok=first>=0&&first*1000/rate<70&&peak is >-17 and <3;
                alone.Add(new{kit,asset=_audio.LastWeaponAsset,firstAudibleMs=first*1000/rate,peakDb=peak,pass=ok});pass&=ok;
                GD.Print($"[weapon-audio] alone {kit} {_audio.LastWeaponAsset[^6..]} audible {first*1000/rate:F0} ms, peak {peak:F1} dB {(ok?"PASS":"FAIL")}");
            }
            foreach(var (weapon,item) in tested)
            foreach(var mode in weapon.Modes.Where(m=>!OS.GetCmdlineUserArgs().Contains("--secondary-only")||m.Slot==ModeSlot.Secondary))
            {
                void Fill()=>_rig.Arsenal.Restore(new Arsenal.Snapshot(new[]{weapon.Id},Enum.GetValues<AmmoKind>().Select(k=>new KeyValuePair<AmmoKind,int>(k,100)).ToArray(),weapon.Id){Upgrades=item>0?[new(weapon.Id,item)]:[]});
                Fill();await Wait(.3f);
                _body.AimAt(_body.Camera.GlobalPosition+forward*40);
                var held=new ArsenalInput(mode.Slot==ModeSlot.Primary,mode.Slot==ModeSlot.Secondary,mode.Slot==ModeSlot.Tertiary);
                int sounds=_audio!.WeaponSoundCount;
                // Hold until it fires: a charge lets go by itself when full. The tape runs from the press; times count from the shot.
                Record();_rig.ScriptedInput=held;
                double clock=Time.GetTicksMsec();
                while(_audio.WeaponSoundCount==sounds&&Time.GetTicksMsec()-clock<1900)await Frame();
                bool sounded=_audio.WeaponSoundCount>sounds;double triggered=Time.GetTicksMsec()-clock;
                if(mode.Archetype!=ShotArchetype.Beam)_rig.ScriptedInput=ArsenalInput.None;
                await Wait(.55f);
                float[] sample=Take();
                sample=sample.Skip(Math.Max(0,(int)((triggered-25)*rate/1000))).ToArray(); // the shot is noticed a frame late
                int first=Array.FindIndex(sample,s=>s>.063f); // -24 dB
                double heard=first<0?-1:first*1000.0/rate;
                float early=Db(sample.Take((int)(rate*.16f))),peak=Db(sample);
                uint kit=_audio.LastWeaponKit;float start=_audio.LastWeaponStart,gain=_audio.LastWeaponGain;string asset=_audio.LastWeaponAsset;
                _rig.ScriptedInput=ArsenalInput.None;await Wait(1.2f);
                float covered=1;
                if(mode.Slot==ModeSlot.Primary)
                {
                    Fill();await Wait(.1f);_rig.ScriptedInput=held;Record();
                    await Wait(1.5f);_rig.ScriptedInput=ArsenalInput.None;
                    // Fraction of 20 ms slices with something to hear.
                    var slices=Take().Chunk(Math.Max(1,(int)(rate*.02f))).ToArray();
                    covered=slices.Count(c=>c.Max()>.063f)/(float)Math.Max(1,slices.Length);await Wait(1.1f);
                }
                bool ok=sounded&&kit==mode.FireSoundKitId&&heard is >=0 and <260&&peak>-14&&peak<0; // a first use may hitch while its effect loads
                rows.Add(new{weapon=weapon.Id,item,mode=mode.Slot.ToString(),kit,asset,startSeconds=start,gainDb=gain,firstAudibleMs=heard,noticedMs=triggered,voices=_audio.ActiveWeaponSounds,envelopeDb=sample.Chunk((int)(rate*.02f)).Select(c=>MathF.Round(Db(c),1)).ToArray(),earlyPeakDb=early,peakDb=peak,heldAudible=covered,pass=ok});
                GD.Print($"[weapon-audio] {weapon.Id} {item} {mode.Slot} kit {kit} start {start:F3}s trim {gain:F1} dB, audible {heard:F0} ms, first 160 ms {early:F1} dB, peak {peak:F1} dB, held {covered:P0} {(ok?"PASS":"FAIL")}");
                pass&=ok;
            }
            await Wait(1f);
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                inputSource="every weapon mode through scripted fire input; samples recorded from the live combat bus, timed from the trigger; no enemies; music on its own bus",
                profile="_work/qa-profiles/fps-interface",alone,rows,shapes=_audio?.WeaponShapes()},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[weapon-audio] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
