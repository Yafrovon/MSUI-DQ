using System.Text.Json;
using Fps.Client.Enemies;
using Fps.Client.Weapons;
using Fps.Core.Player;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    /// <summary>DEC-101. Lets a fixture put any item in the hand: every first weapon becomes the lowest rung of its own ladder.</summary>
    private List<(WeaponDefinition Weapon, WeaponUpgrade Item, bool First)> StageEveryItem()
    {
        var all=new List<(WeaponDefinition,WeaponUpgrade,bool)>();
        for(int i=0;i<_table!.Weapons.Length;i++)
        {
            var w=_table.Weapons[i];
            var first=w.ItemProfiles.Select(p=>new WeaponUpgrade{ItemEntry=p.ItemEntry,Name=_itemInfo.TryGetValue(p.ItemEntry,out var info)?info.name:w.Name,Modes=p.Modes}).ToArray();
            all.AddRange(first.Select(u=>(w,u,true)));all.AddRange(w.Upgrades.Select(u=>(w,u,false)));
            _table.Weapons[i]=w with{Upgrades=first.Concat(w.Upgrades).ToArray()};
        }
        return all.OrderBy(v=>v.Item1.Slot).ToList();
    }

    // DEC-101. Every item, both buttons, at four standing targets: three in a file and one beside them.
    // Stills at 1, 3, 7 and 14 frames after the shot, and what each target lost.
    private async void StartArsenalQa()
    {
        string root=QaRoot("arsenal-qa");
        try
        {
            async Task Frame(int n=1){for(int i=0;i<n;i++){if(!_dead)_vitals.ResetToCheckpoint(100,100,ArmorTier.Light);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
            void Shot(string name){var image=GetViewport().GetTexture().GetImage();image.Resize(800,450,Image.Interpolation.Bilinear);image.SaveJpg(Path.Combine(root,name+".jpg"),.88f);}
            Directory.CreateDirectory(root);
            _body!.Scripted=_rig!.Scripted=true;_duelFixture=true;
            StageEpisode();
            foreach(var e in _enemies.ToArray())RemoveEnemy(e);
            _run!.CountKill("boss:ring-of-law"); // the arena is only a well lit floor here
            await Frame(60);
            var room=_episode!.Rooms.Single(r=>r.Encounter=="ring-of-law");
            Vector3 home=_stage!.WorldToRegion(room.Waypoint)+Vector3.Up*.2f;
            Vector3 forward=((home-_stage.Doors[15309].GlobalPosition) with{Y=0}).Normalized(),side=forward.Cross(Vector3.Up);
            home-=forward*6;
            var only=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--weapons="))?[10..].Split(',');
            var rows=new List<object>();var problems=new List<string>();
            foreach(var (weapon,item,first) in StageEveryItem().Where(v=>only is null||only.Contains(v.Weapon.Id)))
            {
                foreach(var mode in item.Modes)
                {
                    foreach(var e in _enemies.ToArray())RemoveEnemy(e);
                    bool near=mode.Archetype==ShotArchetype.Burst;
                    Vector3[] stand=near?[forward*2.3f,forward*2.2f+side*2.1f,forward*2.2f-side*2.1f,forward*5]:[forward*8,forward*11,forward*14,forward*9.5f+side*4.2f];
                    _body.Place(home,0);
                    var dummies=stand.Select((s,i)=>SpawnEnemy(_roster!.Find("anvilrage-guardsman")! with{SpeedFactor=0,Health=4000,PainChance=0},home+s,40+i)).ToArray();
                    _rig.Arsenal.Upgrade(weapon.Id,item.ItemEntry);_rig.Arsenal.Select(weapon.Slot);
                    foreach(var kind in Enum.GetValues<AmmoKind>())_rig.Arsenal.AddAmmo(kind,500);
                    foreach(var d in dummies)d.Brain.ApplyStatus(new StatusEffect{Kind="Freeze",Factor=0,Seconds=60}); // targets, not opponents
                    await Frame(near?70:45);
                    _body.AimAt(dummies[0].GlobalPosition+Vector3.Up*(near?1.35f:1.25f));await Frame(4);
                    string stem=$"{weapon.Slot:D2}-{weapon.Id}-{item.ItemEntry}-{mode.Slot.ToString()[0]}";
                    float[] before=dummies.Select(d=>d.Brain.Health).ToArray();
                    int shots=_rig.ShotsFired,heads=dummies.Sum(d=>d.HeadshotHits);
                    _rig.ScriptedInput=new ArsenalInput(mode.Slot==ModeSlot.Primary,mode.Slot==ModeSlot.Secondary,mode.Slot==ModeSlot.Tertiary);
                    int waited=0;while(_rig.ShotsFired==shots&&waited++<150)await Frame();
                    if(mode.Archetype!=ShotArchetype.Beam)_rig.ScriptedInput=ArsenalInput.None;
                    await Frame(2);Shot(stem+"-1");await Frame(3);Shot(stem+"-2");await Frame(6);Shot(stem+"-3");await Frame(10);Shot(stem+"-4");
                    _rig.ScriptedInput=ArsenalInput.None;await Frame(45);
                    float[] lost=dummies.Select((d,i)=>MathF.Round(before[i]-d.Brain.Health,1)).ToArray();
                    bool fired=_rig.ShotsFired>shots,hit=lost.Sum()>0;
                    if(!fired||!hit)problems.Add($"{item.Name} {mode.Slot}: fired {fired}, hit {hit}");
                    if(mode.ChainYards>0&&lost.Count(l=>l>0)<4)problems.Add($"{item.Name}: the round found {lost.Count(l=>l>0)} of 4");
                    if(_viewItem!=item.ItemEntry)problems.Add($"{item.Name}: not in the hand");
                    rows.Add(new{weapon=weapon.Id,item=item.ItemEntry,item.Name,first,mode=mode.Slot.ToString(),mode.Look,mode.Tint,sounds=new[]{mode.FireSoundKitId,mode.LayerSoundKitId,mode.ImpactSoundKitId},lost,headshots=dummies.Sum(d=>d.HeadshotHits)-heads});
                    GD.Print($"[arsenal-qa] {item.Name} {mode.Slot}: lost {string.Join("/",lost)}");
                }
            }
            bool pass=problems.Count==0;
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(new{pass,problems,rows,build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run!.Seed,profile="isolated QA",
                input="scripted fire at standing targets with 4000 health; items, placement and ammunition injected"},new JsonSerializerOptions{WriteIndented=true}));
            foreach(string p in problems)GD.PrintErr("[arsenal-qa] "+p);
            GD.Print($"[arsenal-qa] {(pass?"PASS":"FAIL")} {root}");GetTree().Quit(pass?0:1);
        }
        catch(Exception ex){GD.PrintErr(ex);GetTree().Quit(1);}
    }
}
