// Borrowed from SuperUI-ARPG: godot/scripts/World/RegionScene.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using System.Text.Json.Nodes;
using Godot;

namespace Arpg.Client.World;

/// <summary>
/// One vanilla world slice assembled from a region pack: terrain chunks with
/// splat materials and collision, buildings, and doodads, all in pack space
/// (Y-up yards, relative to the region origin).
/// </summary>
public partial class RegionScene : Node3D, IWorldGround
{
    public static string TerrainShaderPath { get; set; } = "res://shaders/terrain_splat.gdshader";

    private readonly Dictionary<string, Node3D> _prototypes = new(StringComparer.Ordinal);

    /// <summary>Model asset id -> collision asset id, from the region JSON.</summary>
    private readonly Dictionary<string, string> _collisionByModel = new(StringComparer.Ordinal);

    /// <summary>Collision asset id -> its shared trimesh shape.</summary>
    private readonly Dictionary<string, ConcavePolygonShape3D?> _collisionShapes = new(StringComparer.Ordinal);

    /// <summary>Texture asset id -> the loaded texture, shared across models.</summary>
    private readonly Dictionary<string, Texture2D?> _boundTextures = new(StringComparer.Ordinal);

    /// <summary>Must match StaticGlbWriter.ExternalTexturePrefix.</summary>
    private const string ExternalTexturePrefix = "tex:";
    private Shader? _splatShader;

    public RegionPack? Pack { get; private set; }
    public string RegionId { get; private set; } = string.Empty;
    public Vector3 Origin { get; private set; }
    public Aabb Bounds { get; private set; }
    public Node3D Terrain { get; private set; } = null!;
    public Node3D Buildings { get; private set; } = null!;
    public Node3D Doodads { get; private set; } = null!;
    public int ChunkCount { get; private set; }
    public bool IsGlobalWmo { get; private set; }
    public Vector3? SpawnPosition { get; private set; }
    public float SpawnFacing { get; private set; }
    public int PlacementCount { get; private set; }

    /// <summary>The Godot collision layer used by terrain, for ground raycasts.</summary>
    public const uint TerrainLayer = 1u << 1;

    /// <summary>Buildings and doodads. Separate from terrain so a ground
    /// raycast keeps hitting the ground rather than a fence post.</summary>
    public const uint WorldLayer = 1u << 2;

    /// <summary>How many placements got a collision body, for diagnostics.</summary>
    public int CollisionBodyCount { get; private set; }

    /// <summary>How many material slots got an externalised texture bound.</summary>
    public int BoundTextureCount { get; private set; }

    public override void _Ready() => EnsureRoots();
    private void EnsureRoots()
    {
        if(Terrain is not null)return;
        Terrain = new Node3D { Name = "Terrain" };
        Buildings = new Node3D { Name = "Buildings" };
        Doodads = new Node3D { Name = "Doodads" };
        AddChild(Terrain);
        AddChild(Buildings);
        AddChild(Doodads);
    }

