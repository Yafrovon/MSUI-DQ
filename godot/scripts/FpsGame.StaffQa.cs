using Arpg.Client.World;
using Fps.Client.Weapons;
using Fps.Core.Weapons;
using Godot;
using System.Text.Json;
namespace Fps.Client;
public partial class FpsGame
{
    private async void StartStaffQa()
    {
        string root=QaRoot("staff-qa");
        try
        {
            async Task Wait(float s)=>await ToSignal(GetTree().CreateTimer(s),SceneTreeTimer.SignalName.Timeout);
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _body!.Scripted=true;_rig!.Scripted=true;_rig.DamagePlayer=null;await Wait(.4f);
            Vector3 forward=(-_body.Camera.GlobalBasis.Z with{Y=0}).Normalized();
            _body.Place(_body.GlobalPosition+forward*8,_body.Yaw);await Wait(.3f);
            var rows=new List<object>();bool pass=true;
            foreach(var weapon in _table!.Weapons.Where(w=>w.Family=="staff").ToArray())
            foreach(var profile in weapon.ItemProfiles)
            {
                int index=Array.FindIndex(_table.Weapons,w=>w.Id==weapon.Id);
                _table.Weapons[index]=weapon with{Modes=profile.Modes};
                foreach(var mode in profile.Modes)
                {
                    _rig.Arsenal.Restore(new Arsenal.Snapshot(new[]{weapon.Id},new[]{new KeyValuePair<AmmoKind,int>(AmmoKind.Mana,100)},weapon.Id));
                    string asset=$"models/vanilla/item/staff-{profile.ItemEntry}";
                    _viewModel!.SetWeapon(weapon.Id,"staff",PackGltf.LoadScene(_items!.PathOf(asset),_items.Root),ViewModel.ScaleFor("staff"));
                    await Wait(.25f);_body.AimAt(_body.Camera.GlobalPosition+forward*40);
                    int sounds=_audio!.WeaponSoundCount,casts=_rig.ViewmodelCasts,projectiles=_rig.ProjectilesLaunched,shots=_rig.ShotsFired;
                    _rig.ScriptedInput=new(mode.Slot==ModeSlot.Primary,mode.Slot==ModeSlot.Secondary,mode.Slot==ModeSlot.Tertiary);
                    await Wait(.04f);if(mode.Archetype!=ShotArchetype.Beam)_rig.ScriptedInput=ArsenalInput.None;
                    float peak=-100;int active=0;
                    for(int sample=0;sample<5;sample++){await Wait(.04f);peak=Math.Max(peak,_audio.SpellPeakDb);active=Math.Max(active,_audio.ActiveWeaponSounds);}
                    if(profile==weapon.ItemProfiles[0])SaveScreenshot(Path.Combine(root,$"{weapon.Id}-{mode.Slot}.png"));
                    _rig.ScriptedInput=ArsenalInput.None;
                    bool launched=_rig.ProjectilesLaunched>projectiles;
                    bool ok=_rig.ShotsFired>shots&&_rig.ViewmodelCasts==casts&&_audio.WeaponSoundCount>sounds&&active>0&&peak>-50&&_audio.LastWeaponKit==mode.FireSoundKitId;
                    if(mode.Archetype is ShotArchetype.Bolt or ShotArchetype.Rocket)ok&=launched;
                    rows.Add(new{weapon=weapon.Id,item=profile.ItemEntry,mode=mode.Slot.ToString(),soundKit=_audio.LastWeaponKit,soundAsset=_audio.LastWeaponAsset,
                        peakDb=peak,activeVoices=active,viewmodelCasts=_rig.ViewmodelCasts-casts,launched,pass=ok});pass&=ok;
                    await Wait(1.6f);
                }
            }
            // Let the last kit animation and one-shot voices retire before shutdown.
            await Wait(1.4f);
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,build=typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,
                inputSource="all5authored staff item profiles/15modes through scripted fire input;100Mana per mode; source item models; empty source world; self-damage callback suppressed; actual player-spell bus peaks with music playing",
                profile="_work/qa-profiles/fps-interface",rows},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[staff-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
