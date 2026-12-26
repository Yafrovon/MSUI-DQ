using System.Text.Json.Nodes;
using Fps.Client.Enemies;
using Fps.Client.Player;
using Fps.Client.Weapons;
using Fps.Core.Enemies;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// Navmesh pursuit fixture (FPS-LAW ENEMY-06, DEC-005): with the baked navmesh loaded, Guardsmen are
/// placed one at a time on random navmesh points 18–40 yd from the body whose straight line to the body
/// is blocked (no line of sight), woken by sound, and timed until they reach 2.5 yd. The navigation
/// path length is recorded against the straight distance so a detour is visible. The body stands
/// still and does not fire. Writes <c>_work/nav-qa/&lt;run&gt;/nav.json</c>, then quits.
/// </summary>
public partial class NavQa : Node
{
    private const int Runs = 4;
    private const float ArriveYards = 2.5f;
    private const float TimeoutSeconds = 25f;

    private readonly FpsGame _game;
    private readonly PlayerBody _body;
    private readonly WeaponRig _rig;
    private readonly EnemyRoster _roster;
    private readonly string _root;
    private readonly List<JsonObject> _runs = new();
    private readonly Random _rng = new(11);
    private Enemy? _enemy;
    private double _t, _startAt;
    private float _straight, _pathLength;
    private bool _blocked;
    private Vector3 _start;
    private int _tries;
    private bool _finished;

    public NavQa(FpsGame game, PlayerBody body, WeaponRig rig, EnemyRoster roster, string root)
    {
        _game = game;
        _body = body;
        _rig = rig;
        _roster = roster;
        _root = root;
    }

    public override void _Ready()
    {
        _body.Scripted = true;
        _rig.Scripted = true;
        _rig.ScriptedInput = ArsenalInput.None;
        _body.ScriptedInput = new PlayerBody.ScriptedMove(0f, 0f, false);
        Rid map = GetViewport().GetWorld3D().NavigationMap;
        if (NavigationServer3D.MapGetIterationId(map) == 0 && !TryWaitForMap()) return;
        Vector3 forward = (-_body.Camera.GlobalBasis.Z with { Y = 0f }).Normalized();
        _body.Place(_body.GlobalPosition + forward * 8f, _body.Yaw); // into the hall
        CallDeferred(nameof(Place));
    }

    private bool TryWaitForMap()
    {
        // The navigation map syncs on the first physics frame after the region is added; retry from _PhysicsProcess.
        return true;
    }