    /// <summary>Load a region by id from an opened pack. Throws on malformed data.</summary>
    private CancellationToken _loadCancellation;
    public void Load(RegionPack pack, string regionId,CancellationToken cancellation=default)
    {
        ArgumentNullException.ThrowIfNull(pack);
        EnsureRoots();_loadCancellation=cancellation;
        Pack = pack;
        RegionId = regionId;

        string regionAssetId = $"data/vanilla/regions/{regionId}";
        JsonObject region = pack.ReadJson(regionAssetId);
        Origin = ReadVector3(region["origin"]);

        JsonObject bounds = region["bounds"]?.AsObject()
            ?? throw new InvalidDataException("Region JSON has no bounds.");
        float minX = ReadFloat(bounds["minX"]), minZ = ReadFloat(bounds["minZ"]);
        float maxX = ReadFloat(bounds["maxX"]), maxZ = ReadFloat(bounds["maxZ"]);
        float minY = ReadFloat(bounds["minY"]), maxY = ReadFloat(bounds["maxY"]);
        Bounds = new Aabb(new Vector3(minX, minY, minZ), new Vector3(maxX - minX, maxY - minY, maxZ - minZ));

        // FPS fork: a global-WMO region has no terrain block; the WMO's collision is the floor.
        long at = System.Diagnostics.Stopwatch.GetTimestamp();
        if (region["terrain"]?.AsObject() is { } terrain) LoadTerrain(pack, terrain);
        TerrainMs += System.Diagnostics.Stopwatch.GetElapsedTime(at).TotalMilliseconds;
        IsGlobalWmo = region["globalWmo"]?.GetValue<bool>() ?? false;
        if (region["spawn"]?.AsObject() is { } spawn)
        {
            SpawnPosition = ReadVector3(spawn["position"]);
            SpawnFacing = ReadFloat(spawn["facing"]);
        }

        if (region["collision"]?.AsObject() is { } collisionMap)
        {
            foreach (KeyValuePair<string, JsonNode?> entry in collisionMap)
            {
                if (entry.Value?.GetValue<string>() is { Length: > 0 } collisionAssetId)
                    _collisionByModel[entry.Key] = collisionAssetId;
            }
        }

        JsonArray placements = region["placements"]?.AsArray() ?? new JsonArray();
        LoadPlacements(pack, placements);

        var arenas = new List<Arena>();
        foreach (JsonNode? node in region["arenas"]?.AsArray() ?? new JsonArray())
        {
            if (node is not JsonObject arena) continue;
            arenas.Add(new Arena(
                ReadVector3(arena["position"]),
                ReadFloat(arena["heightRange"]),
                ReadFloat(arena["nearestObstacle"]),
                ReadFloat(arena["score"]),
                arena["viewYawDegrees"] is not null,
                ReadFloat(arena["viewYawDegrees"]),
                (int)ReadFloat(arena["viewObstruction"])));
        }
        Arenas = arenas;
    }

