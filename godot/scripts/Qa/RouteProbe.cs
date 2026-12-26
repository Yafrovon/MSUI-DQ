using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.World;
using Godot;

namespace Fps.Client.Qa;

/// <summary>
/// Route authoring probe (FPS-LAW LEVEL-01, DEC-021): with the navmesh loaded, paths from the entrance
/// spawn to each Episode 1 boss and between them over the navigation map, and reports for each leg the
/// path length, the door and button gameobjects within 4 yd of the path, and the creature spawns within
/// 12 yd of it, all from the map-230 snapshot — so `data/episodes/ep1.json` is authored from measured
/// geometry, not from memory. Writes <c>_work/route-probe/&lt;run&gt;/route.json</c>, then quits.
/// </summary>
public partial class RouteProbe : Node
{
    private readonly FpsGame _game;
    private readonly RegionCoords _coords;
    private readonly Vector3 _spawn;
    private readonly string _repo;
    private readonly string _root;
    private double _t;

    public RouteProbe(FpsGame game, RegionCoords coords, Vector3 spawn, string repo, string root)
    {
        _game = game;
        _coords = coords;
        _spawn = spawn;
        _repo = repo;
        _root = root;
    }

    public override void _PhysicsProcess(double delta)
    {
        _t += delta;
        Rid map = GetViewport().GetWorld3D().NavigationMap;
        Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(map, _spawn);
        if (NavigationServer3D.MapGetIterationId(map) == 0 || onMesh.DistanceTo(_spawn) > 3f)
        {
            if (_t > 30.0) { GD.PrintErr("[route-probe] navmesh never became queryable"); GetTree().Quit(1); }
            return;
        }
        SetPhysicsProcess(false);
        Run(map);
    }

