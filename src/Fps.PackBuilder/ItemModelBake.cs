using System.Text;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;

namespace Fps.PackBuilder;

/// <summary>
/// Bakes weapon item models for view models and floor drops (FPS-LAW WEAP-09, ENC-09). The ARPG's
/// gear compiler only models main-hand, off-hand, head and shoulder items because its ranged slot
/// never draws; this bake applies the same rule it uses for main-hand weapons —
/// <c>Item\ObjectComponents\Weapon\&lt;ModelName1&gt;.m2</c> with the display's <c>ModelTexture1</c> —
/// to every item in data/build/gear.json. Output ids: <c>models/vanilla/item/&lt;id&gt;</c> plus a
/// <c>data/vanilla/items</c> index.
/// </summary>
public static class ItemModelBake
{
    public static async Task<int> RunAsync(string clientData, string recipePath, string outputRoot, bool force, TextWriter log, CancellationToken ct)
    {
        string fullData = Path.GetFullPath(clientData);
        JsonObject recipe = JsonNode.Parse(await File.ReadAllTextAsync(recipePath, ct))!.AsObject();
        string fullOutput = Path.GetFullPath(outputRoot);
        string parent = Path.GetDirectoryName(fullOutput) ?? throw new InvalidDataException("output needs a parent directory");
        Directory.CreateDirectory(parent);
        string temporaryPrefix = $".{Path.GetFileName(fullOutput)}.items-source-";
        string temporaryRoot = Path.Combine(parent, $"{temporaryPrefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);
        try
        {
            using var mount = new MpqMount(fullData);
            var consumed = new SortedDictionary<string, string>(StringComparer.Ordinal);
            byte[]? Read(string path)
            {
                byte[]? bytes = mount.ReadFile(path.Replace('/', '\\'));
                if (bytes is not null) consumed[path.Replace('/', '\\')] = ContentHash.Sha256Hex(bytes);
                return bytes;
            }
            ItemDisplayInfoTable displays = ItemDisplayInfoTable.Parse(mount.ReadFile(ItemDisplayInfoTable.MpqPath) ?? throw new InvalidDataException("ItemDisplayInfo.dbc missing"));
            var assets = new List<RecipeAsset>();
            var index = new JsonArray();
            int missing = 0;

            foreach (JsonNode? node in recipe["items"]!.AsArray())
            {
                JsonObject item = node!.AsObject();
                string id = item["id"]!.GetValue<string>();
                uint displayId = (uint)item["visual"]!["displayId"]!.GetValue<int>();
                ItemDisplayInfoRow? row = displays.Find(displayId);
                if (row is null || string.IsNullOrWhiteSpace(row.ModelName1)) { missing++; await log.WriteLineAsync($"[items] {id}: display {displayId} has no model"); continue; }
                string stem = Path.GetFileNameWithoutExtension(row.ModelName1);
                string folder=item["visual"]!["inventoryType"]?.GetValue<int>()==14?"Shield":"Weapon";
                string path = $@"Item\ObjectComponents\{folder}\{stem}.m2";
                byte[]? bytes = Read(path);
                if (bytes is null) { missing++; await log.WriteLineAsync($"[items] {id}: missing {path}"); continue; }
                M2Model? model = M2Reader.Parse(bytes);
                if (model is null || !model.IsValid) { missing++; await log.WriteLineAsync($"[items] {id}: invalid M2 {path}"); continue; }

                var textures = new Dictionary<int, byte[]>();
                string textureStem = Path.GetFileNameWithoutExtension(row.ModelTexture1);
                for (int t = 0; t < model.Textures.Count; t++)
                {
                    if (model.Textures[t].Type == 0) continue;
                    byte[]? blp = string.IsNullOrWhiteSpace(textureStem) ? null : Read($@"Item\ObjectComponents\{folder}\{textureStem}.blp");
                    if (blp is not null) textures[t] = blp;
                }
                IReadOnlyList<StaticMeshPrimitive> primitives = M2StaticMeshBuilder.Build(model, Read, textures);
                if (primitives.Count == 0) { missing++; await log.WriteLineAsync($"[items] {id}: no drawable geometry"); continue; }
                string source = $"{id}.glb";
                StaticGlbWriter.Save(primitives, Path.Combine(temporaryRoot, source), "weapon");
                string assetId = $"models/vanilla/item/{id}";
                assets.Add(new RecipeAsset
                {
                    Id = assetId, Kind = "model", Source = source, MediaType = MediaTypes.GltfBinary,
                    Metadata = new JsonObject { ["role"] = "item", ["displayId"] = displayId, ["wowPath"] = path, ["texture"] = textureStem, ["triangleCount"] = primitives.Sum(p => p.TriangleCount), ["inventoryType"] = item["visual"]!["inventoryType"]?.GetValue<int>() },
                });
                index.Add(new JsonObject { ["id"] = id, ["assetId"] = assetId, ["displayId"] = displayId, ["displayName"] = item["displayName"]?.GetValue<string>(), ["weaponClass"] = item["visual"]!["weaponClass"]?.GetValue<string>() });
                await log.WriteLineAsync($"[items] {id}: {stem} {primitives.Sum(p => p.TriangleCount)} tris, {textures.Count} texture(s)");
            }

            await File.WriteAllTextAsync(Path.Combine(temporaryRoot, "items.json"), new JsonObject { ["schemaVersion"] = 1, ["items"] = index }.ToJsonString(), Encoding.UTF8, ct);
            assets.Add(new RecipeAsset { Id = "data/vanilla/items", Kind = "data", Source = "items.json", MediaType = MediaTypes.Json, DependsOn = assets.Select(a => a.Id).ToList() });
            var packRecipe = new PackRecipe
            {
                SchemaVersion = PackSchema.RecipeVersion,
                PackVersion = "vanilla-fps-items-v1",
                Source = new PackSource { Client = "world-of-warcraft", Era = "vanilla", Build = "1.12.1.5875", Fingerprint = Fingerprint(consumed) },
                Assets = assets,
            };
            PackBuildResult result = await new PackCompiler().BuildAsync(packRecipe, temporaryRoot, fullOutput, force, ct);
            await log.WriteLineAsync($"[items] {result.AssetCount} asset(s), {missing} missing, {result.ContentId[..23]}… -> {fullOutput}");
            return missing == 0 ? 0 : 3;
        }
        finally
        {
            if (Directory.Exists(temporaryRoot) && Path.GetFileName(temporaryRoot).StartsWith(temporaryPrefix, StringComparison.Ordinal))
                Directory.Delete(temporaryRoot, recursive: true);
        }
    }

    private static string Fingerprint(IReadOnlyDictionary<string, string> consumed)
    {
        var text = new StringBuilder();
        foreach ((string path, string hash) in consumed) text.Append(path.Replace('\\', '/').ToLowerInvariant()).Append(':').Append(hash).Append('\n');
        return ContentHash.AsContentId(ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
