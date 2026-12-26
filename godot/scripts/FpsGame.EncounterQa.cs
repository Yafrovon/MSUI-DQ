using Fps.Client.Enemies;
using Fps.Core.Enemies;
using Fps.Core.Encounters;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    // ENC-01/02, PRES-05. Same cast, launch, collision and visual code as normal play.
    private async void StartEncounterQa()
    {
        string root = QaRoot("encounter-qa");
        try
        {
            async Task Wait(float seconds) => await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
            _body!.Scripted = _rig!.Scripted = true;
            await Wait(.4f);
            Vector3 forward = (-_body.Camera.GlobalBasis.Z with {Y=0}).Normalized();
            _body.Place(_body.GlobalPosition + forward*8, _body.Yaw);
            await Wait(.3f);
            var feet = _body.GlobalPosition;
            float yaw = _body.Yaw;
            var entries = new List<object>();
            bool pass = true;
            foreach (var room in _episode!.Rooms.Where(r=>r.Encounter != null))
            {
                var definition = _encounters[room.Encounter!];
                var variants = definition.Champions.Length == 0 ? new[] {definition} : definition.Champions;
                foreach (var def in variants)
                {
                    _body.Place(feet,yaw);
                    var row = new EnemyRow
                    {
                        Id = def.Key, Name = def.Name, Entry = def.PrimaryEntry, DisplayIds = def.DisplayIds,
                        Archetype = EnemyArchetype.Boss, Health = def.Health, Attack = def.Melee, SpeedFactor = 0,
                        CapsuleRadius = def.CapsuleRadius, CapsuleHeight = def.CapsuleHeight, EyeHeight = def.EyeHeight
                    };
                    var actor = new Enemy(row,_creatures!,_body,(_,_)=>{},()=>_enemies,_spellVisuals,_fxRoot!,87)
                        { Encounter = new EncounterRunner(def) };
                    AddChild(actor);
                    actor.GlobalPosition = feet + forward*Math.Clamp(actor.CastHeight*2.6f,13,21);
                    actor.SetSpawnFacing(yaw + Mathf.Pi);
                    _enemies.Add(actor);
                    BindVoice(actor);
                    _body.AimAt(actor.GlobalPosition + Vector3.Up*actor.CastHeight);
                    int tells = 0, releases = 0;
                    actor.TellStarted += _=>tells++;
                    actor.Fired += _=>releases++;
                    actor.Brain.Alert();
                    string name = $"{def.Key}-{def.PrimaryEntry}";
                    bool captured = false, woundUp = false;
                    int windupTicks=0;
                    for (int i=0; i<120 && releases==0; i++)
                    {
                        await Wait(.05f);
                        if (!woundUp && tells>0 && ++windupTicks>=6)
                        {
                            woundUp = true;
                            captured = actor.Brain.State==BrainState.DashTell;
                            if (DisplayServer.GetName()!="headless") SaveScreenshot(Path.Combine(root,name+"-windup.png"));
                        }
                    }
                    if (captured)
                    {
                        // Frame the ground hit from the side after the dash has locked its aim.
                        _body.Place(feet+forward*6+forward.Cross(Vector3.Up)*Math.Max(5f,actor.CastHeight*1.65f),yaw);
                        _body.AimAt(actor.GlobalPosition+Vector3.Up*actor.CastHeight);
                    }
                    await Wait(.2f);
                    if (DisplayServer.GetName()!="headless") SaveScreenshot(Path.Combine(root,name+".png"));
                    entries.Add(new {name,tells,releases,projectiles=actor.ProjectilesLaunched,actor.CastsBySpell});
                    pass &= tells>0 && releases>0;
                    GD.Print($"[encounter-qa] {name}: tells {tells}, releases {releases}");
                    RemoveEnemy(actor);
                    foreach (Node child in _fxRoot!.GetChildren()) child.QueueFree();
                    await Wait(.05f);
                }
            }
            File.WriteAllText(Path.Combine(root,"results.json"), JsonSerializer.Serialize(new {
                pass, build=GetType().Assembly.ManifestModule.ModuleVersionId, seed=_run!.Seed, profile="isolated QA",
                input="entrance staging, fixed chase speed zero, forced alert, damage callback suppressed, first release only", entries
            },new JsonSerializerOptions { WriteIndented = true }));
            GetTree().Quit(pass ? 0 : 1);
        }
        catch (Exception ex) { GD.PrintErr(ex); GetTree().Quit(1); }
    }
}
