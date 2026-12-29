using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;

namespace Fps.PackBuilder;

/// <summary>
/// Bakes the HUD art (FPS-LAW HUD-03, P4): FrameXML textures by role, the client's fonts, item icons
/// resolved through ItemDisplayInfo.dbc, and spell icons resolved through Spell.dbc → SpellIcon.dbc.
/// Recipe: data/build/ui.json. Output: a content-addressed pack with ids <c>textures/vanilla/ui/&lt;role&gt;</c>,
/// <c>fonts/vanilla/ui/&lt;name&gt;</c>, <c>textures/vanilla/icons/item/&lt;entry&gt;</c>, <c>textures/vanilla/icons/spell/&lt;id&gt;</c>
/// and a <c>data/vanilla/ui</c> index naming every icon file that was used.
/// </summary>
public static class UiPackBake
{
    public static async Task<int> RunAsync(string clientData, string recipePath, string itemsPath, string outputRoot, bool force, TextWriter log, CancellationToken ct)
    {
        string fullData = Path.GetFullPath(clientData);
        JsonObject recipe = JsonNode.Parse(await File.ReadAllTextAsync(recipePath, ct))!.AsObject();
        // Several snapshots may be named; the first to know an item wins (DEC-106).
        var items = new JsonArray(); var known = new HashSet<int>();
        foreach (string snapshot in itemsPath.Split(';'))
            foreach (JsonNode? item in JsonNode.Parse(await File.ReadAllTextAsync(snapshot, ct))!.AsArray())
                if (known.Add(item!["entry"]!.GetValue<int>())) items.Add(item.DeepClone());
        string fullOutput = Path.GetFullPath(outputRoot);
        string? parent = Path.GetDirectoryName(fullOutput) ?? throw new InvalidDataException("output needs a parent directory");
        Directory.CreateDirectory(parent);
        string temporaryPrefix = $".{Path.GetFileName(fullOutput)}.ui-source-";
        string temporaryRoot = Path.Combine(parent, $"{temporaryPrefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);
        try
        {
            using var mount = new MpqMount(fullData);
            var assets = new List<RecipeAsset>();
            var consumed = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var index = new JsonObject { ["schemaVersion"] = 1, ["textures"] = new JsonObject(), ["fonts"] = new JsonObject(), ["itemIcons"] = new JsonObject(), ["spellIcons"] = new JsonObject() };
            int missing = 0;

            bool AddTexture(string id, string mpqPath, string source, JsonObject into, string key)
            {
                byte[]? blp = mount.ReadFile(mpqPath);
                byte[]? png = blp is null ? null : TextureDecoding.TryDecodePng(blp);
                if (png is null) { missing++; log.WriteLine($"[ui] missing {mpqPath}"); return false; }
                consumed[mpqPath] = ContentHash.Sha256Hex(blp!);
                File.WriteAllBytes(Path.Combine(temporaryRoot, source), png);
                assets.Add(new RecipeAsset { Id = id, Kind = "texture", Source = source, MediaType = MediaTypes.Png, Metadata = new JsonObject { ["wowPath"] = mpqPath } });
                into[key] = id;
                return true;
            }

            foreach ((string role, JsonNode? node) in recipe["textures"]!.AsObject())
                AddTexture($"textures/vanilla/ui/{role}", node!.GetValue<string>(), $"ui-{role}.png", index["textures"]!.AsObject(), role);

            foreach ((string name, JsonNode? node) in recipe["fonts"]!.AsObject())
            {
                string path = node!.GetValue<string>();
                byte[]? bytes = mount.ReadFile(path);
                if (bytes is null) { missing++; await log.WriteLineAsync($"[ui] missing font {path}"); continue; }
                consumed[path] = ContentHash.Sha256Hex(bytes);
                string source = $"font-{name}.ttf";
                File.WriteAllBytes(Path.Combine(temporaryRoot, source), bytes);
                assets.Add(new RecipeAsset { Id = $"fonts/vanilla/ui/{name}", Kind = "font", Source = source, MediaType = "font/ttf", Metadata = new JsonObject { ["wowPath"] = path } });
                index["fonts"]![name] = $"fonts/vanilla/ui/{name}";
            }

            // Item icons: entry -> display_id (snapshot) -> ItemDisplayInfo.InventoryIcon -> Interface\Icons\<name>.blp
            byte[] displayDbc = mount.ReadFile(ItemDisplayInfoTable.MpqPath) ?? throw new InvalidDataException("ItemDisplayInfo.dbc missing");
            ItemDisplayInfoTable displays = ItemDisplayInfoTable.Parse(displayDbc);
            var displayByEntry = new Dictionary<int, (int display, string name)>();
            foreach (JsonNode? item in items)
            {
                JsonObject o = item!.AsObject();
                displayByEntry[o["entry"]!.GetValue<int>()] = (o["display_id"]!.GetValue<int>(), o["name"]!.GetValue<string>());
            }
            foreach (JsonNode? node in recipe["iconItems"]!.AsArray())
            {
                int entry = node!.GetValue<int>();
                if (!displayByEntry.TryGetValue(entry, out var d)) { missing++; await log.WriteLineAsync($"[ui] item {entry} not in the snapshot"); continue; }
                ItemDisplayInfoRow? row = displays.Find((uint)d.display);
                if (row is null || string.IsNullOrWhiteSpace(row.InventoryIcon)) { missing++; await log.WriteLineAsync($"[ui] item {entry} ({d.name}) has no icon"); continue; }
                string path = $@"Interface\Icons\{row.InventoryIcon}.blp";
                if (AddTexture($"textures/vanilla/icons/item/{entry}", path, $"icon-item-{entry}.png", index["itemIcons"]!.AsObject(), entry.ToString()))
                    index["itemIcons"]![entry.ToString()] = new JsonObject { ["asset"] = $"textures/vanilla/icons/item/{entry}", ["name"] = d.name, ["icon"] = row.InventoryIcon, ["displayId"] = d.display };
            }

            // Spell icons: Spell.dbc column SpellIconID -> SpellIcon.dbc path.
            byte[]? spellDbc = mount.ReadFile(@"DBFilesClient\Spell.dbc");
            byte[]? spellIconDbc = mount.ReadFile(@"DBFilesClient\SpellIcon.dbc");
            if (spellDbc is not null && spellIconDbc is not null)
            {
                DbcFile spells = DbcFile.Parse(spellDbc, "Spell");
                DbcFile icons = DbcFile.Parse(spellIconDbc, "SpellIcon");
                var iconPaths = new Dictionary<uint, string>();
                for (int r = 0; r < icons.RecordCount; r++) iconPaths[icons.GetUInt(r, 0)] = icons.GetString(r, 1);
                var spellRows = new Dictionary<uint, int>();
                for (int r = 0; r < spells.RecordCount; r++) spellRows[spells.GetUInt(r, 0)] = r;
                const int spellIconColumn = 117; // 1.12 Spell.dbc: SpellIconID
                foreach (JsonNode? node in recipe["iconSpells"]!.AsArray())
                {
                    uint id = node!.GetValue<uint>();
                    if (!spellRows.TryGetValue(id, out int r)) { missing++; await log.WriteLineAsync($"[ui] spell {id} unknown"); continue; }
                    uint iconId = spells.GetUInt(r, spellIconColumn);
                    if (!iconPaths.TryGetValue(iconId, out string? iconPath)) { missing++; await log.WriteLineAsync($"[ui] spell {id} icon {iconId} unknown"); continue; }
                    if (AddTexture($"textures/vanilla/icons/spell/{id}", iconPath + ".blp", $"icon-spell-{id}.png", index["spellIcons"]!.AsObject(), id.ToString()))
                        index["spellIcons"]![id.ToString()] = new JsonObject { ["asset"] = $"textures/vanilla/icons/spell/{id}", ["icon"] = iconPath };
                }
            }

            LoginSceneBake.Append(mount, temporaryRoot, assets, consumed);
            var audioFingerprints = new List<string>();
            FpsAudioAssets.Append(mount, temporaryRoot, assets, audioFingerprints);
            consumed["fps-audio-sources"] = ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(string.Join("\n",audioFingerprints)));
            await File.WriteAllTextAsync(Path.Combine(temporaryRoot, "ui.json"), index.ToJsonString(), Encoding.UTF8, ct);
            assets.Add(new RecipeAsset { Id = "data/vanilla/ui", Kind = "data", Source = "ui.json", MediaType = MediaTypes.Json, DependsOn = assets.Select(a => a.Id).ToList() });

            var packRecipe = new PackRecipe
            {
                SchemaVersion = PackSchema.RecipeVersion,
                PackVersion = "vanilla-fps-ui-v1",
                Source = new PackSource { Client = "world-of-warcraft", Era = "vanilla", Build = "1.12.1.5875", Fingerprint = Fingerprint(consumed) },
                Assets = assets,
            };
            PackBuildResult result = await new PackCompiler().BuildAsync(packRecipe, temporaryRoot, fullOutput, force, ct);
            await log.WriteLineAsync($"[ui] {result.AssetCount} asset(s), {missing} missing, {result.ContentId[..23]}… -> {fullOutput}");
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
