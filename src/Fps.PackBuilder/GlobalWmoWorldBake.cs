using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;
using Arpg.PackBuilder.Vanilla;

namespace Fps.PackBuilder;

/// <summary>
/// Bakes a global-WMO instance map (FPS-LAW PIPE-03): a WDT with <c>UsesGlobalWmo</c>, zero ADT
/// tiles and one MODF placement, such as Blackrock Depths. The ARPG's <c>vanilla-world</c> bake
/// enumerates ADT tiles and refuses such maps; this command feeds the WDT's single placement into
/// the same WMO mesh builder, collision builder, doodad compiler, texture externalizer and pack
/// compiler, and writes a one-tile <c>world.json</c> in the ARPG's schema-2 layout so the same
/// runtime loader opens it. The region JSON has no <c>terrain</c> block; the runtime treats that as
/// "the WMO is the floor".
/// </summary>
public static class GlobalWmoWorldBake
{
    public const string WmoModelIdPrefix = "models/vanilla/wmo";
    public const string DoodadModelIdPrefix = "models/vanilla/doodad";
    public const string RegionDataIdPrefix = "data/vanilla/regions";
    public const int RegionSchemaVersion = 1;

    public sealed record Options(
        string ClientDataPath,
        string OutputRoot,
        string MapDirectory,
        bool Force,
        Vector3? SpawnWorld,
        float SpawnFacing,
        string? SpawnSource);