    private readonly Queue<(Node Parent,Node Child)> _adoption=new();
    public Dictionary<Node3D,List<ShaderMaterial>> BuildingMaterials {get;}=new();
    public void PrepareBuildingMaterials(){foreach(var root in Buildings.GetChildren().OfType<Node3D>()){
        var materials=new List<ShaderMaterial>();foreach(var mesh in PackGltf.FindNodes<MeshInstance3D>(root))if(mesh.Mesh is not null)for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)if(mesh.GetActiveMaterial(i) is ShaderMaterial material)materials.Add(material);BuildingMaterials[root]=materials;
    }}
    public int AdoptionRemaining=>_adoption.Count;
    /// <summary>Prepare disconnected edges off-thread; activation adds small batches on the game thread.</summary>
    public void StageAdoption()
    {
        void Split(Node parent){foreach(Node child in parent.GetChildren()){parent.RemoveChild(child);_adoption.Enqueue((parent,child));Split(child);}}
        foreach(var node in PackGltf.FindNodes<Node>(this))node.Owner=null;
        Split(this);
        foreach(var prototype in _prototypes.Values)prototype.Free();_prototypes.Clear();
    }
    public int Adopt(double budgetMs,bool fade=false)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();int count=0;
        while(_adoption.Count>0&&count<96&&(count==0||clock.Elapsed.TotalMilliseconds<budgetMs)){
            var edge=_adoption.Dequeue();
            if(fade&&edge.Child is MeshInstance3D mesh&&mesh.Mesh is not null)for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)if(mesh.GetActiveMaterial(i) is ShaderMaterial material)material.SetShaderParameter("stream_start",Time.GetTicksMsec()/1000f);
            edge.Parent.AddChild(edge.Child);count++;
        }
        return count;
    }
    public void DiscardPrepared()
    {
        // Every remaining child is detached, so free it independently before freeing the adopted tree.
        foreach(var edge in _adoption)edge.Child.Free();_adoption.Clear();
        foreach(var prototype in _prototypes.Values)prototype.Free();_prototypes.Clear();Free();
    }

    /// <summary>A surveyed open spot in scene space; see the pack builder's arena survey.</summary>
    public sealed record Arena(
        Vector3 Position,
        float HeightRange,
        float NearestObstacle,
        float Score,
        bool HasViewYaw,
        float ViewYawDegrees,
        int ViewObstruction);

    public IReadOnlyList<Arena> Arenas { get; private set; } = Array.Empty<Arena>();

    /// <summary>WoW world coordinates (X north, Y west, Z up) to this scene's local space.</summary>
    public Vector3 WorldToLocal(float worldX, float worldY, float worldZ)
    {
        const float mapCorner = 32f * 533.33333f;
        return new Vector3(mapCorner - worldY - Origin.X, worldZ - Origin.Y, mapCorner - worldX - Origin.Z);
    }

    /// <summary>Ground height under (x, z) from the terrain collision, or null outside the slice.</summary>
    public float? GroundHeight(float x, float z)
    {
        PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
        var query = PhysicsRayQueryParameters3D.Create(
            new Vector3(x, Bounds.End.Y + 200f, z),
            new Vector3(x, Bounds.Position.Y - 200f, z),
            TerrainLayer | WorldLayer); // FPS fork: WMO floors count as ground
        var hit = space.IntersectRay(query);
        if (hit.Count == 0) return null;
        return ((Vector3)hit["position"]).Y;
    }

    public List<(Aabb Bounds,Vector3[] Faces)> SurfaceChunks {get;}=[];
    private void LoadTerrain(RegionPack pack, JsonObject terrain)
    {
        string terrainAssetId = terrain["assetId"]?.GetValue<string>()
            ?? throw new InvalidDataException("Terrain block has no assetId.");
        long read = System.Diagnostics.Stopwatch.GetTimestamp();
        var direct = Prototypes is null ? null : TerrainMeshes.Read(pack.PathOf(terrainAssetId), (terrain["materials"]?.AsArray() ?? new JsonArray()).Select(m => m!["name"]!.GetValue<string>()).ToHashSet());
        Node3D terrainScene = direct is not null ? new Node3D { Name = "Ground" } : PackGltf.LoadScene(pack.PathOf(terrainAssetId), pack.Root,cache:false);
        GltfMs += System.Diagnostics.Stopwatch.GetElapsedTime(read).TotalMilliseconds;
        Terrain.AddChild(terrainScene);

        _splatShader ??= GD.Load<Shader>(TerrainShaderPath)
            ?? throw new InvalidDataException($"Missing splat shader at {TerrainShaderPath}.");

        JsonObject alphaAtlas = terrain["alphaAtlas"]?.AsObject()
            ?? throw new InvalidDataException("Terrain block has no alphaAtlas.");
        string alphaAssetId = alphaAtlas["assetId"]?.GetValue<string>()
            ?? throw new InvalidDataException("alphaAtlas has no assetId.");
        ImageTexture alphaTexture = pack.LoadTexture(alphaAssetId, mipmaps: false);

        var tilesetTextures = new Dictionary<string, ImageTexture>(StringComparer.Ordinal);
        ImageTexture Tileset(string assetId)
        {
            if (!tilesetTextures.TryGetValue(assetId, out ImageTexture? texture))
            {
                texture = pack.LoadTexture(assetId);
                tilesetTextures[assetId] = texture;
            }
            return texture;
        }

        var materials = new Dictionary<string, ShaderMaterial>(StringComparer.Ordinal);
        foreach (JsonNode? node in terrain["materials"]?.AsArray() ?? new JsonArray())
        {
            _loadCancellation.ThrowIfCancellationRequested();
            if (node is not JsonObject materialNode) continue;
            string name = materialNode["name"]?.GetValue<string>() ?? string.Empty;
            var layers = (materialNode["layers"]?.AsArray() ?? new JsonArray())
                .Select(layer => layer?.GetValue<string>())
                .ToList();

            var material = new ShaderMaterial { Shader = _splatShader };
            int layerCount = 0;
            for (int i = 0; i < 4; i++)
            {
                string? assetId = i < layers.Count ? layers[i] : null;
                if (assetId is null) continue;
                material.SetShaderParameter($"layer{i}", Tileset(assetId));
                layerCount = i + 1;
            }
            material.SetShaderParameter("layer_count", Math.Max(layerCount, 1));
            material.SetShaderParameter("alpha_atlas", alphaTexture);
            materials[name] = material;
        }

        int chunks = 0;
        if (direct is not null)
        {
            foreach (var chunk in direct)
            {
                var node = new MeshInstance3D { Mesh = chunk.Mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                node.SetSurfaceOverrideMaterial(0, materials[chunk.Material]);
                var body = new StaticBody3D { CollisionLayer = TerrainLayer, CollisionMask = 0 };
                body.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { Data = chunk.Faces } });
                node.AddChild(body);
                terrainScene.AddChild(node);
            }
            ChunkCount = direct.Count;
            return;
        }
        foreach (MeshInstance3D meshInstance in PackGltf.FindNodes<MeshInstance3D>(terrainScene))
        {
            Mesh? mesh = meshInstance.Mesh;
            if (mesh is null) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                string materialName = mesh.SurfaceGetMaterial(surface)?.ResourceName ?? string.Empty;
                if (materials.TryGetValue(materialName, out ShaderMaterial? splat))
                    meshInstance.SetSurfaceOverrideMaterial(surface, splat);
            }

            long collide = System.Diagnostics.Stopwatch.GetTimestamp();
            if(Prototypes is null){var transform=Transform3D.Identity;for(Node3D? n=meshInstance;n is not null&&n!=this;n=n.GetParent() as Node3D)transform=n.Transform*transform;
            var faces=mesh.GetFaces().Select(v=>transform*v).ToArray();if(faces.Length>0){var bounds=new Aabb(faces[0],Vector3.Zero);foreach(var v in faces)bounds=bounds.Expand(v);SurfaceChunks.Add((bounds,faces));}}
            meshInstance.CreateTrimeshCollision();
            foreach (StaticBody3D body in meshInstance.GetChildren().OfType<StaticBody3D>())
            {
                body.CollisionLayer = TerrainLayer;
                body.CollisionMask = 0;
            }
            CollideMs += System.Diagnostics.Stopwatch.GetElapsedTime(collide).TotalMilliseconds;
            chunks++;
        }
        ChunkCount = chunks;
    }

    /// <summary>FPS fork (DEC-106): placements already standing in a neighbouring tile. A map object on a seam is listed by
    /// every tile it touches; the first tile loaded keeps it.</summary>
    public HashSet<string>? Resident { get; init; }
    /// <summary>FPS fork: models (by the end of their asset id) this chapter leaves out, with everything standing in them.</summary>
    public string[] Without { get; init; } = [];
    /// <summary>FPS fork: models imported once for every tile of a zone; the owner frees them.</summary>
    public Dictionary<string, Node3D>? Prototypes { get; init; }
    /// <summary>FPS fork: where a zone's load time goes.</summary>
    public static double TerrainMs, GltfMs, ImportMs, CollideMs;
    private void LoadPlacements(RegionPack pack, JsonArray placements)
    {
        int placed = 0;
        var mine = new HashSet<string>();
        bool Elsewhere(string kind, long? id, long? parent)
        {
            if (Resident is null || id is null) return false;
            string key = parent is null ? $"{kind}:{id}" : $"wmo:{parent}";
            if (mine.Contains(key)) return parent is null && kind != "wmo";
            lock (Resident) if (!Resident.Add(key)) return true;
            mine.Add(key);
            return false;
        }
        foreach (JsonNode? node in placements)
        {
            _loadCancellation.ThrowIfCancellationRequested();
            if (node is not JsonObject placement) continue;
            string kind = placement["kind"]?.GetValue<string>() ?? "doodad";
            string assetId = placement["assetId"]?.GetValue<string>() ?? string.Empty;
            if (assetId.Length == 0 || !pack.Has(assetId)) continue;
            if (Without.Any(w => assetId.EndsWith(w, StringComparison.OrdinalIgnoreCase))) { if (placement["uniqueId"] is not null) mine.Add($"left:{placement["uniqueId"]}"); continue; }
            if (placement["parentUniqueId"] is { } leftWith && mine.Contains($"left:{leftWith}")) continue;
            if (Elsewhere(kind, placement["uniqueId"]?.GetValue<long>(), placement["parentUniqueId"]?.GetValue<long>())) continue;

            Node3D instance = Instantiate(pack, assetId);
            Vector3 position = ReadVector3(placement["position"]);
            Quaternion rotation = ReadQuaternion(placement["rotation"]);
            Vector3 scale = ReadVector3(placement["scale"], Vector3.One);
            instance.Transform = new Transform3D(new Basis(rotation).Scaled(scale), position);
            instance.Name = $"{kind}_{placement["uniqueId"]?.GetValue<long>() ?? placed}";
            instance.SetMeta("source_asset",assetId);
            if(placement["parentUniqueId"] is not null)instance.SetMeta("source_parent", "wmo_"+placement["parentUniqueId"]!.GetValue<long>());
            AttachCollision(pack, instance, assetId);
            (kind == "wmo" ? Buildings : Doodads).AddChild(instance);
            placed++;
        }
        // Embedded WMO props belong to the complete building, including its horizontal cut.
        foreach(var prop in Doodads.GetChildren().OfType<Node3D>().Where(n=>n.HasMeta("source_parent")).ToArray())
        {
            var owner=Buildings.GetChildren().OfType<Node3D>().FirstOrDefault(n=>n.Name.ToString()==prop.GetMeta("source_parent").AsString());
            if(owner is null)continue;
            var local=owner.Transform.AffineInverse()*prop.Transform;
            Doodads.RemoveChild(prop);owner.AddChild(prop);prop.Transform=local;
        }
        PlacementCount = placed;
    }

    /// <summary>
    /// Give a placement a static body from its model's baked collision mesh, if
    /// it has one. Most doodads do not, and that is correct: vanilla lets the
    /// player walk through trees, grass and most clutter.
    ///
    /// The shape rides the instance transform, so a rotated or scaled placement
    /// collides where it is drawn.
    /// </summary>
    private void AttachCollision(RegionPack pack, Node3D instance, string assetId)
    {
        if (!_collisionByModel.TryGetValue(assetId, out string? collisionAssetId)) return;

        if (!_collisionShapes.TryGetValue(collisionAssetId, out ConcavePolygonShape3D? shape))
        {
            shape = BuildCollisionShape(pack, collisionAssetId);
            _collisionShapes[collisionAssetId] = shape;
        }
        if (shape is null) return;

        var body = new StaticBody3D { Name = "Collision", CollisionLayer = WorldLayer, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = shape });
        instance.AddChild(body);
        CollisionBodyCount++;
    }

    /// <summary>
    /// Read a collision GLB's triangles into a trimesh shape. Shapes are shared
    /// between every placement of the same model - Godot reference-counts them,
    /// and a zone can place one fence hundreds of times.
    /// </summary>
    private static readonly Dictionary<string,WeakReference<ConcavePolygonShape3D>> SharedShapes=new();
    private static ConcavePolygonShape3D? BuildCollisionShape(RegionPack pack, string collisionAssetId)
    {
        if (!pack.Has(collisionAssetId)) return null;

        string key=pack.ObjectRoot+"/"+pack.Find(collisionAssetId)!.Sha256;
        lock(SharedShapes)if(SharedShapes.TryGetValue(key,out var reference)&&reference.TryGetTarget(out var cached)&&GodotObject.IsInstanceValid(cached))return cached;
        var faces=CollisionMeshReader.Read(pack.PathOf(collisionAssetId));
        if(faces.Length<3)return null;
        var shape = new ConcavePolygonShape3D();
        shape.SetFaces(faces);lock(SharedShapes){SharedShapes[key]=new WeakReference<ConcavePolygonShape3D>(shape);
        if(SharedShapes.Count>256)foreach(var old in SharedShapes.Where(p=>!p.Value.TryGetTarget(out _)).Select(p=>p.Key).ToArray())SharedShapes.Remove(old);}
        return shape;
    }

    private Node3D Instantiate(RegionPack pack, string assetId)
    {
        var known = Prototypes ?? _prototypes;
        if (!known.TryGetValue(assetId, out Node3D? prototype))
        {
            long at = System.Diagnostics.Stopwatch.GetTimestamp();
            prototype = PackGltf.LoadScene(pack.PathOf(assetId), pack.ObjectRoot, cache: Prototypes is null);
            BindExternalTextures(pack, prototype);
            ImportMs += System.Diagnostics.Stopwatch.GetElapsedTime(at).TotalMilliseconds;
            known[assetId] = prototype;
        }
        return (Node3D)prototype.Duplicate();
    }

    /// <summary>
    /// Bind textures the bake pulled out of the GLB. A material named
    /// <c>tex:&lt;assetId&gt;</c> gets that pack texture as its albedo.
    ///
    /// Textures live outside the model so the shared object store can
    /// deduplicate them and so they can be transcoded for mobile - see
    /// TextureExternalizer. Binding happens once per prototype, then every
    /// placement of that model shares it.
    /// </summary>
    private void BindExternalTextures(RegionPack pack, Node3D root)
    {
        foreach (MeshInstance3D meshInstance in PackGltf.FindNodes<MeshInstance3D>(root))
        {
            if (meshInstance.Mesh is not Mesh mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.SurfaceGetMaterial(surface) is not BaseMaterial3D material) continue;

                string name = material.ResourceName ?? string.Empty;
                if (!name.StartsWith(ExternalTexturePrefix, StringComparison.Ordinal)) continue;

                string textureAssetId = name[ExternalTexturePrefix.Length..];
                if (!_boundTextures.TryGetValue(textureAssetId, out Texture2D? texture))
                {
                    texture = pack.Has(textureAssetId) ? pack.LoadTexture(textureAssetId) : null;
                    _boundTextures[textureAssetId] = texture;
                    if (texture is null)
                        GD.PrintErr($"[region] material wants missing texture '{textureAssetId}'");
                }
                if (texture is null) continue;

                material.AlbedoTexture = texture;
                BoundTextureCount++;
            }
        }
    }

    public override void _ExitTree()
    {
        // Prototypes never enter the tree, so nothing frees them for us.
        foreach (Node3D prototype in _prototypes.Values) prototype.Free();
        _prototypes.Clear();
    }

    private static Vector3 ReadVector3(JsonNode? node, Vector3? fallback = null)
    {
        if (node is JsonArray { Count: >= 3 } array)
            return new Vector3(ReadFloat(array[0]), ReadFloat(array[1]), ReadFloat(array[2]));
        return fallback ?? throw new InvalidDataException("Expected a three-component vector.");
    }

    private static Quaternion ReadQuaternion(JsonNode? node)
    {
        if (node is JsonArray { Count: >= 4 } array)
            return new Quaternion(ReadFloat(array[0]), ReadFloat(array[1]), ReadFloat(array[2]), ReadFloat(array[3])).Normalized();
        return Quaternion.Identity;
    }

    private static float ReadFloat(JsonNode? node) => node is null ? 0f : (float)node.GetValue<double>();
}
