using Fps.Core.Weapons;
using Fps.Client.Weapons;
using Godot;
using System.Text.Json;

namespace Fps.Client;

public partial class FpsGame
{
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
            bool locked = true;
            foreach (var room in _episode.Rooms.Where(r=>r.Encounter != null))
            {
                string key = room.Encounter!;
                if (key != "dagran")
                {
                    Kill(BossFor("dagran")!);
                    locked &= !_run.Defeated("dagran");
                }
                if (key == "ring-of-law")
                {
                    _body.Place(_stage.WorldToRegion(room.Waypoint),0);
                    TickRing(31);
                    foreach (var mob in _ringMobs) Kill(mob);
                    TickRing(9);
                }
                if (key == "magmus")
                {
                    locked &= BossFor(key)!.ActivationHeld;
                    _run.GiveKey("shadowforge-torch");
                    _stage.ActivateSwitch("brazier-east");
                    locked &= !_stage.Doors[15540].Open && !_stage.Doors[15651].Open;
                    _stage.ActivateSwitch("brazier-west");
                    locked &= _stage.Doors[15540].Open && _stage.Doors[15651].Open;
                }
                var boss=BossFor(key) ?? throw new InvalidOperationException("Absent " + key);
                if (boss.ActivationHeld) throw new InvalidOperationException("Locked " + key);
                Kill(boss);
                if (!_run.Defeated(key)) throw new InvalidOperationException("Still alive " + key);
                if (key=="magmus") locked &= _stage.Doors[35820].Open;
                if (key=="phalanx") locked &= _stage.Doors[15298].Open;
                if (key == "gerstahn")
                {
                    locked &= BossFor("roccor")!.ActivationHeld;
                    var staff = Pickups.Single(p => p.Definition.WeaponId == _run.DropOrder[0]);
                    if (!Collect(staff).Consumed) throw new InvalidOperationException("Staff pickup failed");
                }
                if (key == "ring-of-law")
                {
                    TickRing(.1f);
                    locked &= !EpisodeFinished && _ring?.State == Fps.Core.Encounters.RingState.Complete;
                }
                completed.Add(key);
            }
            bool progression = locked && EpisodeFinished && completed.Count==29 && _run.BossesDefeated==29;
            var report=new { build=GetType().Assembly.ManifestModule.ModuleVersionId,seed=_run.Seed,
                input="scripted fire, direct kills, accelerated Ring timer and lethal damage, navmesh queries",profile="isolated QA",
                held, rewind, melee, connected, progression, completed, floor, shots=_rig.ShotsFired, nodes };
            File.WriteAllText(Path.Combine(root,"results.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"[campaign-qa] held={held} rewind={rewind} connected={connected} progression={progression} {root}");
            GetTree().Quit(held && rewind && melee && connected && progression ? 0 : 1);
        }
        catch (Exception ex) { GD.PrintErr(ex); GetTree().Quit(1); }
    }
}
