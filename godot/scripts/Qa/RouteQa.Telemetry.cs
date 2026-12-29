using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Core.Weapons;
using Godot;
namespace Fps.Client.Qa;
public partial class RouteQa
{
    private readonly Stopwatch _wall=Stopwatch.StartNew();
    private double _sampleAt,_superAt,_beamUntil;
    private readonly List<Rid> _measuredViewports=new();
    private readonly List<(double at,string name)> _scheduledArt=new();
    private double? _exitWall;
    private readonly HashSet<int> _observedEnemies=new();
    private readonly Dictionary<string,int> _weaponShots=new();
    private readonly Dictionary<string,List<double>> _roomFrames=new();
        private readonly HashSet<string> _tellArt=new();
    private StreamWriter? _telemetry;
    private void InitializeTelemetry()
    {
        _wall.Restart();
        void Measure(Node n){if(n is Viewport v){_measuredViewports.Add(v.GetViewportRid());RenderingServer.ViewportSetMeasureRenderTime(v.GetViewportRid(),true);}foreach(var child in n.GetChildren())Measure(child);}
        Measure(GetTree().Root);
        _telemetry=new StreamWriter(Path.Combine(_root,"combat.jsonl")){AutoFlush=true};
        _telemetry.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{kind="run",arguments=OS.GetCmdlineUserArgs()})); // a run that is cut off still says what it was
        _rig.Fired+=shot=>{
            string key=$"{shot.WeaponId}/{shot.Mode}/{(shot.Empty?"empty":"fired")}";
            _weaponShots[key]=_weaponShots.GetValueOrDefault(key)+1;
            if(!shot.Empty&&_tellArt.Add("weapon/"+key))Capture($"weapon-{shot.WeaponId}-{shot.Mode}.png");
        };
    }
    private void RecordFrame(double ms)
    {
        if(_roomIndex<0||_roomIndex>=_route.Length||_t<3||_previousFrameCaptured)return;
        string id=_route[_roomIndex].Id;
        if(!_roomFrames.TryGetValue(id,out var list))_roomFrames[id]=list=new();
        list.Add(ms);
    }
    private void SampleCombat()
    {
        if(_telemetry is null||_finished)return;
        if(_game.EpisodeFinished&&_exitWall is null)_exitWall=_wall.Elapsed.TotalSeconds;
        foreach(var art in _scheduledArt.Where(x=>x.at<=_t).ToArray()){Capture(art.name);_scheduledArt.Remove(art);}
        if(_t<_sampleAt)return;
        _sampleAt=_t+.5;
        var alive=_game.Enemies.Where(e=>GodotObject.IsInstanceValid(e)&&!e.Dead).ToArray();
        foreach(var enemy in alive)
            if(_observedEnemies.Add(enemy.Id))
            {
                enemy.TellStarted+=e=>{
                    var a=e.Brain.CurrentAttack;
                    if(e.GlobalPosition.DistanceTo(_body.GlobalPosition)>40)return;
                    _telemetry?.WriteLine(JsonSerializer.Serialize(new{kind="tell",t=_t,enemy=e.Row.Id,guid=e.SourceGuid,spell=a.SpellId,shot=a.Archetype,tell=a.TellSeconds,range=a.Range,groundOnly=a.GroundOnly}));
                    if(_tellArt.Add($"{e.Row.Id}/{a.SpellId}/{a.Archetype}"))Capture($"tell-{e.Row.Id}-{a.SpellId}-{a.Archetype}.png");
                    if(e.Encounter is not null && a.Accent=="detonation" && _tellArt.Add("late/"+e.Row.Id))_scheduledArt.Add((_t+Math.Max(.1,a.TellSeconds-.25),$"warning-late-{e.Row.Id}.png"));
                };
                enemy.Fired+=e=>{
                    _telemetry?.WriteLine(JsonSerializer.Serialize(new{kind="fire",t=_t,enemy=e.Row.Id,guid=e.SourceGuid,spell=e.Brain.CurrentAttack.SpellId,shot=e.Brain.CurrentAttack.Archetype,position=e.GlobalPosition.ToString(),player=_body.GlobalPosition.ToString()}));
                    string key=$"flight-{e.Row.Id}-{e.Brain.CurrentAttack.SpellId}-{e.Brain.CurrentAttack.Archetype}";
                    if(e.GlobalPosition.DistanceTo(_body.GlobalPosition)<35&&CanSee(e)&&_tellArt.Add(key))_scheduledArt.Add((_t+.18,key+".png"));
                };
            }
        var nearby=alive.Where(e=>e.GlobalPosition.DistanceTo(_body.GlobalPosition)<40).ToArray();
        int visible=nearby.Count(CanSee),awake=nearby.Count(e=>e.CurrentState!="Idle");
        _telemetry.WriteLine(JsonSerializer.Serialize(new{kind="sample",t=Math.Round(_t,2),wall=_wall.Elapsed.TotalSeconds,room=_roomIndex>=0&&_roomIndex<_route.Length?_route[_roomIndex].Id:"setup",stage=_stage.ToString(),health=_game.Vitals.Health,damage=_game.PlayerDamageTaken,deaths=_deaths,kills=_game.Run!.Kills,weapon=_rig.Arsenal.ActiveId,shots=_rig.ShotsFired,hits=_rig.HitsLanded,mana=_rig.Arsenal.Ammo(AmmoKind.Mana),shotAmmo=_rig.Arsenal.Ammo(AmmoKind.Shot),arrows=_rig.Arsenal.Ammo(AmmoKind.Arrows),gpuMs=_measuredViewports.Sum(r=>RenderingServer.ViewportGetMeasuredRenderTimeGpu(r)),renderCpuMs=_measuredViewports.Sum(r=>RenderingServer.ViewportGetMeasuredRenderTimeCpu(r))+RenderingServer.GetFrameSetupTimeCpu(),physicsMs=Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess)*1000,processMs=Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000,visible,awake,nearby=nearby.Length,tells=nearby.Count(e=>e.CurrentState is "Tell" or "DashTell"),speed=_body.State.HorizontalSpeed,position=_body.GlobalPosition.ToString(),bosses=alive.Where(e=>e.Encounter is {Woke:true}).Select(e=>new{id=e.Row.Id,hp=e.Health,state=e.CurrentState,spell=e.Brain.CurrentAttack.SpellId,position=e.GlobalPosition.ToString(),elapsed=e.Encounter!.Elapsed,casts=e.CastsBySpell.ToArray()})}));
        if((int)(_t*2)%20==0)GD.Print($"[route-sample] {_t:F1}s {_stage} hp{_game.Vitals.Health} awake{awake} visible{visible} {_rig.Arsenal.ActiveId} at{_body.GlobalPosition}");
    }
    private void SetCombatFire(Enemy enemy,float distance,int slot)
    {
        var arsenal=_rig.Arsenal;
        if(_t<_beamUntil){_rig.ScriptedInput=new ArsenalInput(false,true,false);return;}
        if(arsenal.ChargeFraction>0){_rig.ScriptedInput=ArsenalInput.None;return;}
        var active=arsenal.Active;
        var secondary=active?.Mode(ModeSlot.Secondary);
        bool useful=enemy.Encounter is not null||enemy.Health>=50;
        bool super=active?.Slot==slot && secondary is not null && useful && _t>=_superAt && arsenal.CooldownRemaining(ModeSlot.Secondary)<=0
            && (active.Ammo==AmmoKind.None||arsenal.Ammo(active.Ammo)>=Math.Max(secondary.AmmoCost,12))
            && (secondary.Archetype!=ShotArchetype.Charge||distance>5||active.Ammo==AmmoKind.None);
        if(super){_superAt=_t+5;if(secondary!.Archetype==ShotArchetype.Beam)_beamUntil=_t+.7;}
        _rig.ScriptedInput=new ArsenalInput(!super,super,false,SelectSlot:slot);
    }
    // DEC-075: choose an open local escape lane rather than pushing into the wall.
    private double _steerAt;
    private Vector3 _steer;
    private void AvoidWalls(ref float forward,ref float strafe,Enemy enemy,bool escape)
    {
        Vector3 facing=-_body.Camera.GlobalBasis.Z with{Y=0},right=_body.Camera.GlobalBasis.X with{Y=0};
        facing=facing.Normalized();right=right.Normalized();
        Vector3 wish=(facing*forward+right*strafe).Normalized();
        if(wish.LengthSquared()<.01f)return;
        if(_t>=_steerAt)
        {
            _steerAt=_t+.12;_steer=wish;float best=float.NegativeInfinity;
            Vector3 feet=_body.GlobalPosition,eye=feet+Vector3.Up*.8f;
            for(int i=0;i<12;i++)
            {
                var dir=wish.Rotated(Vector3.Up,i*Mathf.Tau/12);
                using var q=PhysicsRayQueryParameters3D.Create(eye,eye+dir*3,Arpg.Client.World.RegionScene.WorldLayer|Arpg.Client.World.RegionScene.TerrainLayer);
                var hit=GetViewport().GetWorld3D().DirectSpaceState.IntersectRay(q);
                float clear=hit.Count==0?3:eye.DistanceTo((Vector3)hit["position"]);
                Vector3 next=feet+dir*Math.Clamp(_body.State.HorizontalSpeed*.5f,3,7),nav=NavigationServer3D.MapGetClosestPoint(Map,next);
                if(Math.Abs(nav.Y-feet.Y)>1.5f||new Vector2(nav.X-next.X,nav.Z-next.Z).Length()>1.5f)clear=0;
                using var support=PhysicsRayQueryParameters3D.Create(next+Vector3.Up*.5f,next-Vector3.Up*2.5f,Arpg.Client.World.RegionScene.WorldLayer|Arpg.Client.World.RegionScene.TerrainLayer);
                var floor=GetViewport().GetWorld3D().DirectSpaceState.IntersectRay(support);
                if(floor.Count==0 || ((Vector3)floor["normal"]).Y<.6f)clear=0;
                // Check the intervening footing too. The far probe can skip a gap at sprint speed.
                if(clear>0)
                {
                    foreach(float offset in new[]{1.6f,3.5f})
                    {
                        var step=feet+dir*offset;
                        using var probe=PhysicsRayQueryParameters3D.Create(step+Vector3.Up,step-Vector3.Up*2,Arpg.Client.World.RegionScene.WorldLayer|Arpg.Client.World.RegionScene.TerrainLayer);
                        if(GetViewport().GetWorld3D().DirectSpaceState.IntersectRay(probe).Count==0){clear=0;break;}
                    }
                }
                float score=dir.Dot(wish)+Math.Min(clear,2.5f)*2;
                if(escape)score+=dir.Dot((feet-enemy.GlobalPosition).Normalized())*2;
                if(clear<1)score-=8;
                if(score>best){best=score;_steer=dir;}
            }
            if(best<-4)_steer=Vector3.Zero;
        }
        forward=_steer.Dot(facing);strafe=_steer.Dot(right);
    }
    private void FinishTelemetry(JsonObject report)
    {
        _telemetry?.Dispose();_telemetry=null;
        report["exitGameSeconds"]=_game.EpisodeSeconds;
        report["exitWallSeconds"]=_exitWall;
        report["wallSeconds"]=Math.Round(_wall.Elapsed.TotalSeconds,2);
        report["movementBoostPercent"]=_game.SpeedBoostPercent;
        report["vsync"]=DisplayServer.WindowGetVsyncMode().ToString();
        report["resolution"]=GetViewport().GetVisibleRect().Size.ToString();
        report["weaponShots"]=JsonSerializer.SerializeToNode(_weaponShots);
        var performance=_roomFrames.Select(kv=>{var a=kv.Value.OrderBy(x=>x).ToArray();return new{room=kv.Key,frames=a.Length,medianMs=a[a.Length/2],p95Ms=a[(int)(a.Length*.95)],p99Ms=a[Math.Min(a.Length-1,(int)(a.Length*.99))],over33ms=a.Count(x=>x>33.34),maximumMs=a[^1]};});
        File.WriteAllText(Path.Combine(_root,"room-frame-pacing.json"),JsonSerializer.Serialize(performance,new JsonSerializerOptions{WriteIndented=true}));
    }
}
