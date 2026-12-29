using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using Arpg.Formats;
using Arpg.PackBuilder.Packaging;

namespace Fps.PackBuilder;

/// <summary>
/// DEC-105, PRES-01: which parts of a creature are drawn, and when. An M2 batch carries a colour and a transparency track,
/// and the client uses them to swap pieces: the rock elemental holds a second body, the heap it falls into, that is
/// invisible until 0.92 s into its death. The creature compiler bakes geometry and bones but not these tracks, so both
/// bodies were always drawn. This writes the tracks beside the creature pack; CreatureVisual turns them into animation keys.
/// <c>data/vanilla/creature-parts</c>: source model → batch → clip → [seconds, shown] pairs, only for batches that hide.
/// </summary>
public static class CreaturePartsBake
{
    private const float Shown = .5f;

    public static async Task RunAsync(string clientData, string creaturePack, string output, TextWriter log)
    {
        JsonArray assets = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(creaturePack, "manifest.json")))!["assets"]!.AsArray();
        var clips = new SortedDictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        foreach (JsonNode? asset in assets)
        {
            if (asset!["metadata"]?["wowPath"]?.GetValue<string>() is not { } path || asset["metadata"]!["animationIds"] is not JsonArray ids) continue;
            if (!clips.TryGetValue(path, out var set)) clips[path] = set = new();
            foreach (JsonNode? id in ids) set.Add(id!.GetValue<int>());
        }
        using var mount = new MpqMount(Path.GetFullPath(clientData));
        var models = new JsonObject(); var hashes = new StringBuilder();
        foreach ((string path, SortedSet<int> wanted) in clips)
        {
            byte[] data = mount.ReadFile(path) ?? throw new InvalidDataException("Creature model missing: " + path);
            hashes.Append(path.ToLowerInvariant()).Append(':').Append(ContentHash.Sha256Hex(data)).Append('\n');
            M2Model model = M2Reader.Parse(data) ?? throw new InvalidDataException("Invalid creature model: " + path);
            if (Parts(model, data, wanted) is { Count: > 0 } parts) { models[path] = parts; log.WriteLine($"[parts] {path}: {parts.Count} part(s) hide"); }
        }
        string fullOutput = Path.GetFullPath(output), temporary = fullOutput + ".parts-source-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temporary);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(temporary, "parts.json"), new JsonObject { ["schemaVersion"] = 1, ["models"] = models }.ToJsonString(), new UTF8Encoding(false));
            var recipe = new PackRecipe
            {
                SchemaVersion = PackSchema.RecipeVersion, PackVersion = "vanilla-fps-creature-parts-v1",
                Source = new PackSource { Client = "world-of-warcraft", Era = "vanilla", Build = "1.12.1.5875", Fingerprint = ContentHash.AsContentId(ContentHash.Sha256Hex(Encoding.UTF8.GetBytes(hashes.ToString()))) },
                Assets = [new RecipeAsset { Id = "data/vanilla/creature-parts", Kind = "data", Source = "parts.json", MediaType = MediaTypes.Json }],
            };
            await new PackCompiler().BuildAsync(recipe, temporary, fullOutput, true, CancellationToken.None);
        }
        finally { Directory.Delete(temporary, recursive: true); }
        log.WriteLine($"[parts] {clips.Count} creature models read, {models.Count} with hidden parts -> {fullOutput}");
    }

    private static JsonObject Parts(M2Model model, byte[] d, SortedSet<int> wanted)
    {
        uint U32(int o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o));
        // Vanilla track: interpolation, global sequence, then count/offset pairs for ranges, times and values.
        (short global, uint[] times, float[] values, bool step) Track(int o)
        {
            int times = (int)U32(o + 12), values = (int)U32(o + 20);
            return (BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan(o + 2)),
                Enumerable.Range(0, times).Select(i => U32((int)U32(o + 16) + i * 4)).ToArray(),
                Enumerable.Range(0, values).Select(i => BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan((int)U32(o + 24) + i * 2)) / 32767f).ToArray(),
                BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o)) == 0);
        }
        static float At((short global, uint[] times, float[] values, bool step) t, double ms)
        {
            if (t.values.Length == 0 || t.global >= 0) return 1; // A looping glow is a look, not a missing part.
            int i = 0;
            while (i + 1 < t.times.Length && t.times[i + 1] <= ms) i++;
            float a = t.values[Math.Min(i, t.values.Length - 1)];
            if (t.step || i + 1 >= t.values.Length || ms <= t.times[i]) return a;
            return a + (t.values[i + 1] - a) * (float)((ms - t.times[i]) / Math.Max(1.0, t.times[i + 1] - t.times[i]));
        }
        var result = new JsonObject();
        for (int k = 0; k < model.Batches.Count; k++)
        {
            M2Batch batch = model.Batches[k];
            var tracks = new List<(short, uint[] times, float[], bool)>();
            if (batch.ColorIndex >= 0 && batch.ColorIndex < U32(0x54)) tracks.Add(Track((int)U32(0x58) + batch.ColorIndex * 56 + 28));
            if (batch.TextureWeightIndex < model.TransparencyLookup.Count && model.TransparencyLookup[batch.TextureWeightIndex] is var w && w >= 0 && w < U32(0x64)) tracks.Add(Track((int)U32(0x68) + w * 28));
            if (tracks.Count == 0) continue;
            var clips = new JsonObject(); bool hides = false;
            foreach (int id in wanted)
            {
                if (model.Sequences.FirstOrDefault(s => s.AnimationId == id) is not { } clip) continue;
                // Visibility can only turn at a key or on the ramp between two, and the ramps are 20 ms: whole frames find it.
                var turns = new JsonArray(); bool? last = null;
                for (double ms = clip.StartTimestamp; ms <= clip.EndTimestamp; ms += 1000.0 / 60)
                {
                    bool shown = tracks.Aggregate(1f, (v, t) => v * At(t, ms)) >= Shown;
                    if (shown == last) continue;
                    turns.Add(new JsonArray(Math.Round((ms - clip.StartTimestamp) / 1000, 3), shown)); last = shown; hides |= !shown;
                }
                clips[SkinnedGlbWriter.AnimationName(id)] = turns;
            }
            if (hides) result[k.ToString()] = clips;
        }
        return result;
    }
}
