// Borrowed from SuperUI-ARPG: godot/scripts/World/VanillaWorldMaterials.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
using System.Text.Json;
using Arpg.Core;
namespace Arpg.Client.World;

public static class VanillaWorldMaterials
{
    private static bool _initialized;
    /// <summary>How far above 1.0 an unlit batch is written, for the glow pass (FPS DEC-047). 0 disables.</summary>
    public static float EmissiveBoost { get; set; } = 0.8f;
    private static ImageTexture? _emptyCutFloor;
    private static readonly Dictionary<string, Shader> Shaders = new();
    public static void Initialize()
    {
        if (_initialized) return; _initialized = true;
        foreach (string name in new[] { "wow_ambient", "wow_diffuse", "wow_sun", "wow_fog" })
            RenderingServer.GlobalShaderParameterAdd(name, RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(.5f,.5f,.5f));
        RenderingServer.GlobalShaderParameterAdd("wow_baked",RenderingServer.GlobalShaderParameterType.Float,1f); // FPS fork (DEC-109): indoor light under the storm
        RenderingServer.GlobalShaderParameterAdd("wow_stream_time",RenderingServer.GlobalShaderParameterType.Float,0f);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_feet",RenderingServer.GlobalShaderParameterType.Vec4,new Vector4(0,0,0,-1));
        RenderingServer.GlobalShaderParameterAdd("wow_cut_floor",RenderingServer.GlobalShaderParameterType.Vec4,new Vector4(0,1,0,0));
        using(var empty=Image.CreateEmpty(1,1,false,Image.Format.Rgbaf))_emptyCutFloor=ImageTexture.CreateFromImage(empty);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_floor_map",RenderingServer.GlobalShaderParameterType.Sampler2D,_emptyCutFloor);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_reveal_map",RenderingServer.GlobalShaderParameterType.Sampler2D,_emptyCutFloor);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_floor_grid",RenderingServer.GlobalShaderParameterType.Vec4,Vector4.Zero);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_view",RenderingServer.GlobalShaderParameterType.Vec4,Vector4.Zero);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_camera",RenderingServer.GlobalShaderParameterType.Vec3,Vector3.Zero);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_height",RenderingServer.GlobalShaderParameterType.Float,1.9f);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_to_local",RenderingServer.GlobalShaderParameterType.Transform,Transform3D.Identity);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_min",RenderingServer.GlobalShaderParameterType.Vec3,Vector3.Zero);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_max",RenderingServer.GlobalShaderParameterType.Vec3,Vector3.Zero);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_debug",RenderingServer.GlobalShaderParameterType.Bool,false);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_bypass",RenderingServer.GlobalShaderParameterType.Bool,false);
        RenderingServer.GlobalShaderParameterAdd("wow_cut_style",RenderingServer.GlobalShaderParameterType.Int,6);
        RenderingServer.GlobalShaderParameterAdd("wow_fog_start", RenderingServer.GlobalShaderParameterType.Float, 350f);
        RenderingServer.GlobalShaderParameterAdd("wow_fog_end", RenderingServer.GlobalShaderParameterType.Float, 777f);
    }
    public static void Apply(Node root)
    {
        Initialize();
        foreach (var mesh in PackGltf.FindNodes<MeshInstance3D>(root))
        {
            if (mesh.Mesh is null) continue;
            bool bridge=false;
            for(Node? owner=mesh;owner is not null;owner=owner.GetParent())
                if(owner.HasMeta("source_asset")&&owner.GetMeta("source_asset").AsString().Contains("bridge",StringComparison.OrdinalIgnoreCase)){bridge=true;break;}
            // These shaders resolve vanilla lighting themselves and never sample
            // Godot's shadow map. Rendering them into that map only adds draws.
            mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                if (mesh.GetActiveMaterial(i) is not StandardMaterial3D source) continue;
                // Preserve source additive effects; the post pass blooms them too.
                int blend=source.HasMeta("wow_blend_mode")?source.GetMeta("wow_blend_mode").AsInt32():M2MaterialRules.BlendMode(source.ResourceName,mesh.Mesh.ResourceName)??(source.BlendMode==BaseMaterial3D.BlendModeEnum.Add?4:source.BlendMode==BaseMaterial3D.BlendModeEnum.Mul?5:source.Transparency==BaseMaterial3D.TransparencyEnum.Alpha?2:0);
                var flagMatch=System.Text.RegularExpressions.Regex.Match(source.ResourceName,@"_f(\d+)");int flags=flagMatch.Success?int.Parse(flagMatch.Groups[1].Value):0;
                bool additive=blend is 3 or 4;bool multiply=blend is 5 or 6;
                bool alpha = additive || multiply || source.Transparency == BaseMaterial3D.TransparencyEnum.Alpha;
                bool cutout = source.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor;
                string mode = (source.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? "cull_disabled" : "cull_back") + (alpha||(flags&16)!=0 ? ", depth_draw_never" : ", depth_draw_opaque");
                if(additive)mode+=", blend_add";else if(multiply)mode+=", blend_mul";
                string key = mode + alpha + cutout + blend;
                Shader shader;lock(Shaders){if (!Shaders.TryGetValue(key, out shader!))
                {
                    shader = new Shader { Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled, " + mode + ";\n" +
                        Godot.FileAccess.GetFileAsString("res://shaders/vanilla_model.gdshaderinc") +
                        (cutout ? "if (texel.a < cutoff) discard;\n" : "") + (alpha ? (blend is 3 or 5 or 6?"ALPHA = 1.0;\n":"ALPHA = texel.a;\n") : "") + "}\n" };
                    Shaders[key] = shader;
                }}
                var material = new ShaderMaterial { Shader = shader, ResourceName = source.ResourceName };
                material.SetShaderParameter("world_object",root is RegionScene);
                material.SetShaderParameter("section_bridge",bridge);
                if (source.AlbedoTexture is not null) material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
                material.SetShaderParameter("tint", source.AlbedoColor);
                material.SetShaderParameter("use_vertex_color", source.VertexColorUseAsAlbedo);
                var batch=System.Text.RegularExpressions.Regex.Match(source.ResourceName+" "+mesh.Mesh.ResourceName,@"_wt([123])");material.SetShaderParameter("wmo_batch",batch.Success?int.Parse(batch.Groups[1].Value):0);
                material.SetShaderParameter("fog_policy",M2FogRules.Policy(blend));material.SetShaderParameter("unfogged",(flags&2)!=0);
                material.SetShaderParameter("modulate2x",blend==6);
                material.SetShaderParameter("unlit", source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded);
                // FPS (DEC-047): unlit opaque batches are the art's light sources (lamp crystals, flames); let the glow pass see them.
                material.SetShaderParameter("emissive_boost", source.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded && !additive && !multiply ? EmissiveBoost : 0f);
                material.SetShaderParameter("cutoff", source.AlphaScissorThreshold);
                mesh.SetSurfaceOverrideMaterial(i, material);
            }
        }
    }
}
