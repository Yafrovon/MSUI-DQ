// Borrowed from SuperUI-ARPG: godot/scripts/ClassicGlueScene.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
// Local edits: reads the content-addressed UI pack, shares SpellSourceMotion (the FPS copy with corrected billboards), loads at once,
// and adds particles in gamma space, as the client does; in linear light the soft wisps of the statues' eyes turned into solid shapes.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Arpg.Client.World;
using Godot;

namespace Arpg.Client;

/// <summary>Vanilla glue scene using MSUIClient's diagonal camera, authored rig and material combine.</summary>
public partial class ClassicGlueScene : SubViewportContainer
{
    public const string Model = "models/vanilla/ui/login", Data = "data/vanilla/ui/login";
    public RegionPack Pack { get; init; } = null!;
    public int EmitterCount { get; private set; }
    public static bool Available(RegionPack pack) => pack.Has(Model) && pack.Has(Data);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Stretch = true;
        ProcessMode = ProcessModeEnum.Always;
        var viewport = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(viewport);
        var scene = PackGltf.LoadScene(Pack.PathOf(Model), Pack.Root);
        viewport.AddChild(scene);
        JsonObject settings = Pack.ReadJson(Data);
        Vector3 eye = SpellSourceMotion.Vec(settings["position"]);
        float diagonal = settings["fieldOfViewRadians"]!.GetValue<float>();
        var camera = new Camera3D { Current = true, Position = eye, KeepAspect = Camera3D.KeepAspectEnum.Height,
            Near = settings["nearClip"]!.GetValue<float>(), Far = settings["farClip"]!.GetValue<float>(), PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        viewport.AddChild(camera); camera.LookAt(SpellSourceMotion.Vec(settings["target"]), Vector3.Up);
        viewport.AddChild(new WorldEnvironment { Environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.02f, .014f, .012f),
            AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, TonemapMode = Godot.Environment.ToneMapper.Linear } });
        JsonObject rig = settings["rig"]!.AsObject();
        var motion = new SpellSourceMotion { PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off };
        viewport.AddChild(motion); motion.Initialize(rig, 1);
        BindMaterials(scene, motion, rig, eye);
        void Frame() { float ratio = Math.Max(.5f, Size.X / Math.Max(1, Size.Y)); camera.Fov = Math.Clamp(Mathf.RadToDeg(diagonal / MathF.Sqrt(1 + ratio * ratio)), 1, 179); }
        Resized += Frame; Frame();
        foreach (AnimationPlayer player in PackGltf.FindNodes<AnimationPlayer>(scene))
        {
            string? idle = player.GetAnimationList().FirstOrDefault(x => x.EndsWith("Stand", StringComparison.Ordinal));
            if (idle is not null) { player.GetAnimation(idle).LoopMode = Animation.LoopModeEnum.Linear; player.Play(idle); }
        }
        AddParticles(motion, rig);
        GD.Print($"[title] glue scene vertical={camera.Fov:F2}, lights={rig["lights"]!.AsArray().Count}, emitters={EmitterCount}");
    }

    private static void BindMaterials(Node scene, SpellSourceMotion motion, JsonObject rig, Vector3 eye)
    {
        string shaderSource = GD.Load<Shader>("res://shaders/classic_login.gdshader").Code;
        var shaders = new Dictionary<string, Shader>();
        var lights = rig["lights"]!.AsArray();
        int[] types = new int[4]; Vector3[] positions = new Vector3[4], colors = new Vector3[4];
        for (int i = 0; i < lights.Count; i++) { types[i] = lights[i]!["type"]!.GetValue<int>(); positions[i] = SpellSourceMotion.Vec(lights[i]!["position"]); colors[i] = SpellSourceMotion.Vec(lights[i]!["color"]); }
        foreach (var mesh in PackGltf.FindNodes<MeshInstance3D>(scene))
        for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
        {
            if (mesh.GetActiveMaterial(surface) is not StandardMaterial3D original) continue;
            Match batch = Regex.Match(original.ResourceName, @"__b(\d+)");
            if (!batch.Success) throw new InvalidDataException("Login mesh lost its source batch identity.");
            JsonNode tracks = rig["materials"]![int.Parse(batch.Groups[1].Value).ToString()]!;
            int blend = tracks["blendMode"]!.GetValue<int>(); bool add = blend is 3 or 4, transparent = blend >= 2;
            string mode = "unshaded, fog_disabled, " + (tracks["twoSided"]!.GetValue<bool>() ? "cull_disabled" : "cull_back") + ", "
                + (transparent ? "depth_draw_never, " + (add ? "blend_add" : "blend_mix") : "depth_draw_opaque");
            if (!shaders.TryGetValue(mode, out Shader? shader))
            {
                shader = new Shader { Code = shaderSource.Replace("unshaded, fog_disabled, cull_back, depth_draw_opaque", mode)
                    .Replace("// ALPHA_OUTPUT", transparent ? "ALPHA = texel.a * material_color.a;" : "") };
                shaders.Add(mode, shader);
            }
            var material = new ShaderMaterial { Shader = shader, RenderPriority = transparent ? Math.Clamp(int.Parse(batch.Groups[1].Value), 0, 127) : 0 };
            material.SetShaderParameter("albedo_tex", original.AlbedoTexture);
            material.SetShaderParameter("scene_fog", true); material.SetShaderParameter("eye", eye); material.SetShaderParameter("ambient", SpellSourceMotion.Vec(rig["ambient"]));
            material.SetShaderParameter("light_count", lights.Count); material.SetShaderParameter("light_types", types);
            material.SetShaderParameter("light_positions", positions); material.SetShaderParameter("light_colors", colors);
            material.SetShaderParameter("emissive", add || tracks["unlit"]!.GetValue<bool>());
            material.SetShaderParameter("additive", add); material.SetShaderParameter("alpha_cutoff", blend == 1 ? .5f : 0f);
            mesh.SetSurfaceOverrideMaterial(surface, material);
            var rgb = SpellCurve.Read(tracks, "rgb"); var alpha = SpellCurve.Read(tracks, "alpha"); var translate = SpellCurve.Read(tracks, "translate");
            void Update(double time) {
                material.SetShaderParameter("material_color", new Vector4(rgb?.At(time) ?? 1, rgb?.At(time, 1) ?? 1, rgb?.At(time, 2) ?? 1, alpha?.At(time) ?? 1));
                material.SetShaderParameter("uv_offset", translate is null ? Vector2.Zero : new Vector2(translate.At(time), translate.At(time, 1)));
            }
            Update(0); motion.Step(Update);
        }
    }

    private static Shader? _gammaAdd;
    private static Shader GammaAdd => _gammaAdd ??= new Shader { Code = """
        shader_type spatial;
        render_mode unshaded, fog_disabled, cull_disabled, depth_draw_never, blend_add;
        uniform sampler2D albedo_tex : filter_linear_mipmap, repeat_disable;
        uniform vec2 atlas = vec2(1.0);
        void vertex() {
            vec3 scale = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * scale.x, INV_VIEW_MATRIX[1] * scale.y, INV_VIEW_MATRIX[2] * scale.z, MODEL_MATRIX[3]);
            float frame = mod(floor(INSTANCE_CUSTOM.z * atlas.x * atlas.y), atlas.x * atlas.y);
            UV = (UV + vec2(mod(frame, atlas.x), floor(frame / atlas.x))) / atlas;
        }
        void fragment() {
            vec4 texel = texture(albedo_tex, UV) * COLOR;
            vec3 rgb = texel.rgb * texel.a;
            ALBEDO = mix(rgb / 12.92, pow((rgb + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), rgb));
            ALPHA = 1.0;
        }
        """ };

    private void AddParticles(SpellSourceMotion motion, JsonObject rig)
    {
        foreach (JsonObject emitter in rig["emitters"]!.AsArray().Cast<JsonObject>())
        {
            float Read(string key) => emitter[key]!.GetValue<float>();
            var sprite = new StandardMaterial3D { AlbedoTexture = Pack.LoadTexture(emitter["texture"]!.GetValue<string>()),
                ParticlesAnimHFrames = Math.Max(1, emitter["columns"]!.GetValue<int>()), ParticlesAnimVFrames = Math.Max(1, emitter["rows"]!.GetValue<int>()) };
            float lifetime = Math.Clamp(Read("lifespan"), .08f, 60);
            float rate = emitter["animation"]?["tracks"]?["rate"]?["values"]?.AsArray().Max(x => x![0]!.GetValue<float>()) ?? Read("rate");
            var cpu = new CpuParticles3D { Name = "LoginSourceEmitter", Mesh = new QuadMesh { Size = Vector2.One * Read("scale") * 2, Material = sprite },
                Amount = Math.Clamp((int)Math.Ceiling(rate * lifetime), 1, 256), Lifetime = lifetime, OneShot = false,
                LocalCoords = true, FixedFps = 60, FractDelta = true, Preprocess = Math.Min(lifetime, 4),
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, DrawOrder = CpuParticles3D.DrawOrderEnum.ViewDepth };
            motion.Mount(cpu, emitter["animation"]!["bone"]!.GetValue<int>(), SpellSourceMotion.Vec(emitter["position"]));
            motion.BindParticles(cpu, emitter, null, "aura", 1, continuous: true);
            if (emitter["blendMode"]!.GetValue<int>() is 3 or 4 && cpu.Mesh is QuadMesh { Material: ShaderMaterial bound }) bound.Shader = GammaAdd;
            EmitterCount++;
        }
    }
}
