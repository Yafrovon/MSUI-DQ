// Borrowed from SuperUI-ARPG: godot/scripts/World/RegionPack.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using System.Text.Json.Nodes;
using Godot;

namespace Arpg.Client.World;

/// <summary>
/// A validated PackBuilder output opened for reading by asset id. The whole
/// manifest is hash-verified once through <see cref="PackValidator"/>; after
/// that, assets resolve to their content-addressed object files.
/// </summary>
public sealed class RegionPack
{
    private readonly Dictionary<string, PackAsset> _byId;

    public string Root { get; }

    /// <summary>
    /// Where <c>objects/sha256/...</c> resolves: the pack root for a standalone
    /// pack, the world root for a tile sharing a consolidated object store.
    /// </summary>
    public string ObjectRoot { get; }

    public PackManifest Manifest { get; }

    private RegionPack(string root, string objectRoot, PackManifest manifest)
    {
        Root = root;
        ObjectRoot = objectRoot;
        Manifest = manifest;
        _byId = manifest.Assets.ToDictionary(asset => asset.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Open a pack for reading. <paramref name="objectRoot"/> points at a shared
    /// object store when this pack is a consolidated world tile.
    ///
    /// <paramref name="verifyHashes"/> re-hashes every object, which the bake
    /// already did. Streaming leaves it off: re-hashing ~20 MB per tile on every
    /// load is a cost the phone budget will not carry, and structure, path and
    /// size are still checked either way.
    /// </summary>
    public static RegionPack? Open(
        string packRoot,
        out string? error,
        string? objectRoot = null,
        bool verifyHashes = true)
    {
        PackValidationResult result = PackValidator.Validate(
            packRoot,
            assetId: null,
            verifyHashes: verifyHashes,
            requireModel: false,
            objectRoot: objectRoot);
        if (result.Errors.Count > 0 || result.Manifest is null)
        {
            error = result.Errors.Count > 0 ? string.Join("\n", result.Errors) : "The pack manifest could not be read.";
            return null;
        }
        error = null;
        return new RegionPack(result.PackRoot, result.ObjectRoot ?? result.PackRoot, result.Manifest);
    }

    public bool Has(string assetId) => _byId.ContainsKey(assetId);

    public PackAsset? Find(string assetId) => _byId.GetValueOrDefault(assetId);

    public IEnumerable<PackAsset> AssetsWithRole(string role) =>
        Manifest.Assets.Where(asset => asset.Metadata?["role"]?.GetValue<string>() == role);

    public string PathOf(string assetId)
    {
        PackAsset asset = Find(assetId)
            ?? throw new InvalidDataException($"Pack asset '{assetId}' is not in the manifest.");
        return System.IO.Path.GetFullPath(System.IO.Path.Combine(ObjectRoot, asset.ObjectPath.Replace('/', System.IO.Path.DirectorySeparatorChar)));
    }

    public byte[] ReadBytes(string assetId) => File.ReadAllBytes(PathOf(assetId));

    public JsonObject ReadJson(string assetId)
    {
        JsonNode? node = JsonNode.Parse(File.ReadAllText(PathOf(assetId)));
        return node as JsonObject ?? throw new InvalidDataException($"Pack asset '{assetId}' is not a JSON object.");
    }

    /// <summary>
    /// Compressed variants this hardware can actually sample, best first.
    ///
    /// **Only formats the GPU supports.** Handing Godot an ETC2 image on a
    /// desktop GPU does not fail - it silently decompresses to RGBA8, which
    /// costs the full uncompressed VRAM *and* loses quality to a round trip
    /// through a lossy format. That is strictly worse than just loading the
    /// PNG, so an unsupported variant must be ignored, not merely tolerated.
    /// Observed on an NVIDIA RTX A2000: "Image format ETC2_RGBA8 not supported
    /// by hardware, converting to RGBA8."
    ///
    /// The variant store is therefore an overlay for the platforms that want
    /// it, and desktop simply keeps using the canonical PNG.
    /// </summary>
    private static readonly Lazy<string[]> VariantModes = new(() =>
    {
        var modes = new List<string>();
        if (OS.HasFeature("astc")) modes.Add("astc");
        if (OS.HasFeature("etc2")) modes.Add("etc2");
        if (modes.Count == 0) GD.Print("[pack] no GPU-compressed texture format supported; using PNG");
        else GD.Print($"[pack] compressed texture formats available: {string.Join(", ", modes)}");
        return modes.ToArray();
    });

    /// <summary>
    /// A compressed variant for an asset, or null. Costs one File.Exists per
    /// distinct texture, and textures are cached by the caller.
    /// </summary>
    private string? FindVariant(string assetId)
    {
        PackAsset? asset = Find(assetId);
        if (asset is null || asset.Sha256.Length != 64) return null;
        foreach (string mode in VariantModes.Value)
        {
            string candidate = System.IO.Path.Combine(ObjectRoot, "textures", mode, asset.Sha256 + ".atex");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>
    /// Read an .atex container written by the bake-time transcoder: magic,
    /// format, dimensions, mip flag, then raw compressed blocks that go straight
    /// into an Image with no decode step.
    /// </summary>
    private static ImageTexture? TryLoadVariant(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            if (reader.ReadByte() != (byte)'A' || reader.ReadByte() != (byte)'T'
                || reader.ReadByte() != (byte)'X' || reader.ReadByte() != (byte)'1') return null;

            var format = (Image.Format)reader.ReadInt32();
            int width = reader.ReadInt32();
            int height = reader.ReadInt32();
            bool mipmaps = reader.ReadBoolean();
            int length = reader.ReadInt32();
            if (width <= 0 || height <= 0 || length <= 0) return null;

            byte[] payload = reader.ReadBytes(length);
            if (payload.Length != length) return null;

            Image image = Image.CreateFromData(width, height, mipmaps, format, payload);
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception ex) when (ex is IOException or EndOfStreamException or ArgumentException)
        {
            GD.PrintErr($"[pack] unusable texture variant {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Load a texture asset, preferring a bake-time GPU-compressed variant when
    /// one exists and falling back to the canonical PNG.
    ///
    /// The variant costs the same on disk but a quarter to an eighth as much in
    /// VRAM, which is the constraint that actually decides how many tiles a
    /// phone can hold resident.
    /// </summary>
    public ImageTexture LoadTexture(string assetId, bool mipmaps = true)
        => AssetCache.Texture(ObjectRoot+"/"+Find(assetId)?.Sha256+"/"+mipmaps,()=>LoadTextureUncached(assetId,mipmaps));
    private ImageTexture LoadTextureUncached(string assetId,bool mipmaps)
    {
        if (FindVariant(assetId) is { } variantPath && TryLoadVariant(variantPath) is { } variant)
        {
            VariantHits++;
            return variant;
        }

        if (mipmaps && Decoded.TryRemove(PathOf(assetId), out Image? ready)) { PngLoads++; using (ready) return ImageTexture.CreateFromImage(ready); }
        var image = new Image();
        Error error = image.LoadPngFromBuffer(ReadBytes(assetId));
        if (error != Error.Ok)
            throw new InvalidDataException($"Pack asset '{assetId}' is not a readable PNG ({error}).");
        if (mipmaps && !image.HasMipmaps()) image.GenerateMipmaps();
        PngLoads++;
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>FPS fork: pictures decoded on worker threads ahead of a zone load. An Image is plain memory; the texture is still made
    /// on the caller's thread.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Image> Decoded = new();
    public static void Decode(IEnumerable<RegionPack> packs)
    {
        var files = packs.SelectMany(p => p.Manifest.Assets.Where(a => a.Kind == "texture" && !a.Id.Contains("/alpha", StringComparison.Ordinal)).Select(a => p.PathOf(a.Id))).Distinct().ToArray();
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, System.Environment.ProcessorCount / 2) }, file =>
        {
            var image = new Image();
            if (image.LoadPngFromBuffer(File.ReadAllBytes(file)) != Error.Ok) { image.Dispose(); return; }
            if (!image.HasMipmaps()) image.GenerateMipmaps();
            Decoded[file] = image;
        });
    }
    public static void DropDecoded() { foreach (var image in Decoded.Values) image.Dispose(); Decoded.Clear(); }

    /// <summary>Textures served from a compressed variant, for diagnostics.</summary>
    public int VariantHits { get; private set; }

    /// <summary>Textures that fell back to the canonical PNG.</summary>
    public int PngLoads { get; private set; }
}

/// <summary>Runtime GLB import with the fixes a WoW-derived model needs in Godot.</summary>
public static class PackGltf
{
    public static Node3D LoadScene(string glbPath, string baseDirectory,bool cache=true)
        => cache?PackGltfCache.Load(glbPath,baseDirectory,()=>ImportScene(glbPath,baseDirectory)):ImportScene(glbPath,baseDirectory);
    private static Node3D ImportScene(string glbPath,string baseDirectory)
    {
        var document = new GltfDocument();
        var state = new GltfState();
        Error error = document.AppendFromFile(glbPath, state, 0, baseDirectory);
        if (error != Error.Ok)
            throw new InvalidDataException($"GLB import failed ({error}): {glbPath}");
        // Older packs named unfilled cape materials "unbound_transparent".
        // Recover their source slot from GLB extras before binding owned gear.
        using(var input=File.OpenRead(glbPath))
        using(var reader=new BinaryReader(input))
        {
            input.Position=12;int count=reader.ReadInt32();reader.ReadInt32();
            using var json=System.Text.Json.JsonDocument.Parse(reader.ReadBytes(count));
            if(json.RootElement.TryGetProperty("materials",out var entries))
            {
                var materials=state.GetMaterials();int index=0;
                foreach(var entry in entries.EnumerateArray())
                {
                    var material=materials[index++];
                    // DEC-072: Godot optimizes alpha away when an external pack texture is not
                    // bound yet. Recover M2 blend metadata before that texture is bound later.
                    if(material is StandardMaterial3D standard&&entry.TryGetProperty("extras",out var batchExtras)&&batchExtras.TryGetProperty("wowBlendMode",out var sourceBlend))
                    {
                        int blend=sourceBlend.GetInt32();material.SetMeta("wow_blend_mode",blend);
                        standard.BlendMode=blend is 3 or 4?BaseMaterial3D.BlendModeEnum.Add:blend is 5 or 6?BaseMaterial3D.BlendModeEnum.Mul:BaseMaterial3D.BlendModeEnum.Mix;
                        standard.Transparency=blend==0?BaseMaterial3D.TransparencyEnum.Disabled:blend==1?BaseMaterial3D.TransparencyEnum.AlphaScissor:BaseMaterial3D.TransparencyEnum.Alpha;
                        if(blend==1)standard.AlphaScissorThreshold=.5f;
                    }
                    // A bald NPC with a beard or a topknot has no hair texture in the pack and the compiler paints the miss magenta.
                    // Dark hair until the compiler binds one. Reported in docs/HANDOFF.md; the reader itself is upstream.
                    if(material is StandardMaterial3D hair&&entry.TryGetProperty("name",out var missing)&&missing.GetString()?.StartsWith("unbound_missing__")==true)
                    {hair.AlbedoColor=new Color(.055f,.045f,.04f);hair.Roughness=.9f;}
                    if(entry.TryGetProperty("name",out var name)&&name.GetString() is {} label&&label.StartsWith("unbound_transparent__")&&entry.TryGetProperty("extras",out var extras)&&extras.TryGetProperty("wowTextureIndex",out var slot))
                    {material.ResourceName="mat_"+slot.GetInt32()+label[label.IndexOf("__",StringComparison.Ordinal)..];material.SetMeta("client_unbound",true);if(material is StandardMaterial3D cape){cape.Transparency=BaseMaterial3D.TransparencyEnum.AlphaScissor;cape.AlphaScissorThreshold=.5f;}} // no cloak worn: the slot stays unseen, not opaque black.
                }
            }
        }
        Node? generated = document.GenerateScene(state);
        if (generated is not Node3D scene)
            throw new InvalidDataException($"GLB produced no 3D scene: {glbPath}");
        EnsureMipmaps(scene);
        return scene;
    }

    /// <summary>
    /// Runtime-imported textures arrive without mipmaps and with nearest
    /// filtering on some paths; WoW textures tile at distance and shimmer
    /// badly without them.
    /// </summary>
    public static void EnsureMipmaps(Node root)
    {
        var seen = new HashSet<ulong>();
        foreach (MeshInstance3D meshInstance in FindNodes<MeshInstance3D>(root))
        {
            if (meshInstance.Mesh is null) continue;
            int surfaces = meshInstance.Mesh.GetSurfaceCount();
            for (int i = 0; i < surfaces; i++)
            {
                if (meshInstance.Mesh.SurfaceGetMaterial(i) is not StandardMaterial3D material) continue;
                if (!seen.Add(material.GetInstanceId())) continue;
                if (!material.HasMeta("client_unbound") && Arpg.Core.M2MaterialRules.BlendMode(material.ResourceName,meshInstance.Mesh.ResourceName) is {} blend)
                {
                    // Same M2 equations as MSUIClient AttachedItemRenderer.ApplyBlendMode.
                    // glTF alphaMode cannot represent the additive shine pass on a blade.
                    material.BlendMode=blend is 3 or 4?BaseMaterial3D.BlendModeEnum.Add:blend is 5 or 6?BaseMaterial3D.BlendModeEnum.Mul:BaseMaterial3D.BlendModeEnum.Mix;
                    material.Transparency=blend==0?BaseMaterial3D.TransparencyEnum.Disabled:blend==1?BaseMaterial3D.TransparencyEnum.AlphaScissor:BaseMaterial3D.TransparencyEnum.Alpha;
                    if(blend==1)material.AlphaScissorThreshold=.5f;
                    // Modulate2x is applied after fogging in VanillaWorldMaterials.
                }
                material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
                if (material.AlbedoTexture is ImageTexture texture)
                {
                    Image? image = texture.GetImage();
                    if (image is not null && !image.HasMipmaps())
                    {
                        image.GenerateMipmaps();
                        material.AlbedoTexture = ImageTexture.CreateFromImage(image);
                    }
                }
            }
        }
    }

    public static IEnumerable<T> FindNodes<T>(Node root) where T : Node
    {
        if (root is T match) yield return match;
        foreach (Node child in root.GetChildren())
        {
            foreach (T descendant in FindNodes<T>(child)) yield return descendant;
        }
    }
}
