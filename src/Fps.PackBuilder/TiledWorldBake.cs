using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Cli;
using Arpg.PackBuilder.Packaging;
using Arpg.PackBuilder.Vanilla;
using SkiaSharp;

namespace Fps.PackBuilder;

/// <summary>
/// DEC-106, PIPE-02/03: a map of terrain tiles. Each tile goes through the vendored region compiler, all tiles share one
/// object store, and <c>world.json</c> lists them. Terrain and building water is written beside them, adapted from ARPG
/// tools/MenuAssets/LiquidArtwork.cs, one small file per tile.
/// </summary>
public static class TiledWorldBake
{
    public sealed record Options(string ClientData, string Output, string Map, string Tiles, int Workers, bool Force = false);

    /// <summary>"30-35,48-51;32,47": ranges of columns and rows, or single tiles.</summary>
    public static IReadOnlyList<WorldTiles.Tile> Parse(string spec, IReadOnlyCollection<WorldTiles.Tile> present)
    {
        var wanted = new HashSet<WorldTiles.Tile>();
        foreach (string part in spec.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int[][] range = part.Split(',').Select(p => p.Split('-').Select(int.Parse).ToArray()).ToArray();
            if (range.Length != 2) throw new ArgumentException($"--tiles needs columns,rows: '{part}'");
            for (int c = range[0][0]; c <= range[0][^1]; c++) for (int r = range[1][0]; r <= range[1][^1]; r++) wanted.Add(new(c, r));
        }
        return present.Where(wanted.Contains).OrderBy(t => t.Row).ThenBy(t => t.Col).ToArray();
    }