    public static async Task<int> RunAsync(Options options, TextWriter log, CancellationToken ct)
    {
        string fullData = Path.GetFullPath(options.ClientDataPath);
        if (!Directory.Exists(fullData))
            throw new DirectoryNotFoundException($"Vanilla client Data directory '{fullData}' does not exist.");
        string worldRoot = Path.GetFullPath(options.OutputRoot);
        Directory.CreateDirectory(worldRoot);

        using var mount = new MpqMount(fullData);
        if (mount.ArchiveCount == 0) throw new InvalidDataException($"No MPQ archives could be mounted from '{fullData}'.");

        WdtFile wdt = WdtFile.Read(mount, options.MapDirectory)
            ?? throw new InvalidDataException($"No WDT for map '{options.MapDirectory}'.");
        if (!wdt.UsesGlobalWmo || wdt.GlobalWmo is null)
            throw new InvalidDataException($"Map '{options.MapDirectory}' is a terrain map ({wdt.TileCount} tiles); use the ARPG's vanilla-world bake.");

        // A WDT's MODF is placement space WITHOUT the map-corner offset (MSUIClient's
        // global-wmo-clinical-check maps its bbox as world = (-Z, -X, Y)); ADT MODFs carry the
        // offset. Add it once here so the same WmoTransform and the same WorldToPlacement apply.
        WmoPlacement raw = wdt.GlobalWmo;
        var placement = new WmoPlacement
        {
            ModelPath = raw.ModelPath, UniqueId = raw.UniqueId, DoodadSet = raw.DoodadSet,
            PosX = raw.PosX + WorldPlacement.MapCorner, PosY = raw.PosY, PosZ = raw.PosZ + WorldPlacement.MapCorner,
            RotX = raw.RotX, RotY = raw.RotY, RotZ = raw.RotZ,
        };
        Matrix4x4 transform = WorldPlacement.WmoTransform(placement);
        var (wmoPosition, _, _) = WorldPlacement.Decompose(transform);
        (int col, int row) = WorldPlacement.TileOf(wmoPosition);
        var origin = new Vector3(col * WorldPlacement.TileSize, 0f, row * WorldPlacement.TileSize);
        string regionId = $"tile_{col}_{row}";
        string tileRoot = Path.Combine(worldRoot, regionId);
        string temporaryPrefix = $".{regionId}.global-wmo-source-";
        string temporaryRoot = Path.Combine(worldRoot, $"{temporaryPrefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);

        await log.WriteLineAsync($"[global-wmo] {options.MapDirectory}: {placement.ModelPath} at {Fmt(wmoPosition)} (tile {col},{row}, doodad set {placement.DoodadSet})");

        try
        {
            var consumed = new SortedDictionary<string, string>(StringComparer.Ordinal);
            byte[]? ReadBlp(string path)
            {
                byte[]? bytes = mount.ReadFile(path.Replace('/', '\\'));
                if (bytes is not null) consumed[path.Replace('/', '\\')] = ContentHash.Sha256Hex(bytes);
                return bytes;
            }

            WmoModel wmo = WmoModel.Read(mount, placement.ModelPath)
                ?? throw new InvalidDataException($"WMO '{placement.ModelPath}' could not be read.");
            consumed[placement.ModelPath.Replace('/', '\\')] = "wmo";

            var assets = new List<RecipeAsset>();
            var textureIdByHash = new Dictionary<string, string>(StringComparer.Ordinal);
            var collisionAssets = new Dictionary<string, string>(StringComparer.Ordinal);

            // ── The WMO itself ───────────────────────────────────────────────
            IReadOnlyList<StaticMeshPrimitive> primitives = WmoMeshBuilder.Build(wmo, ReadBlp, new WmoMeshBuilder.Options { IncludeInteriorGroups = true });
            if (primitives.Count == 0) throw new InvalidDataException("WMO has no drawable geometry.");
            string wmoAssetId = $"{WmoModelIdPrefix}/{VanillaRegionPackCompiler.SanitizeId(placement.ModelPath)}";
            TextureExternalizer.Externalize(primitives, assets, temporaryRoot, textureIdByHash);
            StaticGlbWriter.Save(primitives, Path.Combine(temporaryRoot, "wmo-000.glb"), "wmo");
            int groupCount = wmo.Groups.Count(g => g is not null);
            assets.Add(new RecipeAsset
            {
                Id = wmoAssetId, Kind = "model", Source = "wmo-000.glb", MediaType = MediaTypes.GltfBinary,
                Metadata = new JsonObject
                {
                    ["role"] = "wmo", ["scale"] = 1.0, ["wowPath"] = placement.ModelPath,
                    ["groupCount"] = groupCount, ["triangleCount"] = primitives.Sum(p => p.TriangleCount),
                },
            });

            CollisionMeshBuilder.CollisionMesh wmoCollision = CollisionMeshBuilder.BuildWmo(wmo, includeInteriorGroups: true);
            if (!wmoCollision.IsEmpty)
            {
                StaticGlbWriter.Save([CollisionMeshBuilder.ToPrimitive(wmoCollision, "collision")], Path.Combine(temporaryRoot, "wmo-000.collision.glb"), "collision");
                assets.Add(new RecipeAsset
                {
                    Id = wmoAssetId + "/collision", Kind = "model", Source = "wmo-000.collision.glb", MediaType = MediaTypes.GltfBinary,
                    Metadata = new JsonObject { ["role"] = "collision", ["wowPath"] = placement.ModelPath, ["triangleCount"] = wmoCollision.TriangleCount },
                });
                collisionAssets[wmoAssetId] = wmoAssetId + "/collision";
            }
            await log.WriteLineAsync($"[global-wmo] wmo: {groupCount} group(s), {primitives.Count} primitive(s), {primitives.Sum(p => p.TriangleCount)} tris, {wmoCollision.TriangleCount} collision tris, {textureIdByHash.Count} texture(s)");

            // Bounds in region space from the collision (or render) geometry.
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            IEnumerable<Vector3> boundSource = wmoCollision.IsEmpty ? primitives.SelectMany(p => p.Positions) : wmoCollision.Positions;
            foreach (Vector3 p in boundSource)
            {
                Vector3 t = Vector3.Transform(p, transform) - origin;
                min = Vector3.Min(min, t);
                max = Vector3.Max(max, t);
            }

            // ── Doodads of the placed sets ───────────────────────────────────
            var doodadPaths = new List<string>();
            var doodadSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (WmoDoodadDef d in EnumerateWmoDoodads(wmo, placement))
            {
                if (string.IsNullOrWhiteSpace(d.ModelPath)) continue;
                string normalized = CreatureModelResolver.NormalizeModelPath(d.ModelPath.Replace('/', '\\'));
                if (doodadSeen.Add(normalized)) doodadPaths.Add(normalized);
            }

            var doodadAssets = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            int doodadIndex = 0, missingDoodads = 0;
            foreach (string path in doodadPaths)
            {
                ct.ThrowIfCancellationRequested();
                byte[]? bytes = mount.ReadFile(path);
                M2Model? model = bytes is null ? null : M2Reader.Parse(bytes);
                if (model is null || !model.IsValid) { doodadAssets[path] = null; missingDoodads++; continue; }
                consumed[path] = ContentHash.Sha256Hex(bytes!);

                IReadOnlyList<StaticMeshPrimitive> doodadPrimitives = M2StaticMeshBuilder.Build(model, ReadBlp);
                if (doodadPrimitives.Count == 0) { doodadAssets[path] = null; continue; }

                string assetId = $"{DoodadModelIdPrefix}/{VanillaRegionPackCompiler.SanitizeId(path)}";
                string source = $"doodad-{doodadIndex++:D4}.glb";
                TextureExternalizer.Externalize(doodadPrimitives, assets, temporaryRoot, textureIdByHash);
                StaticGlbWriter.Save(doodadPrimitives, Path.Combine(temporaryRoot, source), "doodad");
                assets.Add(new RecipeAsset
                {
                    Id = assetId, Kind = "model", Source = source, MediaType = MediaTypes.GltfBinary,
                    Metadata = new JsonObject { ["role"] = "doodad", ["scale"] = 1.0, ["wowPath"] = path, ["triangleCount"] = doodadPrimitives.Sum(p => p.TriangleCount) },
                });
                doodadAssets[path] = assetId;

                CollisionMeshBuilder.CollisionMesh doodadCollision = CollisionMeshBuilder.BuildM2(model);
                if (!doodadCollision.IsEmpty)
                {
                    string collisionSource = $"doodad-{doodadIndex - 1:D4}.collision.glb";
                    StaticGlbWriter.Save([CollisionMeshBuilder.ToPrimitive(doodadCollision, "collision")], Path.Combine(temporaryRoot, collisionSource), "collision");
                    assets.Add(new RecipeAsset
                    {
                        Id = assetId + "/collision", Kind = "model", Source = collisionSource, MediaType = MediaTypes.GltfBinary,
                        Metadata = new JsonObject { ["role"] = "collision", ["wowPath"] = path, ["triangleCount"] = doodadCollision.TriangleCount },
                    });
                    collisionAssets[assetId] = assetId + "/collision";
                }
            }

            // ── Placements ───────────────────────────────────────────────────
            var placements = new JsonArray { PlacementNode("wmo", wmoAssetId, transform, origin, placement.UniqueId, "modf", null) };
            int placedDoodads = 0, skipped = 0;
            foreach (WmoDoodadDef d in EnumerateWmoDoodads(wmo, placement))
            {
                string path = CreatureModelResolver.NormalizeModelPath(d.ModelPath.Replace('/', '\\'));
                if (!doodadAssets.TryGetValue(path, out string? assetId) || assetId is null) { skipped++; continue; }
                Matrix4x4 world = WorldPlacement.WmoDoodadLocalTransform(d) * transform;
                placements.Add(PlacementNode("doodad", assetId, world, origin, placement.UniqueId, "modd", placement.UniqueId));
                placedDoodads++;
            }
            await log.WriteLineAsync($"[global-wmo] doodads: {doodadPaths.Count} model(s), {missingDoodads} missing, {placedDoodads} placed, {skipped} skipped");

            // ── Region data (no terrain block: the WMO is the floor) ─────────
            Vector3 worldCenter = WorldPlacement.PlacementToWorld(wmoPosition);
            var regionNode = new JsonObject
            {
                ["schemaVersion"] = RegionSchemaVersion,
                ["regionId"] = regionId,
                ["map"] = options.MapDirectory,
                ["units"] = "yards",
                ["space"] = "placement-y-up-minus-origin",
                ["globalWmo"] = true,
                ["origin"] = Vec(origin),
                ["worldCenter"] = new JsonArray(Round(worldCenter.X), Round(worldCenter.Y), Round(worldCenter.Z)),
                ["bounds"] = new JsonObject
                {
                    ["minX"] = Round(min.X), ["minZ"] = Round(min.Z), ["maxX"] = Round(max.X), ["maxZ"] = Round(max.Z),
                    ["minY"] = Round(min.Y), ["maxY"] = Round(max.Y),
                },
                ["collision"] = new JsonObject(collisionAssets.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
                ["placements"] = placements,
                ["arenas"] = new JsonArray(),
            };
            if (options.SpawnWorld is { } spawnWorld)
            {
                Vector3 spawn = WorldPlacement.WorldToPlacement(spawnWorld.X, spawnWorld.Y, spawnWorld.Z) - origin;
                regionNode["spawn"] = new JsonObject
                {
                    ["position"] = Vec(spawn), ["facing"] = Round(options.SpawnFacing),
                    ["world"] = new JsonArray(Round(spawnWorld.X), Round(spawnWorld.Y), Round(spawnWorld.Z)),
                    ["source"] = options.SpawnSource,
                };
            }
            await File.WriteAllTextAsync(Path.Combine(temporaryRoot, "region.json"), regionNode.ToJsonString(new JsonSerializerOptions { WriteIndented = false }), Encoding.UTF8, ct);
            assets.Add(new RecipeAsset
            {
                Id = $"{RegionDataIdPrefix}/{regionId}", Kind = "data", Source = "region.json", MediaType = MediaTypes.Json,
                DependsOn = assets.Where(a => a.Kind == "model").Select(a => a.Id).ToList(),
                Metadata = new JsonObject { ["role"] = "region", ["regionId"] = regionId, ["origin"] = Vec(origin), ["globalWmo"] = true },
            });

            var recipe = new PackRecipe
            {
                SchemaVersion = PackSchema.RecipeVersion,
                PackVersion = $"vanilla-global-wmo-{regionId}-v1",
                Source = new PackSource { Client = "world-of-warcraft", Era = "vanilla", Build = "1.12.1.5875", Fingerprint = Fingerprint(consumed) },
                Assets = assets,
            };
            int liquidQuads = MliqBake.Add(wmo, transform, origin, ReadBlp, temporaryRoot, assets);
            await log.WriteLineAsync($"[global-wmo] MLIQ: {liquidQuads} visible liquid quads");
            await log.WriteLineAsync($"[global-wmo] compiling {assets.Count} asset(s) into {tileRoot}");
            PackBuildResult result = await new PackCompiler().BuildAsync(recipe, temporaryRoot, tileRoot, options.Force, ct);

            // ── One-tile world index (ARPG schema 2; objects stay in the tile) ──
            long storeBytes = Directory.EnumerateFiles(tileRoot, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            var worldIndex = new JsonObject
            {
                ["schemaVersion"] = 2,
                ["map"] = options.MapDirectory,
                ["tileSize"] = Round(WorldPlacement.TileSize),
                ["mapCorner"] = Round(WorldPlacement.MapCorner),
                ["objectRoot"] = regionId,
                ["storeBytes"] = storeBytes,
                ["tileCount"] = 1,
                ["globalWmo"] = new JsonObject
                {
                    ["modelPath"] = placement.ModelPath, ["uniqueId"] = placement.UniqueId, ["doodadSet"] = placement.DoodadSet,
                    ["position"] = Vec(wmoPosition - origin), ["groupCount"] = groupCount,
                    ["liquidQuads"] = liquidQuads,
                },
                ["tiles"] = new JsonArray(new JsonObject
                {
                    ["id"] = regionId, ["col"] = col, ["row"] = row, ["packDirectory"] = regionId,
                    ["contentId"] = result.ContentId, ["assetCount"] = result.AssetCount,
                    ["originPackX"] = Round(origin.X), ["originPackZ"] = Round(origin.Z),
                }),
            };
            if (regionNode["spawn"] is JsonObject spawnNode) worldIndex["spawn"] = spawnNode.DeepClone();
            await File.WriteAllTextAsync(Path.Combine(worldRoot, "world.json"), worldIndex.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8, ct);
            await log.WriteLineAsync($"[global-wmo] world.json written: {result.AssetCount} asset(s), {storeBytes / (1024 * 1024)} MB, content {result.ContentId[..23]}…");
            return 0;
        }
        finally
        {
            if (Directory.Exists(temporaryRoot) && Path.GetFileName(temporaryRoot).StartsWith(temporaryPrefix, StringComparison.Ordinal))
                Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    private static IEnumerable<WmoDoodadDef> EnumerateWmoDoodads(WmoModel wmo, WmoPlacement placement)
    {
        foreach (WmoDoodadDef d in wmo.DoodadsInSet(0)) yield return d;
        if (placement.DoodadSet != 0)
            foreach (WmoDoodadDef d in wmo.DoodadsInSet(placement.DoodadSet)) yield return d;
    }

    private static JsonObject PlacementNode(string kind, string assetId, Matrix4x4 transform, Vector3 origin, uint uniqueId, string source, uint? parentUniqueId)
    {
        var (position, rotation, scale) = WorldPlacement.Decompose(transform);
        var node = new JsonObject
        {
            ["kind"] = kind, ["assetId"] = assetId, ["position"] = Vec(position - origin),
            ["rotation"] = new JsonArray(Round(rotation.X), Round(rotation.Y), Round(rotation.Z), Round(rotation.W)),
            ["scale"] = Vec(scale), ["uniqueId"] = uniqueId, ["source"] = source,
        };
        if (parentUniqueId is not null) node["parentUniqueId"] = parentUniqueId.Value;
        return node;
    }

    private static JsonArray Vec(Vector3 v) => new(Round(v.X), Round(v.Y), Round(v.Z));
    private static double Round(float value) => Math.Round(value, 4);
    private static string Fmt(Vector3 v) => string.Create(CultureInfo.InvariantCulture, $"({v.X:F1}, {v.Y:F1}, {v.Z:F1})");

    private static string Fingerprint(IReadOnlyDictionary<string, string> consumed)
    {
        var text = new StringBuilder();
        foreach ((string path, string hash) in consumed)
            text.Append(path.Replace('\\', '/').ToLowerInvariant()).Append(':').Append(hash).Append('\n');
        return ContentHash.AsContentId(ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
