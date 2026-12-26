using System.Text;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;
using Arpg.PackBuilder.Vanilla;

namespace Fps.PackBuilder;

/// <summary>
/// Bakes gameobject displays (FPS-LAW ENC-03/04, PRES-01/04): the door, gate and lock models of
/// data/build/gameobjects.json through GameObjectDisplayInfo.dbc → the M2 → a skinned GLB carrying the
/// door clips MSUIClient's GameObjectAnimationLaw names (146 Close, 147 Closed, 148 Open, 149 Opened;
/// missing ones are remapped at runtime the way that law does), the model's collision mesh, and the
/// display's open/close sounds from SoundEntries.dbc. The ARPG has no gameobject compiler (its worlds
/// never open a door), so this is the FPS's own bake beside the world bake. Output ids:
/// <c>models/vanilla/gameobject/&lt;displayId&gt;</c> (+ <c>/collision</c>), <c>sounds/vanilla/&lt;id&gt;</c>,
/// and a <c>data/vanilla/gameobjects</c> index.
/// </summary>
public static class GameObjectBake
{
    public static readonly int[] DoorAnimations = { 0, 146, 147, 148, 149 };

    public static async Task<int> RunAsync(string clientData, string recipePath, string outputRoot, bool force, TextWriter log, CancellationToken ct)
    {
        string fullData = Path.GetFullPath(clientData);
        JsonObject recipe = JsonNode.Parse(await File.ReadAllTextAsync(recipePath, ct))!.AsObject();
        string fullOutput = Path.GetFullPath(outputRoot);
        string parent = Path.GetDirectoryName(fullOutput) ?? throw new InvalidDataException("output needs a parent directory");
        Directory.CreateDirectory(parent);
        string temporaryPrefix = $".{Path.GetFileName(fullOutput)}.gameobjects-source-";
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
            DbcFile displays = DbcFile.Parse(Read(@"DBFilesClient\GameObjectDisplayInfo.dbc") ?? throw new InvalidDataException("GameObjectDisplayInfo.dbc missing"), "GameObjectDisplayInfo");
            if (displays.FieldCount != 12) throw new InvalidDataException($"Expected the vanilla 12-field GameObjectDisplayInfo, got {displays.FieldCount}.");
            DbcFile sounds = DbcFile.Parse(Read(@"DBFilesClient\SoundEntries.dbc") ?? throw new InvalidDataException("SoundEntries.dbc missing"), "SoundEntries");
            var displayRows = new Dictionary<uint, int>();
            for (int r = 0; r < displays.RecordCount; r++) displayRows[displays.GetUInt(r, 0)] = r;
            var soundRows = new Dictionary<uint, int>();
            for (int r = 0; r < sounds.RecordCount; r++) soundRows[sounds.GetUInt(r, 0)] = r;

            var assets = new List<RecipeAsset>();
            var index = new JsonObject { ["schemaVersion"] = 1, ["displays"] = new JsonObject() };
            var soundAssets = new Dictionary<uint, string?>();
            int missing = 0, baked = 0;

            string? BakeSound(uint soundId)
            {
                if (soundId == 0) return null;
                if (soundAssets.TryGetValue(soundId, out string? known)) return known;
                soundAssets[soundId] = null;
                if (!soundRows.TryGetValue(soundId, out int row)) return null;
                // Vanilla SoundEntries: files at 3..12, directory at 23 (the ARPG's spell compiler reads it the same way).
                string directory = sounds.GetString(row, 23);
                for (int i = 3; i < 13; i++)
                {
                    string file = sounds.GetString(row, i);
                    if (file.Length == 0) continue;
                    string path = directory.TrimEnd('\\') + "\\" + file;
                    byte[]? bytes = Read(path);
                    if (bytes is null) continue;
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string media = ext switch { ".wav" => "audio/wav", ".mp3" => "audio/mpeg", ".ogg" => "audio/ogg", _ => "application/octet-stream" };
                    string source = $"sound-{soundId}{ext}";
                    File.WriteAllBytes(Path.Combine(temporaryRoot, source), bytes);
                    string id = $"sounds/vanilla/{soundId}";
                    assets.Add(new RecipeAsset { Id = id, Kind = "audio", Source = source, MediaType = media, Metadata = new JsonObject { ["wowPath"] = path, ["soundEntry"] = soundId } });
                    soundAssets[soundId] = id;
                    return id;
                }
                return null;
            }

            foreach (JsonNode? node in recipe["displays"]!.AsArray())
            {
                ct.ThrowIfCancellationRequested();
                uint displayId = node!.GetValue<uint>();
                if (!displayRows.TryGetValue(displayId, out int row)) { missing++; await log.WriteLineAsync($"[gameobjects] display {displayId} not in GameObjectDisplayInfo"); continue; }
                string modelName = displays.GetString(row, 1);
                string modelPath = Path.ChangeExtension(modelName.Replace('/', '\\'), ".m2");
                byte[]? bytes = Read(modelPath);
                M2Model? model = bytes is null ? null : M2Reader.Parse(bytes);
                if (model is null || !model.IsValid) { missing++; await log.WriteLineAsync($"[gameobjects] display {displayId}: missing or invalid {modelPath}"); continue; }

                // Textures: gameobject M2s carry their own hardcoded paths (type 0).
                var textures = new Dictionary<int, byte[]>();
                for (int t = 0; t < model.Textures.Count; t++)
                {
                    string? file = model.Textures[t].Filename;
                    if (string.IsNullOrWhiteSpace(file)) continue;
                    byte[]? blp = Read(file);
                    if (blp is not null) textures[t] = blp;
                }

                int[] animations = DoorAnimations.Where(id => model.TryFindSequenceIndexByAnimationId(id) >= 0).ToArray();
                string source = $"gameobject-{displayId}.glb";
                string sourcePath = Path.Combine(temporaryRoot, source);
                bool skinned = model.HasSkeleton && animations.Length > 0 && SkinnedGlbWriter.SaveSkinnedGlb(model, textures, sourcePath, animations);
                if (!skinned)
                {
                    // No skeleton or no door clips: a static mesh (the ARPG's doodad path).
                    IReadOnlyList<StaticMeshPrimitive> primitives = M2StaticMeshBuilder.Build(model, Read);
                    if (primitives.Count == 0) { missing++; await log.WriteLineAsync($"[gameobjects] display {displayId}: no drawable geometry"); continue; }
                    var textureIds = new Dictionary<string, string>(StringComparer.Ordinal);
                    TextureExternalizer.Externalize(primitives, assets, temporaryRoot, textureIds);
                    StaticGlbWriter.Save(primitives, sourcePath, "gameobject");
                    animations = Array.Empty<int>();
                }

                string assetId = $"models/vanilla/gameobject/{displayId}";
                var sound = new JsonObject();
                // GameObjectDisplayInfo sound slots (vanilla): 2 = stand/idle, 3 = open, 4 = ?, 5 = ?, 6 = close (MSUIClient GameObjectSoundCatalog reads them the same way).
                for (int s = 2; s < 12; s++)
                {
                    uint soundId = displays.GetUInt(row, s);
                    if (soundId == 0) continue;
                    string? id = BakeSound(soundId);
                    if (id is not null) sound[$"slot{s}"] = new JsonObject { ["soundEntry"] = soundId, ["asset"] = id };
                }
                var metadata = new JsonObject
                {
                    ["role"] = "gameobject", ["displayId"] = displayId, ["wowPath"] = modelPath, ["skinned"] = skinned,
                    ["animationIds"] = new JsonArray(animations.Select(a => (JsonNode)a).ToArray()),
                    ["animations"] = new JsonArray(animations.Select(a => (JsonNode)SkinnedGlbWriter.AnimationName(a)).ToArray()),
                    ["sounds"] = sound,
                };
                assets.Add(new RecipeAsset { Id = assetId, Kind = "model", Source = source, MediaType = MediaTypes.GltfBinary, Metadata = metadata });

                CollisionMeshBuilder.CollisionMesh collision = CollisionMeshBuilder.BuildM2(model);
                string? collisionId = null;
                if (!collision.IsEmpty)
                {
                    string collisionSource = $"gameobject-{displayId}.collision.glb";
                    StaticGlbWriter.Save([CollisionMeshBuilder.ToPrimitive(collision, "collision")], Path.Combine(temporaryRoot, collisionSource), "collision");
                    collisionId = assetId + "/collision";
                    assets.Add(new RecipeAsset
                    {
                        Id = collisionId, Kind = "model", Source = collisionSource, MediaType = MediaTypes.GltfBinary,
                        Metadata = new JsonObject { ["role"] = "collision", ["wowPath"] = modelPath, ["triangleCount"] = collision.TriangleCount },
                    });
                }
                index["displays"]![displayId.ToString()] = new JsonObject
                {
                    ["asset"] = assetId, ["collision"] = collisionId, ["wowPath"] = modelPath, ["skinned"] = skinned,
                    ["animationIds"] = new JsonArray(animations.Select(a => (JsonNode)a).ToArray()), ["sounds"] = sound.DeepClone(),
                };
                baked++;
                await log.WriteLineAsync($"[gameobjects] {displayId}: {Path.GetFileName(modelPath)} {(skinned ? "skinned, clips " + string.Join("/", animations) : "static")}, collision {collision.TriangleCount} tris, sounds {sound.Count}");
            }

            await File.WriteAllTextAsync(Path.Combine(temporaryRoot, "gameobjects.json"), index.ToJsonString(), Encoding.UTF8, ct);
            assets.Add(new RecipeAsset { Id = "data/vanilla/gameobjects", Kind = "data", Source = "gameobjects.json", MediaType = MediaTypes.Json, DependsOn = assets.Select(a => a.Id).ToList() });
            var packRecipe = new PackRecipe
            {
                SchemaVersion = PackSchema.RecipeVersion,
                PackVersion = "vanilla-fps-gameobjects-v1",
                Source = new PackSource { Client = "world-of-warcraft", Era = "vanilla", Build = "1.12.1.5875", Fingerprint = Fingerprint(consumed) },
                Assets = assets,
            };
            PackBuildResult result = await new PackCompiler().BuildAsync(packRecipe, temporaryRoot, fullOutput, force, ct);
            await log.WriteLineAsync($"[gameobjects] {baked} display(s), {result.AssetCount} asset(s), {missing} missing, {result.ContentId[..23]}… -> {fullOutput}");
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