    public static async Task<int> RunAsync(Options o, TextWriter log, CancellationToken cancel)
    {
        var present = WorldTiles.ReadPresentTiles(o.ClientData, o.Map, out WmoPlacement? global);
        if (global is not null) throw new ArgumentException($"{o.Map} is one building; use global-wmo.");
        var tiles = o.Tiles == "all" ? present : Parse(o.Tiles, present);
        if (tiles.Count == 0) throw new ArgumentException("no such tiles");
        Directory.CreateDirectory(o.Output);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var index = new ConcurrentBag<(WorldTiles.Tile Tile, string Content, int Assets)>();
        var failed = new ConcurrentBag<string>();
        await Parallel.ForEachAsync(tiles, new ParallelOptions { MaxDegreeOfParallelism = o.Workers, CancellationToken = cancel }, async (tile, token) =>
        {
            string output = Path.Combine(o.Output, tile.Id), manifest = Path.Combine(output, "manifest.json");
            try
            {
                if (!o.Force && File.Exists(manifest)) // A finished tile is kept: a stopped build goes on where it was.
                {
                    var done = JsonNode.Parse(await File.ReadAllTextAsync(manifest, token))!.AsObject();
                    index.Add((tile, done["contentId"]?.GetValue<string>() ?? "", done["assets"]?.AsArray().Count ?? 0));
                    return;
                }
                (float x, float y) = tile.CentreWorld();
                var result = await new VanillaRegionPackCompiler().BuildAsync(o.ClientData, output,
                    // A hair inside the grid: on the exact line, rounding gave column 28 a chunk of its neighbour and an origin 33 yards off.
                    new RegionRequest(tile.Id, o.Map, x, y, 0, WorldTiles.TileHalfExtent - .03f, WorldTiles.TileHalfExtent - .03f), true, TextWriter.Null, token);
                index.Add((tile, result.ContentId, result.AssetCount));
                await log.WriteLineAsync($"[tiles] {tile.Id}: {result.AssetCount} assets, {index.Count}/{tiles.Count} after {clock.Elapsed.TotalSeconds:F0} s");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException) { failed.Add($"{tile.Id}: {ex.Message}"); }
        });
        foreach (string f in failed) await log.WriteLineAsync($"[tiles] FAILED {f}");
        var store = WorldAssetStore.Consolidate(o.Output, tiles.Select(t => Path.Combine(o.Output, t.Id)), cancel);
        // Everything in a tile is placed from its origin, so a tile that did not start on the grid would shift its buildings off the ground.
        foreach (var tile in tiles)
        {
            string manifest = Path.Combine(o.Output, tile.Id, "manifest.json");
            if (!File.Exists(manifest)) continue;
            string? path = JsonNode.Parse(await File.ReadAllTextAsync(manifest, cancel))!["assets"]!.AsArray().FirstOrDefault(a => a!["id"]!.GetValue<string>() == $"data/vanilla/regions/{tile.Id}")?["objectPath"]?.GetValue<string>();
            string? file = new[] { Path.Combine(o.Output, tile.Id), o.Output, Path.Combine(o.Output, "store") }.Select(d => Path.Combine(d, path ?? "?")).FirstOrDefault(File.Exists);
            JsonArray? origin = file is null ? null : JsonNode.Parse(await File.ReadAllTextAsync(file, cancel))!["origin"] as JsonArray;
            if (origin is null) { failed.Add($"{tile.Id}: no region origin to check"); continue; }
            double dx = origin[0]!.GetValue<double>() - tile.Col * (double)WorldTiles.TileSize, dz = origin[2]!.GetValue<double>() - tile.Row * (double)WorldTiles.TileSize;
            if (Math.Abs(dx) > .1 || Math.Abs(dz) > .1) failed.Add($"{tile.Id}: starts {dx:F1}, {dz:F1} yards off the grid; delete its folder and run again");
        }
        foreach (string f in failed.Where(f => f.Contains("origin") || f.Contains("grid"))) await log.WriteLineAsync($"[tiles] FAILED {f}");
        var rows = new JsonArray(index.OrderBy(t => t.Tile.Row).ThenBy(t => t.Tile.Col).Select(t => (JsonNode)new JsonObject
        {
            ["id"] = t.Tile.Id, ["col"] = t.Tile.Col, ["row"] = t.Tile.Row, ["packDirectory"] = t.Tile.Id, ["contentId"] = t.Content, ["assetCount"] = t.Assets,
            ["originPackX"] = t.Tile.Col * WorldTiles.TileSize, ["originPackZ"] = t.Tile.Row * WorldTiles.TileSize,
        }).ToArray());
        (int terrain, int building) = Liquids(o.ClientData, o.Map, index.Select(t => t.Tile).ToHashSet(), Path.Combine(o.Output, "liquids"));
        // PRES-01. The client's own light tables (Light*.dbc and dnc.db): sun, sky bands, fog and clouds by place and hour.
        using (var mount = new MpqMount(o.ClientData)) VanillaLightingAssets.Append(mount, o.Output, [], []);
        await File.WriteAllTextAsync(Path.Combine(o.Output, "world.json"), new JsonObject
        {
            ["schemaVersion"] = 2, ["map"] = o.Map, ["globalWmo"] = false, ["tileSize"] = WorldTiles.TileSize, ["mapCorner"] = WorldTiles.MapCorner,
            ["objectRoot"] = ".", ["storeBytes"] = store.StoreBytes, ["tileCount"] = rows.Count, ["liquids"] = "liquids", ["tiles"] = rows,
        }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), cancel);
        await log.WriteLineAsync($"[tiles] {o.Map}: {rows.Count} tiles, store {store.StoreBytes / 1048576} MB, water {terrain} terrain and {building} building quads, {clock.Elapsed.TotalSeconds:F0} s");
        return failed.IsEmpty ? 0 : 1;
    }

    private sealed class Surface { public int Kind { get; set; } public List<float> Vertices { get; set; } = []; public List<float> Depth { get; set; } = []; }

    private static (int, int) Liquids(string client, string map, HashSet<WorldTiles.Tile> tiles, string output)
    {
        Directory.CreateDirectory(output);
        using var mount = new MpqMount(client);
        var buckets = new Dictionary<WorldTiles.Tile, Dictionary<int, Surface>>();
        var seen = new HashSet<uint>();
        var models = new Dictionary<string, List<WmoLiquid>>(StringComparer.OrdinalIgnoreCase);
        int terrain = 0, building = 0;
        void Quad(Vector3[] v, float[] depth, int kind, bool wmo)
        {
            (int col, int row) = WorldPlacement.TileOf((v[0] + v[1] + v[2] + v[3]) * .25f);
            var key = new WorldTiles.Tile(col, row);
            if (!tiles.Contains(key)) return;
            if (!buckets.TryGetValue(key, out var kinds)) buckets[key] = kinds = [];
            if (!kinds.TryGetValue(kind, out var surface)) kinds[kind] = surface = new() { Kind = kind };
            foreach (var p in v) surface.Vertices.AddRange([p.X, p.Y, p.Z]);
            surface.Depth.AddRange(depth);
            if (wmo) building++; else terrain++;
        }
        foreach (var tile in tiles)
        {
            if (AdtReader.Read(mount, map, tile.Col, tile.Row) is not { } adt) continue;
            foreach (var chunk in adt.Chunks)
            {
                if (chunk?.Liquid is null) continue;
                foreach (var layer in chunk.Liquid)
                {
                    int kind = layer.LiquidType switch { 1 => 1, 6 => 2, 3 => 3, _ => 0 };
                    void Cell(int x0, int y0, int step)
                    {
                        int[] xs = [x0, x0 + step, x0 + step, x0], ys = [y0, y0, y0 + step, y0 + step];
                        var v = new Vector3[4]; var depth = new float[4];
                        for (int i = 0; i < 4; i++)
                        {
                            float h = layer.VertexHeights[ys[i] * 9 + xs[i]];
                            v[i] = new(tile.Col * WorldPlacement.TileSize + (chunk.IndexX * 8 + xs[i]) * WorldPlacement.CellSize, h, tile.Row * WorldPlacement.TileSize + (chunk.IndexY * 8 + ys[i]) * WorldPlacement.CellSize);
                            depth[i] = Math.Max(0, h - chunk.BaseZ - chunk.OuterHeight(xs[i], ys[i]));
                        }
                        Quad(v, depth, kind, false);
                    }
                    bool flat = layer.TileRender.All(r => r) && layer.VertexHeights.Max() - layer.VertexHeights.Min() < .002f;
                    for (int y = 0; y < 9 && flat; y++) for (int x = 0; x < 9; x++) if (layer.VertexHeights[y * 9 + x] - chunk.BaseZ - chunk.OuterHeight(x, y) < 8) { flat = false; break; }
                    if (flat) { Cell(0, 0, 8); continue; }
                    for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) if (layer.TileRender[y * 8 + x]) Cell(x, y, 1);
                }
            }
            foreach (var placement in adt.Wmos)
            {
                if (!seen.Add(placement.UniqueId)) continue;
                if (!models.TryGetValue(placement.ModelPath, out var liquids))
                {
                    models[placement.ModelPath] = liquids = [];
                    if (mount.ReadFile(placement.ModelPath) is { } bytes && WmoReader.ParseRoot(bytes) is { } root)
                        for (int g = 0; g < root.NGroups; g++)
                            if (mount.ReadFile(WmoReader.GroupPath(placement.ModelPath, g)) is { } group && WmoReader.ParseGroup(group, root.Flags)?.Liquid is { } liquid) liquids.Add(liquid);
                }
                var transform = WorldPlacement.WmoBasis * WorldPlacement.WmoTransform(placement);
                foreach (var liquid in liquids)
                    for (int y = 0; y < liquid.YTiles; y++) for (int x = 0; x < liquid.XTiles; x++)
                    {
                        if (liquid.IsHidden(x, y)) continue;
                        int[] xs = [x, x + 1, x + 1, x], ys = [y, y, y + 1, y + 1];
                        Quad(Enumerable.Range(0, 4).Select(i => Vector3.Transform(new Vector3(liquid.CornerX + xs[i] * WmoLiquid.TileUnit, liquid.CornerY + ys[i] * WmoLiquid.TileUnit, liquid.HeightAt(xs[i], ys[i])), transform)).ToArray(),
                            [3, 3, 3, 3], liquid.BasicType(x, y), true);
                    }
            }
        }
        var list = new List<object>();
        foreach (var (key, surfaces) in buckets)
        {
            string file = $"{key.Col}-{key.Row}.json";
            File.WriteAllText(Path.Combine(output, file), JsonSerializer.Serialize(surfaces.Values));
            list.Add(new { col = key.Col, row = key.Row, file });
        }
        // DEC-112. MSUIClient LiquidRenderer uses these two separate RGB + alpha masks.
        foreach (string name in new[] { "wake", "splash" })
        {
            string path = $@"XTextures\splash\{name}.blp";
            byte[] bytes = mount.ReadFile(path) ?? throw new InvalidDataException("Missing " + path);
            File.WriteAllBytes(Path.Combine(output, name + ".png"),
                TextureDecoding.TryDecodePng(bytes) ?? throw new InvalidDataException("Invalid " + path));
        }
        string[] patterns = [@"XTextures\river\lake_a.{0}.blp", @"XTextures\ocean\ocean_h.{0}.blp", @"XTextures\lava\lava.{0}.blp", @"XTextures\slime\slime.{0}.blp"];
        var textures = new List<object>();
        for (int kind = 0; kind < 4; kind++)
        {
            using var atlas = new SKBitmap(768, 640); using var canvas = new SKCanvas(atlas); canvas.Clear(SKColors.Transparent);
            int frames = 0;
            for (int frame = 1; frame <= 30; frame++)
            {
                if (mount.ReadFile(string.Format(patterns[kind], frame)) is not { } bytes) break;
                using var bitmap = SKBitmap.Decode(TextureDecoding.TryDecodePng(bytes) ?? throw new InvalidDataException("Invalid liquid texture"));
                canvas.DrawBitmap(bitmap, new SKRect(frames % 6 * 128, frames / 6 * 128, (frames % 6 + 1) * 128, (frames / 6 + 1) * 128)); frames++;
            }
            if (frames == 0) throw new InvalidDataException("Missing liquid sequence " + patterns[kind]);
            string file = $"liquid-{kind}.png";
            using var encoded = atlas.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(output, file), encoded.ToArray());
            textures.Add(new { kind, file, frames });
        }
        File.WriteAllText(Path.Combine(output, "index.json"), JsonSerializer.Serialize(new { tiles = list, textures }));
        return (terrain, building);
    }
}