    private void Run(Rid map)
    {
        JsonArray spawns = JsonNode.Parse(File.ReadAllText(Path.Combine(_repo, "data", "vmangos", "brd", "spawns.json")))!.AsArray();
        JsonArray objects = JsonNode.Parse(File.ReadAllText(Path.Combine(_repo, "data", "vmangos", "brd", "objects.json")))!.AsArray();
        Vector3 Pos(JsonObject o) => _coords.FromWorld((float)o["x"]!.GetValue<double>(), (float)o["y"]!.GetValue<double>(), (float)o["z"]!.GetValue<double>());
        JsonObject? Spawn(int entry) => spawns.Select(n => n!.AsObject()).FirstOrDefault(o => o["entry"]!.GetValue<int>() == entry);
        JsonObject? Object(int guid) => objects.Select(n => n!.AsObject()).FirstOrDefault(o => o["guid"]!.GetValue<int>() == guid);

        var waypoints = new List<(string name, Vector3 at)> { ("entrance", _spawn) };
        foreach ((string name, int entry) in new[] { ("gerstahn", 9018), ("grebmar", 9319), ("roccor", 9025) })
            if (Spawn(entry) is { } s) waypoints.Add((name, Pos(s)));
        if (Object(18280) is { } gate) waypoints.Add(("arena-gate-01", Pos(gate)));

        var legs = new JsonArray();
        var pairs = new List<(string from, string to)> { ("entrance", "gerstahn"), ("gerstahn", "entrance"), ("entrance", "roccor"), ("entrance", "grebmar"), ("grebmar", "entrance"), ("roccor", "entrance"), ("entrance", "arena-gate-01"), ("gerstahn", "roccor"), ("roccor", "gerstahn"), ("gerstahn", "grebmar"), ("grebmar", "gerstahn"), ("roccor", "grebmar"), ("grebmar", "roccor"), ("grebmar", "arena-gate-01"), ("arena-gate-01", "grebmar"), ("roccor", "arena-gate-01") };
        var ends = new Dictionary<(string, string), Vector3>();
        foreach ((string from, string to) in pairs)
        {
            Vector3 a = waypoints.First(w => w.name == from).at, b = waypoints.First(w => w.name == to).at;
            Vector3[] path = NavigationServer3D.MapGetPath(map, NavigationServer3D.MapGetClosestPoint(map, a), NavigationServer3D.MapGetClosestPoint(map, b), optimize: true);
            float length = 0f;
            for (int i = 1; i < path.Length; i++) length += path[i].DistanceTo(path[i - 1]);
            bool reached = path.Length > 1 && path[^1].DistanceTo(b) < 3f;
            var doors = new JsonArray();
            foreach (JsonObject o in objects.Select(n => n!.AsObject()))
            {
                int type = o["type"]?.GetValue<int>() ?? -1;
                if (type is not (0 or 1)) continue;
                Vector3 p = Pos(o);
                float best = float.MaxValue;
                foreach (Vector3 q in path) best = MathF.Min(best, new Vector2(q.X - p.X, q.Z - p.Z).Length() + MathF.Abs(q.Y - p.Y) * 0.5f);
                if (best <= 14f) doors.Add(new JsonObject { ["guid"] = o["guid"]!.GetValue<int>(), ["entry"] = o["entry"]!.GetValue<int>(), ["name"] = o["name"]?.GetValue<string>(), ["display"] = o["display_id"]?.GetValue<int>(), ["distanceToPath"] = Math.Round(best, 1), ["state"] = o["state"]?.GetValue<int>() });
            }
            var near = new JsonArray();
            foreach (JsonObject s in spawns.Select(n => n!.AsObject()))
            {
                Vector3 p = Pos(s);
                float best = float.MaxValue; float along = 0f, cursor = 0f;
                for (int i = 0; i < path.Length; i++)
                {
                    float d = new Vector2(path[i].X - p.X, path[i].Z - p.Z).Length() + MathF.Abs(path[i].Y - p.Y) * 0.5f;
                    if (d < best) { best = d; along = cursor; }
                    if (i + 1 < path.Length) cursor += path[i + 1].DistanceTo(path[i]);
                }
                if (best <= 12f) near.Add(new JsonObject { ["guid"] = s["guid"]!.GetValue<int>(), ["entry"] = s["entry"]!.GetValue<int>(), ["name"] = s["name"]?.GetValue<string>(), ["alongYards"] = Math.Round(along, 1), ["offYards"] = Math.Round(best, 1), ["world"] = $"{s["x"]},{s["y"]},{s["z"]}" });
            }
            var ordered = new JsonArray(near.OrderBy(n => n!["alongYards"]!.GetValue<double>()).Select(n => (JsonNode)n!.DeepClone()).ToArray());
            // Bracket a disconnect: this leg's end (A) and the reverse leg's end (B) are the two component edges. Scan
            // the straight line A→B at half-yard steps: floor under the line, ceiling clearance, nearest navmesh point.
            var gap = new JsonArray();
            if (path.Length > 0) ends[(from, to)] = path[^1];
            if (!reached && path.Length > 0 && ends.TryGetValue((to, from), out Vector3 other))
            {
                var space = GetViewport().GetWorld3D().DirectSpaceState;
                Vector3 endA = path[^1];
                Vector3 dir = (other - endA) with { Y = 0f };
                float total = dir.Length();
                dir = total > 1e-3f ? dir.Normalized() : Vector3.Forward;
                for (float d = 0f; d <= total; d += 0.5f)
                {
                    Vector3 at = endA + dir * d;
                    float lerpY = Mathf.Lerp(endA.Y, other.Y, total > 1e-3f ? d / total : 0f);
                    var down = PhysicsRayQueryParameters3D.Create(new Vector3(at.X, lerpY + 3f, at.Z), new Vector3(at.X, lerpY - 6f, at.Z), RegionScene.WorldLayer | RegionScene.TerrainLayer);
                    var hit = space.IntersectRay(down);
                    float? floorY = hit.Count > 0 ? ((Vector3)hit["position"]).Y : null;
                    float? clearance = null;
                    if (floorY is { } fy)
                    {
                        var up = PhysicsRayQueryParameters3D.Create(new Vector3(at.X, fy + 0.1f, at.Z), new Vector3(at.X, fy + 6f, at.Z), RegionScene.WorldLayer | RegionScene.TerrainLayer);
                        var ceiling = space.IntersectRay(up);
                        clearance = ceiling.Count > 0 ? ((Vector3)ceiling["position"]).Y - fy : 6f;
                    }
                    Vector3 probe = floorY is { } f3 ? new Vector3(at.X, f3, at.Z) : new Vector3(at.X, lerpY, at.Z);
                    Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(map, probe);
                    gap.Add(new JsonObject { ["yards"] = d, ["floorY"] = floorY is { } f2 ? Math.Round(f2, 2) : null, ["clearance"] = clearance is { } c ? Math.Round(c, 2) : null, ["meshDistance"] = Math.Round(onMesh.DistanceTo(probe), 2) });
                }
                gap.Insert(0, new JsonObject { ["endA"] = $"{endA.X:F1},{endA.Y:F1},{endA.Z:F1}", ["endB"] = $"{other.X:F1},{other.Y:F1},{other.Z:F1}", ["straightYards"] = Math.Round(total, 1) });
            }
            // Floor heightmap around an unreached end (1 yd grid, 30 yd square): where does the floor continue and drop?
            var heightmap = new JsonArray();
            if (!reached && path.Length > 0)
            {
                var space = GetViewport().GetWorld3D().DirectSpaceState;
                Vector3 c = path[^1];
                for (int gz = -15; gz <= 15; gz++)
                {
                    var row = new System.Text.StringBuilder();
                    for (int gx = -15; gx <= 15; gx++)
                    {
                        Vector3 at = new(c.X + gx, c.Y + 4f, c.Z + gz);
                        var ray = PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 45f, RegionScene.WorldLayer | RegionScene.TerrainLayer);
                        var hit = space.IntersectRay(ray);
                        if (hit.Count == 0) { row.Append("  ."); continue; }
                        float fy = ((Vector3)hit["position"]).Y - c.Y;
                        int rel = (int)MathF.Round(fy);
                        row.Append(rel switch { > 9 => "  +", < -30 => "  v", _ => $"{rel,3}" });
                    }
                    heightmap.Add(row.ToString());
                }
            }
            // Corridor width along the last 40 yd of a reached leg (for placing an arena door at the doorway).
            var widths = new JsonArray();
            if (reached && path.Length > 2)
            {
                var space = GetViewport().GetWorld3D().DirectSpaceState;
                float back = 0f;
                for (int i = path.Length - 1; i > 0 && back < 40f; i--)
                {
                    Vector3 p0 = path[i - 1], p1 = path[i];
                    Vector3 dir = (p1 - p0) with { Y = 0f };
                    if (dir.LengthSquared() < 1e-4f) continue;
                    dir = dir.Normalized();
                    Vector3 side = dir.Cross(Vector3.Up);
                    Vector3 mid = (p0 + p1) * 0.5f + Vector3.Up * 1.0f;
                    float Ray(Vector3 d) { var q = PhysicsRayQueryParameters3D.Create(mid, mid + d * 15f, RegionScene.WorldLayer | RegionScene.TerrainLayer); var h = space.IntersectRay(q); return h.Count > 0 ? ((Vector3)h["position"]).DistanceTo(mid) : 15f; }
                    float left = Ray(-side), right = Ray(side);
                    widths.Add(new JsonObject { ["yardsBeforeEnd"] = Math.Round(back, 1), ["at"] = $"{mid.X:F1},{mid.Y - 1f:F1},{mid.Z:F1}", ["width"] = Math.Round(left + right, 1), ["left"] = Math.Round(left, 1), ["right"] = Math.Round(right, 1), ["yawDeg"] = Math.Round(Mathf.RadToDeg(MathF.Atan2(-dir.X, -dir.Z)), 1) });
                    back += p1.DistanceTo(p0);
                }
            }
            legs.Add(new JsonObject
            {
                ["from"] = from, ["to"] = to, ["reached"] = reached, ["pathYards"] = Math.Round(length, 1), ["points"] = path.Length, ["heightmap"] = heightmap, ["corridorWidths"] = widths,
                ["straightYards"] = Math.Round(new Vector2(b.X - a.X, b.Z - a.Z).Length(), 1),
                ["path"] = new JsonArray(path.Where((_, i) => i % Math.Max(1, path.Length / 40) == 0 || i == path.Length - 1).Select(p => (JsonNode)$"{p.X:F1},{p.Y:F1},{p.Z:F1}").ToArray()),
                ["doorsWithin14yd"] = doors, ["spawnsWithin12yd"] = ordered, ["gapScan"] = gap,
            });
            GD.Print($"[route-probe] {from} → {to}: {(reached ? "reached" : "NOT REACHED")} {length:F0} yd over {path.Length} points; {doors.Count} door(s), {near.Count} spawn(s) near");
        }
        // Pinch scan between two frontier points (the lower component's closest approach to the entrance and the
        // entrance path beside it): floor, clearance, corridor width, mesh distance per half yard.
        var pinch = new JsonArray();
        {
            var space = GetViewport().GetWorld3D().DirectSpaceState;
            Vector3 a = new(48.7f, -62.9f, -482.6f), b = new(43.3f, -60.6f, -503.4f);
            Vector3 dir = (b - a) with { Y = 0f }; float total = dir.Length(); dir = dir.Normalized();
            Vector3 side = dir.Cross(Vector3.Up);
            for (float d = -6f; d <= total + 6f; d += 0.5f)
            {
                Vector3 at = a + dir * d;
                float lerpY = Mathf.Lerp(a.Y, b.Y, Mathf.Clamp(d / total, 0f, 1f));
                var down = PhysicsRayQueryParameters3D.Create(new Vector3(at.X, lerpY + 3f, at.Z), new Vector3(at.X, lerpY - 6f, at.Z), RegionScene.WorldLayer | RegionScene.TerrainLayer);
                var hit = space.IntersectRay(down);
                if (hit.Count == 0) { pinch.Add(new JsonObject { ["d"] = d, ["floor"] = null }); continue; }
                float fy = ((Vector3)hit["position"]).Y;
                Vector3 mid = new(at.X, fy + 1.0f, at.Z);
                float Ray(Vector3 v) { var q = PhysicsRayQueryParameters3D.Create(mid, mid + v * 15f, RegionScene.WorldLayer | RegionScene.TerrainLayer); var h = space.IntersectRay(q); return h.Count > 0 ? ((Vector3)h["position"]).DistanceTo(mid) : 15f; }
                Vector3 onMesh = NavigationServer3D.MapGetClosestPoint(map, new Vector3(at.X, fy, at.Z));
                pinch.Add(new JsonObject { ["d"] = d, ["floor"] = Math.Round(fy, 2), ["clear"] = Math.Round(Ray(Vector3.Up), 2), ["left"] = Math.Round(Ray(-side), 2), ["right"] = Math.Round(Ray(side), 2), ["mesh"] = Math.Round(onMesh.DistanceTo(new Vector3(at.X, fy, at.Z)), 2), ["meshY"] = Math.Round(onMesh.Y - fy, 2) });
            }
        }
        // Polygon seam inspection along the pinch line: for every polygon within 4 yd of the segment, classify its
        // edges as shared (another polygon has the same edge), t-junction (another polygon's vertex lies inside the
        // edge), or wall. Unshared edges with a vertex on them are the seam recast leaves at region borders.
        var seam = new JsonObject();
        if (_game.NavmeshResource is { } navMesh)
        {
            Vector3[] verts = navMesh.GetVertices();
            int polyCount = navMesh.GetPolygonCount();
            Vector3 a = new(48.7f, -62.9f, -482.6f), b = new(43.3f, -60.6f, -503.4f);
            float DistToSegment(Vector3 p) { Vector3 ab = b - a; float t = Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f); return (a + ab * t).DistanceTo(p); }
            var near = new List<(int index, int[] poly)>();
            var allNear = new List<(int index, int[] poly)>();
            for (int i = 0; i < polyCount; i++)
            {
                int[] poly = navMesh.GetPolygon(i);
                Vector3 c = Vector3.Zero; foreach (int v in poly) c += verts[v]; c /= poly.Length;
                float dist = DistToSegment(c);
                if (dist <= 12f) allNear.Add((i, poly));
                if (dist <= 4f) near.Add((i, poly));
            }
            int shared = 0, tjunction = 0, wall = 0;
            var examples = new JsonArray();
            foreach ((int index, int[] poly) in near)
            {
                for (int e = 0; e < poly.Length; e++)
                {
                    Vector3 p0 = verts[poly[e]], p1 = verts[poly[(e + 1) % poly.Length]];
                    bool isShared = false, isT = false;
                    foreach ((int otherIndex, int[] other) in allNear)
                    {
                        if (otherIndex == index) continue;
                        for (int f = 0; f < other.Length; f++)
                        {
                            Vector3 q0 = verts[other[f]], q1 = verts[other[(f + 1) % other.Length]];
                            if ((q0.DistanceTo(p0) < 0.05f && q1.DistanceTo(p1) < 0.05f) || (q0.DistanceTo(p1) < 0.05f && q1.DistanceTo(p0) < 0.05f)) { isShared = true; break; }
                        }
                        if (isShared) break;
                        foreach (int vi in other)
                        {
                            Vector3 q = verts[vi];
                            Vector3 d = p1 - p0; float len = d.Length(); if (len < 1e-3f) continue;
                            float t = (q - p0).Dot(d) / (len * len);
                            if (t <= 0.02f || t >= 0.98f) continue;
                            if ((p0 + d * t).DistanceTo(q) < 0.06f) { isT = true; break; }
                        }
                    }
                    if (isShared) shared++;
                    else if (isT) { tjunction++; if (examples.Count < 12) examples.Add($"{p0.X:F2},{p0.Y:F2},{p0.Z:F2} -> {p1.X:F2},{p1.Y:F2},{p1.Z:F2} ({(p1 - p0).Length():F2} yd)"); }
                    else wall++;
                }
            }
            seam = new JsonObject { ["polygonsNearLine"] = near.Count, ["sharedEdges"] = shared, ["tJunctionEdges"] = tjunction, ["wallEdges"] = wall, ["examples"] = examples };
            GD.Print($"[route-probe] seam inspection: {near.Count} polygons near the pinch line: {shared} shared edges, {tjunction} T-junction edges, {wall} wall edges");
        }
        var report = new JsonObject
        {
            ["seam"] = seam,
            ["pinchScan"] = pinch,
            ["waypoints"] = new JsonArray(waypoints.Select(w => (JsonNode)new JsonObject { ["name"] = w.name, ["region"] = $"{w.at.X:F1},{w.at.Y:F1},{w.at.Z:F1}" }).ToArray()),
            ["legs"] = legs,
        };
        File.WriteAllText(Path.Combine(_root, "route.json"), report.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"[route-probe] written to {_root}");
        GetTree().Quit(0);
    }
}
