using System.Text.Json;
using Arpg.Client.World;
using Fps.Client.Enemies;
using Fps.Core.Encounters;
using Fps.Core.Enemies;
using Fps.Core.Player;
using Godot;
namespace Fps.Client;

/// <summary>
/// --crowd-qa (ENEMY-06, DEC-104). A patrol goes round an elemental, not through it. The cave's hounds walk past Roccor
/// waiting at his post, once with the rule off and once with it on. Headless with --fixed-fps 60 it measures; in a
/// window it also takes pictures.
/// </summary>
public partial class FpsGame
{
    private sealed record CrowdRow(string Scene, bool Rule, int Samples, int Inside, float InsideShare, float DeepestShare, float NearestYards, float Clearance, float? WalkedPast);

    private async void StartCrowdQa()
    {
        string root = QaRoot("crowd-qa");
        var rows = new List<CrowdRow>();
        bool window = DisplayServer.GetName() != "headless", ok = false;
        try
        {
            async Task Ticks(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
            async Task Shot(string name) { if (!window) return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(root, name + ".png")); }
            // Deep means more than a quarter of the way into the drawn body: past the arms, into the chest.
            CrowdRow Tally(string scene, bool rule, List<(float d, float c)> seen, float? past = null)
            {
                var worst = seen.OrderBy(s => s.d / s.c).First();
                int inside = seen.Count(s => s.d < s.c * .75f);
                return new(scene, rule, seen.Count, inside, inside / (float)seen.Count, 1 - worst.d / worst.c, worst.d, worst.c, past);
            }
            void Measure(Enemy wide, IEnumerable<Enemy> others, List<(float, float)> into)
            {
                foreach (Enemy e in others)
                    if (!e.Dead) into.Add((new Vector2(e.GlobalPosition.X - wide.GlobalPosition.X, e.GlobalPosition.Z - wide.GlobalPosition.Z).Length(), wide.ClearanceTo(e)));
            }
            _body!.Scripted = _rig!.Scripted = true;
            await Ticks(20);

            // Roccor is held at his start until Gerstahn is dead; the hounds' own route crosses him.
            Enemy roccor = BossFor("roccor")!;
            var pack = new[] { 45898, 45896, 45897 }.Select(g => _stage!.SourceEnemies.GetValueOrDefault(g)).OfType<Enemy>().ToArray();
            foreach (Enemy e in _enemies.ToArray()) if (e != roccor && !pack.Contains(e)) RemoveEnemy(e);
            Enemy lead = pack.First(e => e.Patrol is not null);
            Vector3 At(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
            foreach (bool rule in new[] { false, true })
            {
                Enemy.GiveRoom = rule;
                var route = lead.Patrol!; route.Reset();
                var points = new List<Vector3>(); for (int i = 0; i < route.Count; i++) { points.Add(At(route.Target)); route.Pass(); }
                int closest = Enumerable.Range(0, points.Count).MinBy(i => points[i].DistanceTo(roccor.GlobalPosition));
                int start = (closest - 2 + points.Count) % points.Count, end = (closest + 3) % points.Count;
                // Creatures beyond 105 yd are paused, and one that sees the player gives chase: wait in the rock overhead.
                bool Hidden(Vector3 from) => Enumerable.Range(0, 7).Select(i => points[(start + i) % points.Count]).Append(roccor.GlobalPosition).All(p =>
                {
                    using var ray = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * 1.5f, p + Vector3.Up * 1.2f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                    return GetWorld3D().DirectSpaceState.IntersectRay(ray).Count > 0;
                });
                _body.ProcessMode = ProcessModeEnum.Disabled;
                _body.GlobalPosition = Enumerable.Range(4, 14).Select(i => roccor.GlobalPosition + Vector3.Up * i * 5).First(Hidden);
                await Ticks(20);
                route.Reset(); for (int i = 0; i < (start + 1) % points.Count; i++) route.Pass();
                foreach (Enemy e in pack) e.GlobalPosition = points[start] + Vector3.Up * .3f + (e == lead ? Vector3.Zero : Vector3.Right * (e == pack[^1] ? 1 : -1));
                if (window)
                {
                    _camera!.Current = true; _camera.GlobalPosition = roccor.GlobalPosition + new Vector3(5, 5.5f, 7); _camera.LookAt(roccor.GlobalPosition + Vector3.Up * 1.2f);
                }
                var seen = new List<(float, float)>(); float last = float.MaxValue; bool taken = false;
                for (int i = 0; i < 60 * 25 && last > 1.8f; i++)
                {
                    await Ticks(1); Measure(roccor, pack, seen);
                    last = lead.GlobalPosition.DistanceTo(points[end]);
                    if (i % 300 == 0) GD.Print($"[crowd-qa] patrol {i / 60} s: {lead.Brain.State}, {last:F1} yd of route left, Roccor {lead.GlobalPosition.DistanceTo(roccor.GlobalPosition):F1} yd, player {_body.GlobalPosition.DistanceTo(roccor.GlobalPosition):F0} yd");
                    float gap = pack.Min(e => e.GlobalPosition.DistanceTo(roccor.GlobalPosition));
                    if (!taken && gap < (rule ? 3f : 1.1f)) { taken = true; await Shot($"roccor-patrol-{(rule ? "after" : "before")}"); }
                }
                rows.Add(Tally("roccor, hound patrol", rule, seen, last));
            }

            Enemy.GiveRoom = true;
            ok = rows.Where(r => r.Rule).All(r => r.InsideShare < .01f && r.DeepestShare < .5f) && rows.Where(r => r.WalkedPast is not null).All(r => r.WalkedPast < 2);
        }
        catch (Exception ex) { GD.PrintErr(ex); }
        foreach (CrowdRow r in rows) GD.Print($"[crowd-qa] {(r.Rule ? "on " : "off")} {r.Scene,-24} inside {r.InsideShare * 100,5:F1}%  nearest {r.NearestYards:F2} of {r.Clearance:F2} yd{(r.WalkedPast is { } w ? $"  route left {w:F1} yd" : "")}");
        File.WriteAllText(Path.Combine(root, "results.json"), JsonSerializer.Serialize(new { pass = ok, build = typeof(FpsGame).Assembly.ManifestModule.ModuleVersionId, seed = _run!.Seed, inputSource = "scripted player, live enemy movement", rows }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[crowd-qa] {(ok ? "PASS" : "FAIL")} {root}");
        GetTree().Quit(ok ? 0 : 1);
    }
}
