// Borrowed from SuperUI-ARPG: godot/scripts/World/TerrainMeshes.cs (FPS-LAW PIPE-02), its ground path only.
using System.Buffers.Binary;
using System.Text.Json;
using Godot;

namespace Arpg.Client.World;

/// <summary>
/// The land writer emits one untransformed triangle mesh per chunk. Supply the four attributes used by the terrain shader
/// directly: skipping the glTF scene, animation, tangent and PBR import is safe only for this exact layout, and takes a tile
/// from about 750 ms to a tenth of that. Returns null when the file is laid out in any other way (the caller imports it normally).
/// </summary>
internal static class TerrainMeshes
{
    private readonly record struct Attribute(int At, int Step, int Count);
    internal sealed record Chunk(ArrayMesh Mesh, string Material, Vector3[] Faces);

    internal static List<Chunk>? Read(string path, IReadOnlySet<string> splats)
    {
        var bytes = File.ReadAllBytes(path);
        int I(int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
        float F(int at) => BitConverter.Int32BitsToSingle(I(at));
        if (bytes.Length < 28 || I(0) != 0x46546c67 || I(4) != 2 || I(16) != 0x4e4f534a) return null;
        int header = I(12);
        if (header < 0 || header > bytes.Length - 28 || I(24 + header) != 0x004e4942) return null;
        int bin = header + 28;
        using var document = JsonDocument.Parse(bytes.AsMemory(20, header));
        var g = document.RootElement;
        if (!g.TryGetProperty("scenes", out var scenes) || scenes.GetArrayLength() != 1 || g.TryGetProperty("animations", out _) || g.TryGetProperty("extensionsRequired", out _)) return null;
        var nodes = g.GetProperty("nodes").EnumerateArray().ToArray();
        var meshes = g.GetProperty("meshes").EnumerateArray().ToArray();
        var materials = g.GetProperty("materials").EnumerateArray().ToArray();
        var accessors = g.GetProperty("accessors").EnumerateArray().ToArray();
        var views = g.GetProperty("bufferViews").EnumerateArray().ToArray();
        static int Optional(JsonElement o, string key, int fallback = 0) => o.TryGetProperty(key, out var value) ? value.GetInt32() : fallback;
        bool Attr(int index, string type, int format, int width, out Attribute result)
        {
            result = default;
            if ((uint)index >= accessors.Length) return false;
            var a = accessors[index];
            if (a.GetProperty("type").GetString() != type || Optional(a, "componentType") != format || a.TryGetProperty("sparse", out _) || !a.TryGetProperty("bufferView", out var view)) return false;
            var v = views[view.GetInt32()];
            int step = Optional(v, "byteStride", width), n = Optional(a, "count"), offset = Optional(a, "byteOffset");
            long end = offset + (n - 1L) * step + width, at = bin + (long)Optional(v, "byteOffset");
            if (n <= 0 || offset < 0 || step < width || Optional(v, "buffer") != 0 || end > Optional(v, "byteLength") || at + end > bytes.Length) return false;
            result = new((int)at + offset, step, n);
            return true;
        }
        var chunks = new List<Chunk>();
        foreach (var id in scenes[0].GetProperty("nodes").EnumerateArray())
        {
            var node = nodes[id.GetInt32()];
            if (node.EnumerateObject().Any(k => k.Name != "mesh")) return null;
            var mesh = meshes[node.GetProperty("mesh").GetInt32()];
            var list = mesh.GetProperty("primitives");
            if (list.GetArrayLength() != 1) return null;
            var primitive = list[0];
            if (Optional(primitive, "mode", 4) != 4 || !primitive.TryGetProperty("material", out var mat)) return null;
            string? name = materials[mat.GetInt32()].GetProperty("name").GetString();
            if (name is null || !splats.Contains(name)) return null;
            var attrs = primitive.GetProperty("attributes");
            if (attrs.EnumerateObject().Count() != 4
                || !Attr(Optional(attrs, "POSITION", -1), "VEC3", 5126, 12, out var pos) || !Attr(Optional(attrs, "NORMAL", -1), "VEC3", 5126, 12, out var normal)
                || !Attr(Optional(attrs, "TEXCOORD_0", -1), "VEC2", 5126, 8, out var uv) || !Attr(Optional(attrs, "TEXCOORD_1", -1), "VEC2", 5126, 8, out var uv2)
                || !Attr(Optional(primitive, "indices", -1), "SCALAR", 5123, 2, out var faces)
                || faces.Count % 3 != 0 || pos.Count != normal.Count || pos.Count != uv.Count || pos.Count != uv2.Count) return null;
            var v = new Vector3[pos.Count]; var normals = new Vector3[pos.Count]; var tiles = new Vector2[pos.Count]; var atlas = new Vector2[pos.Count];
            for (int i = 0; i < v.Length; i++)
            {
                int p = pos.At + i * pos.Step, n = normal.At + i * normal.Step, t = uv.At + i * uv.Step, b = uv2.At + i * uv2.Step;
                v[i] = new(F(p), F(p + 4), F(p + 8));
                normals[i] = new Vector3(F(n), F(n + 4), F(n + 8)).Normalized();
                tiles[i] = new(F(t), F(t + 4)); atlas[i] = new(F(b), F(b + 4));
            }
            var indices = new int[faces.Count];
            for (int j = 0; j < indices.Length; j++)
            {
                int index = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(faces.At + j * faces.Step));
                if (index >= v.Length) return null;
                indices[j / 3 * 3 + (2 - j % 3)] = index; // glTF is counterclockwise, the engine uses clockwise fronts.
            }
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.TexUV] = tiles; arrays[(int)Mesh.ArrayType.TexUV2] = atlas; arrays[(int)Mesh.ArrayType.Index] = indices;
            var surface = new ArrayMesh { ResourceName = mesh.GetProperty("name").GetString()! };
            surface.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            chunks.Add(new(surface, name, indices.Select(i => v[i]).ToArray()));
        }
        return chunks;
    }
}
