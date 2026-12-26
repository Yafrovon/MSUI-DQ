using System.Text.Json.Nodes;
using Arpg.Client.World;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// The navmesh (FPS-LAW ENEMY-06, PIPE-03, DEC-005/DEC-036): Godot's NavigationMesh baked from the
/// baked world's static collision (the WMO and its collidable doodads) with the Episode 1 agent
/// shape, saved beside <c>world.json</c> as <c>navmesh.res</c> with a <c>navmesh.json</c> receipt.
/// The bake needs the Godot navigation server, so it runs through the client (<c>--bake-navmesh</c>)
/// once per world bake rather than in Fps.PackBuilder; the game loads the result into a
/// NavigationRegion3D and enemies path on it through NavigationAgent3D.
/// </summary>
public static class NavmeshBake
{
    public const float AgentRadius = 0.5f;
    public const float AgentHeight = 1.6f;   // the player capsule; 1.9 with the ledge/low-height filters cut the route (probe 2026-09-08)
    public const float AgentMaxClimb = 0.8f;   // BRD stair risers exceed the 0.5 yd MOVE-03 step; 0.5 left the Detention Block and the arena disconnected (route probe 2026-09-08)
    public const float AgentMaxSlopeDegrees = 50f;
    public const float CellSize = 0.35f;   // recast polygon meshes index vertices with 16 bits: 0.25 gave 80k vertices, past 65,535, and the map fell into islands (probe 2026-09-08)
    public const float CellHeight = 0.25f;  // must equal the navigation map's cell height (default 0.25): a 0.2 bake left every polygon edge unmatched and the map in islands (probe 2026-09-08)

    public static string PathBeside(string worldPath) => Path.Combine(Path.GetDirectoryName(worldPath)!, "navmesh.res");

    public static NavigationMesh NewMesh()
    {
        var mesh = new NavigationMesh
        {
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
            GeometryCollisionMask = RegionScene.WorldLayer | RegionScene.TerrainLayer,
            AgentRadius = AgentRadius, AgentHeight = AgentHeight, AgentMaxClimb = AgentMaxClimb, AgentMaxSlope = AgentMaxSlopeDegrees,
            CellSize = CellSize, CellHeight = CellHeight,
            RegionMinSize = 4f, RegionMergeSize = 20f, EdgeMaxLength = 8f, EdgeMaxError = 1.0f,
            DetailSampleDistance = 12f, DetailSampleMaxError = 2f, VerticesPerPolygon = 6f,
            FilterLowHangingObstacles = true, FilterLedgeSpans = false, FilterWalkableLowHeightSpans = false,
            SamplePartitionType = NavigationMesh.SamplePartitionTypeEnum.Watershed,
        };
        return mesh;
    }

