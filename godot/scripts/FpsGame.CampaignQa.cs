using Fps.Core.Weapons;
using Fps.Client.Weapons;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
    private bool _doorsChanged;
    private async void StartCampaignQa()
    {
        string root = QaRoot("campaign-qa");
        try
        {
            async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
            _body!.Scripted = _rig!.Scripted = true;
            StageEpisode();
            await Wait(.6);
            for (int retry=0; retry<600 && NavigationServer3D.MapGetClosestPoint(GetWorld3D().NavigationMap,_body.GlobalPosition).DistanceTo(_body.GlobalPosition)>3; retry++)
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var start = _body.GlobalPosition;
            // DEC-093. Measure the building first with every door ignored; the locks are proven boss by boss below.
            async Task Doorways(bool ignore)
            {
                _doorways!.IgnoreDoors = ignore;
                var map = GetWorld3D().NavigationMap;
                uint before = NavigationServer3D.MapGetIterationId(map);
                ulong began = Time.GetTicksMsec();
                _doorsChanged |= _doorways.Refresh(_run!.HasKey);
                if (_doorsChanged)
                    for (int i=0;i<600 && NavigationServer3D.MapGetIterationId(map)==before;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if (_doorsChanged) GD.Print($"[campaign-qa] navigation rebuilt in {Time.GetTicksMsec()-began} ms");
                _doorsChanged = false;
                for (int i=0;i<3;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            await Doorways(true);
            var nodes = new List<object>();
            var from = start;
            bool connected = true;
            foreach (var room in _episode!.Rooms.Where(r => r.Encounter != null))
            {
                var to = BossFor(room.Encounter)?.SpawnPoint ?? _stage!.WorldToRegion(room.Waypoint);
                var path = Route(from,to);
                var direct = Route(start,to);
                var reverse = Route(to,from);
                float gap = direct.Length == 0 ? 999 : direct[^1].DistanceTo(to);
                if (gap > 3 || path.Length == 0 || path[^1].DistanceTo(to) > 3)
                    GD.Print($"[campaign-probe] {room.Encounter}: {from} -> {to} ends {path.LastOrDefault()} reverse {reverse.LastOrDefault()} entrance {direct.LastOrDefault()}");
                float miss = path.Length == 0 ? 999 : path[^1].DistanceTo(to);
                nodes.Add(new { room.Encounter, corners=path.Length, miss, gap });
                connected &= miss < 3 && gap < 3;
                from = to;
            }
            if (OS.GetCmdlineUserArgs().Contains("--paths-only"))
            {
                File.WriteAllText(Path.Combine(root, "paths.json"), JsonSerializer.Serialize(nodes));
                GetTree().Quit();
                return;
            }
            await Doorways(false);
            bool Reaches(string key)
            {
                var goal = BossFor(key)?.SpawnPoint ?? _stage!.WorldToRegion(_episode!.Rooms.Single(r=>r.Encounter==key).Waypoint);
                var path = Route(start,goal);
                return path.Length > 0 && path[^1].DistanceTo(goal) < 3;
            }
            var openAtStart = _episode.Rooms.Where(r=>r.Encounter!=null && Reaches(r.Encounter)).Select(r=>r.Encounter!).ToArray();
            bool gated = openAtStart.OrderBy(k=>k).SequenceEqual(new[]{"gerstahn","grebmar","ring-of-law","roccor"});
            GD.Print($"[campaign-qa] {_doorways!.Count} doorways; reachable at the start: {string.Join(", ",openAtStart)}");
            var floor = Pickups.Count();
            _vitals.ResetToCheckpoint(47,37,Fps.Core.Player.ArmorTier.Heavy);
            _rig.Arsenal.Give("sword");
            SaveCheckpoint();
            var victim = _enemies.First(e => e.Encounter == null);
            int guid = victim.SourceGuid;
            var gate = _stage!.Doors.First().Value;
            bool before = gate.Open;
            if (before) gate.CloseDoor(); else gate.OpenDoor();
            _stage.ActivateSwitch("brazier-west");
            _run!.GiveKey("shadowforge-key");
            _rig.Arsenal.Give("crossbow");
            victim.Hit(new HitInfo(999,victim.GlobalPosition,Vector3.Up,Vector3.Forward,ShotArchetype.Burst,null));
            SpawnPickup(_pickups!.Find("health-mega")!,start+Vector3.Right*10,false);
            bool held = BossFor("roccor")!.ActivationHeld && BossFor("dagran")!.ActivationHeld;
            DamagePlayer(999,Vector3.Up);
            await Wait(2.45);
            bool rewind = _vitals.Health==47 && _vitals.Armor==37 && _vitals.Tier==Fps.Core.Player.ArmorTier.Heavy
                && !_stage.ActivatedSwitches.Contains("brazier-west") && !_stage.Switches["brazier-west"].Open
                && _rig.Arsenal.ActiveId=="sword" && !_rig.Arsenal.Held.Contains("crossbow")
                && !_run.HasKey("shadowforge-key") && _run.Kills==0 && ! _stage.SourceEnemies[guid].Dead
                && gate.Open==before && Pickups.Count()==floor;
            foreach (var w in _table!.Weapons)
            {
                _rig.Arsenal.Give(w.Id);
                _rig.Arsenal.Select(w.Slot);
                await Wait(.32);
                SaveScreenshot(Path.Combine(root,w.Id+".png"));
                _rig.ScriptedInput=new(true,false,false);
                await Wait(.09);
                _rig.ScriptedInput=ArsenalInput.None;
            }
            // A real primary swing must connect ahead without damaging a target behind the player.
            bool melee = true;
            foreach (string id in new[] { "sword", "axe" })
            {
                var row = _roster!.Find("bloodhound")! with { SpeedFactor=0, Health=400 };
                var forward = (-_body.Camera.GlobalBasis.Z with {Y=0}).Normalized();
                var front = SpawnEnemy(row,start+forward*2.1f,37);
                var rear = SpawnEnemy(row,start-forward*2.1f,38);
                _rig.Arsenal.Select(_table.Find(id)!.Slot);
                await Wait(.52);
                _rig.ScriptedInput=new(true,false,false);
                await Wait(.09);
                _rig.ScriptedInput=ArsenalInput.None;
                await Wait(.04);
                SaveScreenshot(Path.Combine(root,id+"-contact.png"));
                melee &= front.Health < 400 && rear.Health == 400;
                GD.Print($"[campaign-qa] {id} front {front.Health}, back {rear.Health}");
                RemoveEnemy(front);
                RemoveEnemy(rear);
            }
            // Run the real gates, drop order and tally, independent of travel and player skill.
            // Direct lethal hits and accelerated Ring ticks are deliberately not a balance result.
            RestoreCheckpoint();
            var completed = new List<string>();
            void Kill(Enemies.Enemy enemy) =>
                enemy.Hit(new HitInfo(10000,enemy.GlobalPosition,Vector3.Up,Vector3.Forward,ShotArchetype.Burst,null));
            // Force two retries after unlocking the first staff. Both must rebuild the boss,
            // undo its rewards and put Roccor back behind the prerequisite.
            for (int retry=0; retry<2; retry++)
            {
                Kill(BossFor("gerstahn")!);
                var first = Pickups.Single(p=>p.Definition.WeaponId==_run.DropOrder[0]);
                rewind &= Collect(first).Consumed && !BossFor("roccor")!.ActivationHeld;
                RestoreCheckpoint();
                rewind &= _run.BossesDefeated==0 && _run.Kills==0 && !HasStaff && BossFor("roccor")!.ActivationHeld
                    && BossFor("gerstahn") is { Dead:false } && Pickups.Count()==floor;
            }
            bool locked = true, solvable = true, chest = false;
            var unreachable = new List<string>();
            void Check(string at,bool ok,[System.Runtime.CompilerServices.CallerArgumentExpression(nameof(ok))] string what="")
            {
                locked &= ok;
                if (!ok) GD.PrintErr($"[campaign-qa] lock check failed at {at}: {what}");
            }
            foreach (var room in _episode.Rooms.Where(r=>r.Encounter != null))
            {
                string key = room.Encounter!;
                await Doorways(false);
                if (key != "magmus" && !Reaches(key)) { unreachable.Add(key); solvable = false; }
                if (key != "dagran")
                {
                    Kill(BossFor("dagran")!);
                    Check(key,!_run.Defeated("dagran"));
                }
                if (key == "ring-of-law")
                {
                    _body.Place(_stage.WorldToRegion(room.Waypoint),0);
                    TickRing(31);
                    foreach (var mob in _ringMobs) Kill(mob);
                    TickRing(9);
                    TickRing(3);
                    Check(key,_ringChampions.Count==2 && _ringChampions[0].Row.Entry!=_ringChampions[1].Row.Entry && !_stage.Doors[15295].Open);
                    Kill(BossFor(key)!);
                    TickRing(.1f);
                    Check(key,!_run.Defeated(key) && !_stage.Doors[15295].Open && BossFor(key) is { Dead:false });
                }
                if (_tomb.Contains(key))
                {
                    if (key == _tomb[0])
                    {
                        TickTomb(TombRestSeconds+1);
                        Check(key,BossFor(key)!.ActivationHeld); // outside, they stay spirits
                        _body.Place(_tombInside,0);
                    }
                    else Check(key,BossFor(key)!.ActivationHeld); // the rest between two fights
                    foreach (string later in _tomb.Skip(Array.IndexOf(_tomb,key)+1)) Check(key,BossFor(later)!.ActivationHeld);
                    TickTomb(TombRestSeconds+1);
                }
                if (key == "magmus")
                {
                    Check(key,BossFor(key)!.ActivationHeld);
                    _run.GiveKey("shadowforge-torch");
                    _stage.ActivateSwitch("brazier-east");
                    Check(key,!_stage.Doors[15540].Open && !_stage.Doors[15651].Open);
                    _stage.ActivateSwitch("brazier-west");
                    Check(key,_stage.Doors[15540].Open && _stage.Doors[15651].Open);
                }
                if (key == "magmus")
                {
                    await Doorways(false); // the two braziers open the way in
                    if (!Reaches(key)) { unreachable.Add(key); solvable = false; }
                }
                var boss=BossFor(key) ?? throw new InvalidOperationException("Absent " + key);
                if (boss.ActivationHeld) throw new InvalidOperationException("Locked " + key);
                Kill(boss);
                if (!_run.Defeated(key)) throw new InvalidOperationException("Still alive " + key);
                if (key=="magmus") Check(key,_stage.Doors[35820].Open);
                if (key=="loregrain")
                {
                    var iron = Pickups.Single(p=>p.Definition.KeyId=="shadowforge-key");
                    Check(key,iron.GlobalPosition.DistanceTo(_stage.WorldToRegion(room.KeyAt)) < 3 && !_run.HasKey("shadowforge-key"));
                    await Doorways(false);
                    Check(key,!Reaches("baelgar"));
                    if (Reaches("baelgar"))
                        GD.PrintErr("[campaign-qa] way round: "+string.Join(" ",Route(start,BossFor("baelgar")!.SpawnPoint).Select(p=>$"{-p.Z:F0},{-p.X:F0},{p.Y:F0}")));
                    if (!Collect(iron).Consumed) throw new InvalidOperationException("Key pickup failed");
                }
                if (key=="doom")
                {
                    chest = _chest is { Visible:true } && Pickups.Count(p=>p.GlobalPosition.DistanceTo(_chestFront)<3) >= 3;
                    Check(key,_stage.Doors[15334].Open && _stage.Doors[15551].Open);
                }
                else if (_tomb.Contains(key)) Check(key,_chest is { Visible:false } && !_stage.Doors[15334].Open);
                if (key=="phalanx") Check(key,_stage.Doors[15298].Open);
                if (key == "gerstahn")
                {
                    Check(key,BossFor("roccor")!.ActivationHeld);
                    var staff = Pickups.Single(p => p.Definition.WeaponId == _run.DropOrder[0]);
                    if (!Collect(staff).Consumed) throw new InvalidOperationException("Staff pickup failed");
                }
                if (key == "ring-of-law")
                {
                    TickRing(.1f);
                    Check(key,!EpisodeFinished && _ring?.State == Fps.Core.Encounters.RingState.Complete);
                }
                completed.Add(key);
            }
            GD.Print($"[campaign-qa] gated={gated} solvable={solvable} {string.Join(", ",unreachable)} locked={locked} chest={chest}");
            bool progression = locked && gated && solvable && chest && EpisodeFinished && completed.Count==29 && _run.BossesDefeated==29;
            var report=new { build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run.Seed,
                input="scripted fire, direct kills, accelerated Ring timer and lethal damage, navmesh queries",profile="isolated QA",
                held, rewind, melee, connected, gated, openAtStart, solvable, unreachable, chest, progression, completed, floor, shots=_rig.ShotsFired, nodes };
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[campaign-qa] held={held} rewind={rewind} connected={connected} progression={progression} {root}");
            GetTree().Quit(held && rewind && melee && connected && progression ? 0 : 1);
        }
        catch (Exception ex) { GD.PrintErr(ex); GetTree().Quit(1); }
    }
}