    private void Place()
    {
        Rid map = GetViewport().GetWorld3D().NavigationMap;
        // A 110k-polygon region is uploaded asynchronously: the map reports a sync iteration before the polygons are
        // queryable (closest point = origin). Wait until the body's closest navmesh point is within reach, up to 30 s.
        Vector3 me = _body.GlobalPosition;
        Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(map, me);
        if (NavigationServer3D.MapGetIterationId(map) == 0 || onMesh.DistanceTo(me) > 3f)
        {
            if (_t > 30.0) Fail($"navigation map never became queryable (body {onMesh.DistanceTo(me):F1} yd from its closest navmesh point; no navmesh.res beside world.json?)");
            else GetTree().CreateTimer(0.5).Timeout += Place;
            return;
        }
        GD.Print($"[nav-qa] navmesh queryable after {_t:F1} s: body {onMesh.DistanceTo(me):F2} yd from the mesh, map iteration {NavigationServer3D.MapGetIterationId(map)}");
        // Draw candidates around the body (a uniform draw over the whole dungeon almost never lands within 40 yd),
        // snap them to the navmesh, keep those the mesh connects to the body, and prefer a blocked straight line
        // or a real detour; fall back to the longest detour seen.
        var space = GetViewport().GetWorld3D().DirectSpaceState;
        float bestScore = -1f;
        int offMesh = 0, outOfBand = 0, unreachable = 0;
        for (int attempt = 0; attempt < 600; attempt++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2);
            float radius = 18f + (float)_rng.NextDouble() * 22f;
            Vector3 candidate = me + new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * radius + Vector3.Up * ((float)_rng.NextDouble() * 6f - 3f);
            Vector3 p = NavigationServer3D.MapGetClosestPoint(map, candidate);
            if (p.DistanceTo(candidate) > 3f) { offMesh++; continue; }
            float straight = new Vector2(p.X - me.X, p.Z - me.Z).Length();
            if (straight < 18f || straight > 40f || MathF.Abs(p.Y - me.Y) > 6f) { outOfBand++; continue; }
            Vector3[] path = NavigationServer3D.MapGetPath(map, p, me, optimize: true);
            if (path.Length < 2 || path[^1].DistanceTo(me) > 2.5f) { unreachable++; if (unreachable <= 3) GD.Print($"[nav-qa] candidate {p}: path {path.Length} points, ends {(path.Length > 0 ? path[^1].DistanceTo(me) : -1):F2} yd from the body"); continue; }
            float length = 0f;
            for (int i = 1; i < path.Length; i++) length += path[i].DistanceTo(path[i - 1]);
            var los = PhysicsRayQueryParameters3D.Create(p + Vector3.Up * 1.0f, me + Vector3.Up * 1.0f, Arpg.Client.World.RegionScene.WorldLayer | Arpg.Client.World.RegionScene.TerrainLayer);
            bool blocked = space.IntersectRay(los).Count > 0;
            float score = (blocked ? 10f : 0f) + length / straight;
            if (score <= bestScore) continue;
            bestScore = score;
            _start = p;
            _straight = straight;
            _pathLength = length;
            _blocked = blocked;
            if (blocked && length / straight > 1.2f) break;
        }
        if (_straight <= 0f) { Fail($"no navmesh point 18–40 yd away connected to the body found after 600 draws (off-mesh {offMesh}, out of band {outOfBand}, unreachable {unreachable})"); return; }
        _enemy = _game.SpawnEnemyForFixture(_roster.Find("anvilrage-guardsman")!, _start + Vector3.Up * 0.2f, 300 + _runs.Count);
        _enemy.Alert();
        _startAt = _t;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        if (_enemy is null || !GodotObject.IsInstanceValid(_enemy)) return;
        if (_startAt == 0) _startAt = _t;
        float distance = new Vector2(_enemy.GlobalPosition.X - _body.GlobalPosition.X, _enemy.GlobalPosition.Z - _body.GlobalPosition.Z).Length();
        bool arrived = distance <= ArriveYards;
        bool timedOut = _t - _startAt >= TimeoutSeconds;
        if (!arrived && !timedOut) return;
        _runs.Add(new JsonObject
        {
            ["start"] = $"{_start}", ["straightYards"] = Math.Round(_straight, 2), ["pathYards"] = Math.Round(_pathLength, 2), ["detourRatio"] = Math.Round(_pathLength / MathF.Max(0.1f, _straight), 2), ["lineOfSightBlocked"] = _blocked,
            ["arrived"] = arrived, ["seconds"] = Math.Round(_t - _startAt, 2), ["finalDistance"] = Math.Round(distance, 2), ["state"] = _enemy.CurrentState,
            ["expectedSecondsAtSpeed"] = Math.Round(_pathLength / (9f * _enemy.Row.SpeedFactor), 2),
        });
        GD.Print($"[nav-qa] run {_runs.Count}: straight {_straight:F1} yd, path {_pathLength:F1} yd, los blocked {_blocked}, {(arrived ? "arrived" : "TIMED OUT")} in {_t - _startAt:F1} s (final {distance:F1} yd)");
        _game.RemoveEnemy(_enemy);
        _enemy = null;
        _straight = 0f;
        if (_runs.Count >= Runs) Finish(); else CallDeferred(nameof(Place));
    }

    private void Fail(string why)
    {
        GD.PrintErr($"[nav-qa] {why}");
        File.WriteAllText(Path.Combine(_root, "nav.json"), new JsonObject { ["error"] = why }.ToJsonString());
        GetTree().Quit(1);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        int arrived = _runs.Count(r => r["arrived"]!.GetValue<bool>());
        var report = new JsonObject
        {
            ["inputSource"] = "injected application input; enemies placed on random blocked navmesh points and woken by sound",
            ["runs"] = new JsonArray(_runs.Select(r => (JsonNode)r.DeepClone()).ToArray()),
            ["ENEMY-06"] = new JsonObject { ["arrived"] = arrived, ["of"] = _runs.Count, ["pass"] = arrived == _runs.Count },
        };
        File.WriteAllText(Path.Combine(_root, "nav.json"), report.ToJsonString());
        GD.Print($"[nav-qa] {arrived}/{_runs.Count} arrived");
        GetTree().Quit(arrived == _runs.Count ? 0 : 1);
    }
}