    /// <summary>Parse the region's colliders and bake synchronously; returns the receipt.</summary>
    public static JsonObject Bake(Node worldRoot, NavigationMesh mesh, string savePath)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var source = new NavigationMeshSourceGeometryData3D();
        NavigationServer3D.ParseSourceGeometryData(mesh, source, worldRoot);
        double parseMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        NavigationServer3D.BakeFromSourceGeometryData(mesh, source);
        double bakeMs = clock.Elapsed.TotalMilliseconds;
        (int verticesBefore, int verticesAfter, int polygonsDropped) = Weld(mesh);
        Error saved = ResourceSaver.Save(mesh, savePath, ResourceSaver.SaverFlags.Compress);
        var receipt = new JsonObject
        {
            ["savedTo"] = savePath, ["saveResult"] = saved.ToString(), ["parseMs"] = Math.Round(parseMs), ["bakeMs"] = Math.Round(bakeMs),
            ["sourceVertices"] = source.GetVertices().Length / 3, ["sourceTriangles"] = source.GetIndices().Length / 3,
            ["polygons"] = mesh.GetPolygonCount(), ["vertices"] = mesh.GetVertices().Length,
            ["weld"] = new JsonObject { ["verticesBefore"] = verticesBefore, ["verticesAfter"] = verticesAfter, ["polygonsDropped"] = polygonsDropped, ["tolerance"] = WeldTolerance },
            ["agent"] = new JsonObject { ["radius"] = AgentRadius, ["height"] = AgentHeight, ["maxClimb"] = AgentMaxClimb, ["maxSlopeDegrees"] = AgentMaxSlopeDegrees },
            ["cell"] = new JsonObject { ["size"] = CellSize, ["height"] = CellHeight },
        };
        return receipt;
    }

    public const float WeldTolerance = 0.03f;

    /// <summary>
    /// Weld near-duplicate vertices so that neighbouring polygons share bit-identical edge endpoints. The bake's
    /// detail mesh leaves neighbours agreeing only within a few hundredths of a yard, and the navigation map keys
    /// edges by quantized vertex positions: two nearly-equal endpoints on either side of a cell boundary get
    /// different keys and the corridor is cut (route probe 2026-09-08: shared edges within 0.05 yd, no path).
    /// </summary>
    public static (int before, int after, int dropped) Weld(NavigationMesh mesh)
    {
        Vector3[] verts = mesh.GetVertices();
        int polyCount = mesh.GetPolygonCount();
        var polys = new List<int[]>(polyCount);
        for (int i = 0; i < polyCount; i++) polys.Add(mesh.GetPolygon(i));
        var buckets = new Dictionary<(int, int, int), List<int>>();
        var remap = new int[verts.Length];
        var welded = new List<Vector3>(verts.Length);
        float inv = 1f / (WeldTolerance * 2f);
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 v = verts[i];
            var key = ((int)MathF.Floor(v.X * inv), (int)MathF.Floor(v.Y * inv), (int)MathF.Floor(v.Z * inv));
            int found = -1;
            for (int dx = -1; dx <= 1 && found < 0; dx++)
                for (int dy = -1; dy <= 1 && found < 0; dy++)
                    for (int dz = -1; dz <= 1 && found < 0; dz++)
                        if (buckets.TryGetValue((key.Item1 + dx, key.Item2 + dy, key.Item3 + dz), out var list))
                            foreach (int j in list) if (welded[j].DistanceTo(v) <= WeldTolerance) { found = j; break; }
            if (found < 0)
            {
                found = welded.Count;
                welded.Add(v);
                if (!buckets.TryGetValue(key, out var mine)) buckets[key] = mine = new List<int>();
                mine.Add(found);
            }
            remap[i] = found;
        }
        int dropped = 0;
        var rebuilt = new List<int[]>(polys.Count);
        foreach (int[] poly in polys)
        {
            var seen = new List<int>(poly.Length);
            foreach (int v in poly) { int r = remap[v]; if (seen.Count == 0 || seen[^1] != r) seen.Add(r); }
            if (seen.Count > 1 && seen[0] == seen[^1]) seen.RemoveAt(seen.Count - 1);
            if (seen.Count < 3) { dropped++; continue; }
            rebuilt.Add(seen.ToArray());
        }
        mesh.ClearPolygons();
        mesh.SetVertices(welded.ToArray());
        foreach (int[] poly in rebuilt) mesh.AddPolygon(poly);
        return (verts.Length, welded.Count, dropped);
    }

    /// <summary>Load a baked navmesh into a region node, or null when none has been baked.</summary>
    public static NavigationRegion3D? Load(string worldPath, Rid map)
    {
        string path = PathBeside(worldPath);
        if (!File.Exists(path)) return null;
        var mesh = ResourceLoader.Load<NavigationMesh>(path, cacheMode: ResourceLoader.CacheMode.Ignore);
        if (mesh is null) return null;
        // The map's cells must match the mesh's, or the server cannot match polygon edges.
        NavigationServer3D.MapSetCellSize(map, mesh.CellSize);
        NavigationServer3D.MapSetCellHeight(map, mesh.CellHeight);
        return new NavigationRegion3D { Name = "Navmesh", NavigationMesh = mesh, Enabled = true };
    }
}
