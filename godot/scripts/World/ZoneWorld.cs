using System.Text.Json.Nodes;
using Arpg.Client.World;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// DEC-106, ENG-04: the terrain tiles of one chapter, all standing before play starts. Every tile is a borrowed
/// <see cref="RegionScene"/> moved to its place beside the first one; a map object on a seam stands once. Source doodads are
/// drawn in batches per model and patch of ground, because an open zone shows thousands of fences, trees and rocks at once.
/// </summary>
public partial class ZoneWorld : Node3D
{
    private const float Patch = 96f;
    public List<RegionScene> Tiles { get; } = [];
    public RegionScene Base => Tiles[0];
    public RegionCoords Coords { get; private set; } = null!;
    public string WorldRoot { get; private set; } = "";
    public string LiquidRoot { get; private set; } = "";
    public IReadOnlySet<(int Col, int Row)> TileSet { get; private set; } = new HashSet<(int, int)>();
    public int Batches { get; private set; }
    public int Instances { get; private set; }

    public void Load(string worldPath, IReadOnlySet<(int Col, int Row)> tiles, string[] without, Action<double>? step = null)
    {
        WorldRoot = Path.GetDirectoryName(worldPath)!;
        TileSet = tiles;
        JsonObject world = JsonNode.Parse(File.ReadAllText(worldPath))!.AsObject();
        string objects = Path.Combine(WorldRoot, world["objectRoot"]?.GetValue<string>() ?? ".");
        LiquidRoot = Path.Combine(WorldRoot, world["liquids"]?.GetValue<string>() ?? "liquids");
        var chosen = world["tiles"]!.AsArray().Select(t => t!.AsObject())
            .Where(t => tiles.Contains((t["col"]!.GetValue<int>(), t["row"]!.GetValue<int>()))).ToArray();
        if (chosen.Length == 0) throw new InvalidDataException($"None of the chapter's tiles are baked in {worldPath}.");
        float X(JsonObject t) => (float)t["originPackX"]!.GetValue<double>();
        float Z(JsonObject t) => (float)t["originPackZ"]!.GetValue<double>();
        Coords = new RegionCoords(X(chosen[0]), Z(chosen[0]));
        var resident = new HashSet<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var packs = chosen.Select(t => RegionPack.Open(Path.Combine(WorldRoot, t["packDirectory"]!.GetValue<string>()), out string? error, objectRoot: objects, verifyHashes: false)
            ?? throw new InvalidDataException(error ?? $"{t["id"]} did not open")).ToArray();
        // Decoding pictures is plain work on private memory, so every core helps. Godot's own objects are built on this thread only:
        // two threads joining materials to one shader crashed the engine (2026-12-28).
        RegionPack.Decode(packs);
        double decodeMs = clock.Elapsed.TotalMilliseconds;
        var prototypes = new Dictionary<string, Node3D>(StringComparer.Ordinal);
        for (int i = 0; i < chosen.Length; i++)
        {
            string id = chosen[i]["id"]!.GetValue<string>();
            var region = new RegionScene { Name = id, Resident = resident, Without = without, Prototypes = prototypes };
            region.Load(packs[i], id);
            region.Position = new Vector3(X(chosen[i]) - Coords.OriginX, 0, Z(chosen[i]) - Coords.OriginZ);
            AddChild(region);
            Tiles.Add(region);
            step?.Invoke((i + 1) / (double)chosen.Length);
        }
        RegionPack.DropDecoded();
        double readMs = clock.Elapsed.TotalMilliseconds;
        foreach (var region in Tiles) VanillaWorldMaterials.Apply(region);
        foreach (var prototype in prototypes.Values) prototype.Free();
        double hangMs = clock.Elapsed.TotalMilliseconds;
        BatchDoodads();
        GD.Print($"[zone] pictures {decodeMs:F0} ms, tiles {readMs - decodeMs:F0} ms (ground {RegionScene.TerrainMs:F0}: read {RegionScene.GltfMs:F0}, collide {RegionScene.CollideMs:F0}; models {RegionScene.ImportMs:F0}), materials {hangMs - readMs:F0} ms, batched {clock.Elapsed.TotalMilliseconds - hangMs:F0} ms");
    }

    /// <summary>Static source meshes become one draw per model and patch. Their collision bodies stay where they were.</summary>
    private void BatchDoodads()
    {
        var groups = new Dictionary<(Mesh Mesh, Vector2I Cell), List<Transform3D>>();
        var materials = new Dictionary<Mesh, Material?[]>();
        var spent = new List<Node>();
        void Visit(Node node, bool prop)
        {
            if (node.HasMeta("source_asset")) prop = node.HasMeta("source_parent") || !node.GetMeta("source_asset").AsString().Contains("/wmo/", StringComparison.Ordinal);
            if (prop && node is AnimationPlayer or Skeleton3D) return;
            foreach (Node child in node.GetChildren()) Visit(child, prop);
            if (!prop || node is not MeshInstance3D { Mesh: { } mesh } instance || instance.Skin is not null) return;
            var at = instance.GlobalTransform;
            var cell = new Vector2I(Mathf.FloorToInt(at.Origin.X / Patch), Mathf.FloorToInt(at.Origin.Z / Patch));
            if (!groups.TryGetValue((mesh, cell), out var list)) groups[(mesh, cell)] = list = [];
            list.Add(at);
            if (!materials.ContainsKey(mesh)) materials[mesh] = Enumerable.Range(0, mesh.GetSurfaceCount()).Select(i => (Material?)instance.GetActiveMaterial(i)).ToArray();
            spent.Add(instance);
        }
        foreach (var region in Tiles) { Visit(region.Buildings, false); Visit(region.Doodads, false); }
        foreach (var (mesh, set) in materials)
            for (int i = 0; i < set.Length; i++) if (set[i] is { } m) mesh.SurfaceSetMaterial(i, m);
        var root = new Node3D { Name = "Batches" }; AddChild(root);
        foreach (var ((mesh, cell), list) in groups)
        {
            var center = new Vector3((cell.X + .5f) * Patch, list[0].Origin.Y, (cell.Y + .5f) * Patch);
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = list.Count };
            float size = 0;
            for (int i = 0; i < list.Count; i++)
            {
                many.SetInstanceTransform(i, new Transform3D(list[i].Basis, list[i].Origin - center));
                size = Math.Max(size, mesh.GetAabb().Size.Length() * list[i].Basis.Scale.X);
            }
            // The 1.12 client drops small clutter first; a tree or tower stays until the fog has it.
            float range = size < 2 ? 70 : size < 5 ? 130 : size < 12 ? 260 : 0;
            root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = many, Position = center, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = range > 0 ? range + Patch * .7f : 0,
            });
            Instances += list.Count;
        }
        Batches = groups.Count;
        foreach (var node in spent) if (node.GetChildCount() == 0) { node.GetParent().RemoveChild(node); node.QueueFree(); } else ((MeshInstance3D)node).Mesh = null;
        GD.Print($"[zone] {Tiles.Count} tiles, {Tiles.Sum(t => t.PlacementCount)} placements, {Instances} static meshes in {Batches} batches");
    }

    /// <summary>The highest walkable surface under a point, or null.</summary>
    public float? Ground(Vector3 at, float above = 60)
    {
        using var query = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * above, at + Vector3.Down * 400, RegionScene.TerrainLayer | RegionScene.WorldLayer);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : ((Vector3)hit["position"]).Y;
    }
}
