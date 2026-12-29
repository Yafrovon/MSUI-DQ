using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Arpg.Client.World;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// DEC-107, ENEMY-06: pathfinding for an open zone. Recast numbers a mesh's points with 16 bits, so one mesh cannot hold
/// a square mile. The chapter is cut into squares of 384 cells whose edges fall on the same cell grid; each square is baked
/// from only the triangles that touch it, several at once, and the navigation map joins neighbours along their shared edge.
/// </summary>
public static class ZoneNav
{
    private const int CellsPerSquare = 384, BorderCells = 6;
    private const float Square = CellsPerSquare * NavmeshBake.CellSize, Border = BorderCells * NavmeshBake.CellSize;

    public static string PathFor(string worldPath, string chapter) => Path.Combine(Path.GetDirectoryName(worldPath)!, $"nav-{chapter}.scn");

    public static JsonObject Bake(ZoneWorld zone, string savePath, Rect2? play)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var squares = new Dictionary<Vector2I, List<Vector3>>();
        long triangles = 0;
        void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            triangles++;
            float x0 = Math.Min(a.X, Math.Min(b.X, c.X)) - Border, x1 = Math.Max(a.X, Math.Max(b.X, c.X)) + Border;
            float z0 = Math.Min(a.Z, Math.Min(b.Z, c.Z)) - Border, z1 = Math.Max(a.Z, Math.Max(b.Z, c.Z)) + Border;
            if (play is { } area && (x1 < area.Position.X || z1 < area.Position.Y || x0 > area.End.X || z0 > area.End.Y)) return;
            for (int x = Mathf.FloorToInt(x0 / Square); x <= Mathf.FloorToInt(x1 / Square); x++)
                for (int z = Mathf.FloorToInt(z0 / Square); z <= Mathf.FloorToInt(z1 / Square); z++)
                {
                    if (!squares.TryGetValue(new(x, z), out var list)) squares[new(x, z)] = list = [];
                    list.Add(a); list.Add(b); list.Add(c);
                }
        }
        foreach (var shape in PackGltf.FindNodes<CollisionShape3D>(zone))
        {
            if (shape.Shape is not ConcavePolygonShape3D mesh) continue;
            Transform3D at = shape.GlobalTransform;
            Vector3[] f = mesh.Data;
            for (int i = 0; i + 2 < f.Length; i += 3) Add(at * f[i], at * f[i + 1], at * f[i + 2]);
        }
        double gatherMs = clock.Elapsed.TotalMilliseconds;
        // Squares wholly outside the play area hold nothing; those half in are kept whole so the edge stays on the grid.
        var made = new ConcurrentBag<(Vector2I Cell, NavigationMesh Mesh)>();
        Parallel.ForEach(squares.Where(s => s.Value.Count > 0), new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(System.Environment.ProcessorCount / 2, 2, 8) }, square =>
        {
            var source = new NavigationMeshSourceGeometryData3D();
            source.AddFaces(square.Value.ToArray(), Transform3D.Identity);
            float low = square.Value.Min(v => v.Y), high = square.Value.Max(v => v.Y);
            float floor = MathF.Floor(low / 16f) * 16f - 16f;
            NavigationMesh mesh = NavmeshBake.NewMesh();
            // The player is 2.4 yards tall. At Blackrock Depths' 1.6 the ways led under boardwalks and stairs nobody fits through.
            mesh.AgentHeight = 2.5f; mesh.AgentMaxClimb = .6f; // and steps up half a yard: at .8 a heap of crates counted as stairs
            mesh.BorderSize = Border - .01f; // rounded up to whole cells by the baker; an exact multiple can land one cell too far
            mesh.RegionMinSize = 8f;
            mesh.FilterBakingAabb = new Aabb(new Vector3(square.Key.X * Square - Border, floor, square.Key.Y * Square - Border), new Vector3(Square + 2 * Border, high - floor + 16f, Square + 2 * Border));
            NavigationServer3D.BakeFromSourceGeometryData(mesh, source);
            if (mesh.GetPolygonCount() == 0) return;
            NavmeshBake.Weld(mesh);
            mesh.FilterBakingAabb = new Aabb();
            made.Add((square.Key, mesh));
        });
        var root = new Node3D { Name = "ZoneNavigation" };
        int polygons = 0, most = 0;
        foreach (var (cell, mesh) in made.OrderBy(m => m.Cell.Y).ThenBy(m => m.Cell.X))
        {
            // The map joins loose edges of different regions by comparing each with every other: a zone's hundred thousand tree and
            // rock edges took it 17 s. Only polygons along a square's border need that, so they stand in a region of their own;
            // they meet the rest of their square corner to corner.
            var (rim, inner) = Split(mesh, cell);
            foreach (var (part, joins) in new[] { (inner, false), (rim, true) })
            {
                if (part.GetPolygonCount() == 0) continue;
                var region = new NavigationRegion3D { Name = $"nav_{cell.X}_{cell.Y}{(joins ? "_rim" : "")}", NavigationMesh = part, UseEdgeConnections = joins };
                root.AddChild(region); region.Owner = root;
            }
            polygons += mesh.GetPolygonCount(); most = Math.Max(most, mesh.GetVertices().Length);
        }
        var scene = new PackedScene();
        scene.Pack(root);
        Error saved = ResourceSaver.Save(scene, savePath, ResourceSaver.SaverFlags.Compress);
        var receipt = new JsonObject
        {
            ["savedTo"] = Path.GetFileName(savePath), ["saveResult"] = saved.ToString(), ["squares"] = made.Count, ["squareYards"] = Square, ["polygons"] = polygons, ["mostVerticesInASquare"] = most,
            ["sourceTriangles"] = triangles, ["gatherMs"] = Math.Round(gatherMs), ["totalMs"] = Math.Round(clock.Elapsed.TotalMilliseconds),
        };
        root.Free();
        return receipt;
    }

    private const float RimYards = 2.5f;
    private static (NavigationMesh Rim, NavigationMesh Inner) Split(NavigationMesh mesh, Vector2I cell)
    {
        Vector3[] v = mesh.GetVertices();
        float x0 = cell.X * Square, z0 = cell.Y * Square;
        // Anything within reach of the line: in a tunnel the floor's joins can fall on a polygon a yard or two inside it.
        bool OnRim(int[] p) => p.Any(k => Math.Min(Math.Min(v[k].X - x0, x0 + Square - v[k].X), Math.Min(v[k].Z - z0, z0 + Square - v[k].Z)) < RimYards);
        NavigationMesh Part(bool rim)
        {
            var part = NavmeshBake.NewMesh(); var kept = new List<Vector3>(); var map = new Dictionary<int, int>(); var polys = new List<int[]>();
            for (int i = 0; i < mesh.GetPolygonCount(); i++)
            {
                int[] p = mesh.GetPolygon(i);
                if (OnRim(p) != rim) continue;
                polys.Add(p.Select(k => { if (!map.TryGetValue(k, out int n)) { map[k] = n = kept.Count; kept.Add(v[k]); } return n; }).ToArray());
            }
            part.SetVertices(kept.ToArray());
            foreach (int[] p in polys) part.AddPolygon(p);
            return part;
        }
        return (Part(true), Part(false));
    }

    public static Node3D? Load(string worldPath, string chapter, Rid map)
    {
        string path = PathFor(worldPath, chapter);
        if (!File.Exists(path)) return null;
        NavigationServer3D.MapSetCellSize(map, NavmeshBake.CellSize);
        NavigationServer3D.MapSetCellHeight(map, NavmeshBake.CellHeight);
        NavigationServer3D.MapSetUseAsyncIterations(map, false); // The map is whole before anybody moves, and a headless run gets the same one.
        NavigationServer3D.MapSetUseEdgeConnections(map, true);
        NavigationServer3D.MapSetEdgeConnectionMargin(map, 1.25f); // Each side samples its floor to half a yard, so a seam in a rough tunnel can differ by a yard. Under head height.
        return ResourceLoader.Load<PackedScene>(path, cacheMode: ResourceLoader.CacheMode.Ignore)?.Instantiate<Node3D>();
    }
}
