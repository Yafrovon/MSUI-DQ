// Borrowed from SuperUI-ARPG: godot/scripts/World/PackSpellVisuals.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using System.Text.Json.Nodes;
using Godot;
using Arpg.Core;

namespace Arpg.Client.World;

/// <summary>Presentation recipes recolor source spell models and their indexed client emitters at runtime.</summary>
public sealed class PackSpellVisuals
{
    private readonly RegionPack _pack;
    private readonly JsonObject _models;
    private readonly JsonObject _markers;
    public int SoundCount {get;private set;}
    private readonly Dictionary<int, JsonObject> _spells;
    private readonly Dictionary<string, PackedScene> _scenes = new();
    private readonly Dictionary<string, Texture2D> _textures = new();
    private readonly Dictionary<string, AudioStream?> _sounds = new();

    private PackSpellVisuals(RegionPack pack)
    {
        _pack = pack;
        JsonObject data = pack.ReadJson("data/vanilla/spell-visuals");
        if (data["schemaVersion"]?.GetValue<int>() != 1) throw new InvalidDataException("Unsupported spell visual index.");
        _models = data["models"]!.AsObject();
        _markers=data["questMarkers"]?.AsObject()??new JsonObject();
        _spells = data["spells"]!.AsArray().Select(x => x!.AsObject()).ToDictionary(x => x["spellId"]!.GetValue<int>());
        // FPS fork (DEC-109): a world effect plays through the same path as a spell's lasting phase.
        foreach (var (name, model) in data["scenes"]?.AsObject() ?? new JsonObject())
        {
            int id = 90_000_000 + _sceneIds.Count; _sceneIds[name] = id;
            _spells[id] = new JsonObject { ["spellId"] = id, ["aura"] = new JsonObject { ["effects"] = new JsonArray(new JsonObject { ["effect"] = model!.GetValue<string>(), ["attachment"] = "world" }), ["sounds"] = new JsonArray() } };
        }
    }
    public static PackSpellVisuals? Open(string path, out string? error)
    {
        RegionPack? pack = RegionPack.Open(path, out error); if (pack is null) return null;
        try { return new PackSpellVisuals(pack); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException) { error = ex.Message; return null; }
    }

    private readonly Dictionary<string, int> _sceneIds = [];
    /// <summary>FPS fork: a source world effect (a burning roof, plague puffs) that plays until its node is freed.</summary>
    public Node3D? World(string name) => _sceneIds.TryGetValue(name, out int id) ? Instantiate(new SpellPresentationVariant { SourceSpellId = id }, "aura", playSound: false) : null;

    public void PrepareAll()
    {
        foreach(int id in _spells.Keys)
            foreach(string phase in new[]{"precast","cast","travel","impact","area","aura"})
                PrepareAssets(new SpellPresentationVariant{SourceSpellId=id},phase);
    }

    public void PrepareAssets(SpellPresentationVariant recipe,string phase)
    {
        if(!_spells.TryGetValue(recipe.PhaseSources.GetValueOrDefault(phase,recipe.SourceSpellId),out var spell)||spell[phase] is not JsonObject binding)return;
        foreach(var entry in binding["effects"]?.AsArray()??new JsonArray()){
            var model=_models[entry!["effect"]!.GetValue<string>()]!.AsObject();
            if(model["model"]?.GetValue<string>() is {} id)PrepareScene(id);
            foreach(var emitter in (model["emitters"]?.AsArray()??new JsonArray()).Concat(model["ribbons"]?.AsArray()??new JsonArray()))
                if(emitter?["texture"]?.GetValue<string>() is {} texture&&!_textures.ContainsKey(texture))_textures[texture]=_pack.LoadTexture(texture);
        }
        if(binding["sounds"]?.AsArray().FirstOrDefault()?.GetValue<string>() is {} sound&&!_sounds.ContainsKey(sound)){
            var bytes=_pack.ReadBytes(sound);_sounds[sound]=_pack.Find(sound)!.MediaType switch{"audio/wav"=>AudioStreamWav.LoadFromBuffer(bytes),"audio/ogg"=>AudioStreamOggVorbis.LoadFromBuffer(bytes),"audio/mpeg"=>new AudioStreamMP3{Data=bytes},_=>null};
        }
    }
    private PackedScene PrepareScene(string modelId)
    {
        if(_scenes.TryGetValue(modelId,out var cached))return cached;
        Node3D original=PackGltf.LoadScene(_pack.PathOf(modelId),_pack.Root);
        var packed=new PackedScene();
        void Own(Node n){foreach(Node child in n.GetChildren()){child.Owner=original;Own(child);}}
        Own(original);Error result=packed.Pack(original);original.Free();
        if(result!=Error.Ok)throw new InvalidDataException("Could not cache a spell effect model.");
        _scenes[modelId]=packed;return packed;
    }
    public bool HasVisual(SpellPresentationVariant? recipe, string phase)
    {
        if (recipe is null || !_spells.TryGetValue(recipe.PhaseSources.GetValueOrDefault(phase, recipe.SourceSpellId), out var spell)) return false;
        return spell[phase]?["effects"]?.AsArray().Any(x => x?["effect"]?.GetValue<string>() is { } key &&
            _models[key] is JsonObject model && (model["model"] is not null || (model["emitters"]!.AsArray().Count > 0 || model["ribbons"]?.AsArray().Count > 0))) == true;
    }

    public Node3D? Instantiate(SpellPresentationVariant recipe, string phase, float speed = 1, bool playSound = true, Node3D? anchor = null)
    {
        if (!_spells.TryGetValue(recipe.PhaseSources.GetValueOrDefault(phase, recipe.SourceSpellId), out JsonObject? spell) || spell[phase] is not JsonObject binding) return null;
        var root = new Node3D { Name = "Spell_" + recipe.SourceSpellId + "_" + phase };
        string recipePhase = phase == "precast" ? "cast" : phase;
        SpellEmitterRecipe? fallback = recipe.Emitters.FirstOrDefault(x => x.Phase == recipePhase && x.EmitterIndex is null) ?? recipe.Emitters.FirstOrDefault();
        foreach (JsonNode? node in binding["effects"]?.AsArray() ?? new JsonArray())
        {
            JsonObject b = node!.AsObject(); JsonObject model = _models[b["effect"]!.GetValue<string>()]!.AsObject();
            Vector3 offset = b["attachment"]?.GetValue<string>() switch
            {
                "head" => new Vector3(0, 1.8f, 0), "base" or "world" => Vector3.Zero,
                "left-hand" => new Vector3(-.45f, 1f, 0), "right-hand" => new Vector3(.45f, 1f, 0), "breath" => new Vector3(0, 1.5f, -.4f), "chest" => Vector3.Up, _ => Vector3.Zero
            };
            int socketId = b["attachment"]?.GetValue<string>() switch
            { "left-hand" => 21, "right-hand" => 22, "head" => 20, "breath" => 17, "chest" => 34, "base" => 19, "special-0" => 23, "special-1" => 24, "special-2" => 25, _ => -1 };
            Node3D? socket = socketId < 0 ? null : anchor?.FindChild("Attachment_" + socketId, true, false) as Node3D;
            if(socketId>=0&&socket is null)socket=anchor?.FindChild("Attachment_15",true,false) as Node3D??anchor?.FindChild("Attachment_19",true,false) as Node3D;
            Node3D part = socket is null ? new Node3D { Position = offset } : new SpellSocketFollower { Socket = socket };
            root.AddChild(part);
            var motion = new SpellSourceMotion(); part.AddChild(motion); motion.Initialize(model, speed);
            if (model["model"]?.GetValue<string>() is { } modelId)
            {
                PackedScene packed=PrepareScene(modelId);
                Node3D visual = packed.Instantiate<Node3D>(); part.AddChild(visual);
                visual.Ready += () => { StartSourceAnimations(visual, speed); motion.BindBillboards(visual, model); };
                visual.Scale = Vector3.One * (float)(fallback?.SizeMultiplier ?? 1);
                foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(visual))
                    for (int surface = 0; surface < (mesh.Mesh?.GetSurfaceCount() ?? 0); surface++)
                        if (mesh.GetActiveMaterial(surface) is StandardMaterial3D source)
                        {
                            var material = (StandardMaterial3D)source.Duplicate(); material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                            material.AlbedoColor = Tint(fallback?.MidColor ?? "#ffffff", fallback?.Intensity ?? 1);
                            if (material.AlbedoTexture is { } sourceTexture) material.AlbedoTexture = sourceTexture;
                            material.VertexColorUseAsAlbedo = false;
                            var blendMatch = System.Text.RegularExpressions.Regex.Match(source.ResourceName, @"_blend(\d+)");
                            // DEC-074: all spell owners use the actual M2 blend data. The
                            // old name-only fallback silently made additive meshes alpha-mix.
                            int blend=source.HasMeta("wow_blend_mode")?source.GetMeta("wow_blend_mode").AsInt32():
                                M2MaterialRules.BlendMode(source.ResourceName,mesh.Mesh?.ResourceName??"")??
                                (blendMatch.Success?int.Parse(blendMatch.Groups[1].Value):source.BlendMode==BaseMaterial3D.BlendModeEnum.Add?4:
                                source.Transparency==BaseMaterial3D.TransparencyEnum.Disabled?0:source.Transparency==BaseMaterial3D.TransparencyEnum.AlphaScissor?1:2);
                            material.SetMeta("wow_blend_mode",blend);
                            material.Transparency=blend==0?BaseMaterial3D.TransparencyEnum.Disabled:blend==1?BaseMaterial3D.TransparencyEnum.AlphaScissor:BaseMaterial3D.TransparencyEnum.Alpha;
                            material.BlendMode = blend is 3 or 4 ? BaseMaterial3D.BlendModeEnum.Add : blend is 5 or 6 ? BaseMaterial3D.BlendModeEnum.Mul : BaseMaterial3D.BlendModeEnum.Mix;
                            material.DepthDrawMode=blend>=2?BaseMaterial3D.DepthDrawModeEnum.Disabled:BaseMaterial3D.DepthDrawModeEnum.OpaqueOnly;
                            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                            material.EmissionEnabled = false; material.DisableFog = true;
                            var match = System.Text.RegularExpressions.Regex.Match(source.ResourceName+" "+mesh.Mesh?.ResourceName+" "+mesh.Name, @"_b(\d+)");
                            string batch = match.Success ? int.Parse(match.Groups[1].Value).ToString() : "";
                            // This authored fire curtain obscures overhead combat. Keep the source meteor,
                            // shockwave and scorch; use a volume of flame/embers at gameplay impact instead.
                            Color tint=model["effectId"]?.GetValue<int>()==3007&&batch=="4"?Colors.Transparent:material.AlbedoColor;
                            motion.BindMaterial(mesh, surface, material, model["materials"]?[batch], tint);
                        }
            }
            foreach (JsonNode? emitterNode in model["emitters"]!.AsArray())
            {
                JsonObject emitter = emitterNode!.AsObject(); int index = emitter["index"]!.GetValue<int>();
                SpellEmitterRecipe? settings = recipe.Emitters.FirstOrDefault(x => x.Phase == recipePhase && x.EmitterIndex == index) ?? fallback;
                string? textureId = emitter["texture"]?.GetValue<string>();
                Texture2D? texture = null;
                if (textureId is not null && !_textures.TryGetValue(textureId, out texture)) _textures[textureId] = texture = _pack.LoadTexture(textureId);
                float Read(string key) => key is "rate" or "lifespan" && emitter["animation"]?["tracks"]?[key]?["values"] is JsonArray values
                    ? Math.Max(emitter[key]!.GetValue<float>(), values.Max(x => x![0]!.GetValue<float>())) : emitter[key]!.GetValue<float>();
                float lifespan = Mathf.Clamp(Read("lifespan") * (float)(settings?.LifetimeMultiplier ?? 1), .08f, 3f) / speed;
                var material = new StandardMaterial3D { AlbedoTexture = texture, AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true,
                    DisableFog=true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, NoDepthTest = false,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = emitter["blendMode"]!.GetValue<int>() is 3 or 4 ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled, ParticlesAnimHFrames = emitter["columns"]!.GetValue<int>(), ParticlesAnimVFrames = emitter["rows"]!.GetValue<int>(), ParticlesAnimLoop = false };
                JsonArray position = emitter["position"]!.AsArray();
                var cpu=new CpuParticles3D {Name="Emitter_"+index,Position=new Vector3(position[0]!.GetValue<float>(),position[1]!.GetValue<float>(),position[2]!.GetValue<float>()),
                    Amount=Math.Clamp((int)(Read("rate")*lifespan*speed*(settings?.EmissionRateMultiplier??1)),1,Math.Max(16,384/Math.Max(1,model["emitters"]!.AsArray().Count))),Lifetime=lifespan,
                    OneShot=true,Explosiveness=phase=="impact"?.65f:.1f,Emitting=true,
                    Mesh=new QuadMesh{Size=Vector2.One*Math.Clamp(Read("scale")*(float)(settings?.SizeMultiplier??1)*2,.05f,5f),Material=material},
                    Direction=Read("speed")<0?Vector3.Down:Vector3.Up,Spread=Mathf.Clamp(Mathf.RadToDeg(Read("spread")),0,180),Gravity=new Vector3(0,-Read("gravity")*speed*speed,0),
                    InitialVelocityMin=Math.Max(0,Math.Abs(Read("speed"))*(1-Math.Abs(Read("variation"))))*(float)(settings?.SpeedMultiplier??1)*speed,
                    InitialVelocityMax=Math.Max(0,Math.Abs(Read("speed"))*(1+Math.Abs(Read("variation"))))*(float)(settings?.SpeedMultiplier??1)*speed,
                    EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new Vector3(Math.Abs(Read("areaLength")),.02f,Math.Abs(Read("areaWidth")))*.5f,
                    AnimSpeedMin=1/lifespan,AnimSpeedMax=1/lifespan,LocalCoords=phase is "cast" or "precast" or "aura",Preprocess=Math.Min(.08f,lifespan*.2f)};
                motion.Mount(cpu, emitter["animation"]?["bone"]?.GetValue<int>() ?? -1, cpu.Position);
                if(emitter["geometry"]?.GetValue<string>() is {} geometry&&GeometryMesh(geometry) is {} geometryMesh)
                {cpu.Mesh=geometryMesh;cpu.ScaleAmountMin=cpu.ScaleAmountMax=Read("scale")*(float)(settings?.SizeMultiplier??1);}
                motion.BindParticles(cpu, emitter, settings, phase, speed); cpu.Emitting = true;
            }
            foreach (var ribbon in model["ribbons"]?.AsArray() ?? new JsonArray())
            {
                string? ribbonTexture = ribbon?["texture"]?.GetValue<string>();
                Texture2D? texture = null;
                if (ribbonTexture is not null && !_textures.TryGetValue(ribbonTexture, out texture)) _textures[ribbonTexture] = texture = _pack.LoadTexture(ribbonTexture);
                var source = new Node3D(); motion.Mount(source, ribbon!["bone"]!.GetValue<int>(), SpellSourceMotion.Vec(ribbon["position"]));
                var trail = new SpellRibbon(); trail.Initialize(source, ribbon, texture, Tint(fallback?.MidColor ?? "#ffffff", fallback?.Intensity ?? 1), speed);
                motion.AddChild(trail);
            }
            if (part.GetChildCount() == 0) { root.RemoveChild(part); part.Free(); }
        }
        if(playSound)AddSound(root,binding,speed);
        bool visible = PackGltf.FindNodes<MeshInstance3D>(root).Any() || PackGltf.FindNodes<CpuParticles3D>(root).Any();
        if (visible) return root;
        // Audio-only kits must not suppress the caller's visible fallback.
        // Sound is kept in a short-lived node when there is no geometry.
        if (root.GetChildCount() > 0) root.SetMeta("audio_only", true);
        if (root.GetChildCount() > 0) return root;
        root.Free(); return null;
    }
    private readonly Dictionary<string,ArrayMesh> _geometryMeshes=[];
    private ArrayMesh? GeometryMesh(string key)
    {
        if(_geometryMeshes.TryGetValue(key,out var cached))return cached;
        if(_models[key]?["model"]?.GetValue<string>() is not {} id)return null;
        var source=PackGltf.LoadScene(_pack.PathOf(id),_pack.Root);var result=new ArrayMesh();
        void Visit(Node3D node,Transform3D parent)
        {
            var transform=parent*node.Transform;
            if(node is MeshInstance3D mesh&&mesh.Mesh is not null)
                for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)
                {
                    var surface=new SurfaceTool();surface.AppendFrom(mesh.Mesh,i,transform);
                    if(mesh.GetActiveMaterial(i) is StandardMaterial3D material)
                    {var copy=(StandardMaterial3D)material.Duplicate();copy.VertexColorUseAsAlbedo=true;copy.ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded;copy.DisableFog=true;surface.SetMaterial(copy);}
                    surface.Commit(result);
                }
            foreach(var child in node.GetChildren().OfType<Node3D>())Visit(child,transform);
        }
        Visit(source,Transform3D.Identity);source.Free();return _geometryMeshes[key]=result;
    }
    private void AddSound(Node3D root,JsonObject binding,float speed)
    {
        if (binding["sounds"]?.AsArray().FirstOrDefault()?.GetValue<string>() is { } soundId)
        {
            if (!_sounds.TryGetValue(soundId, out AudioStream? stream))
            {
                byte[] bytes = _pack.ReadBytes(soundId);
                stream = _pack.Find(soundId)!.MediaType switch
                { "audio/wav" => AudioStreamWav.LoadFromBuffer(bytes), "audio/ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes), "audio/mpeg" => new AudioStreamMP3 { Data = bytes }, _ => null };
                _sounds[soundId] = stream;
            }
            if (stream is not null) { SoundCount++; root.AddChild(new AudioStreamPlayer3D { Stream = stream, Autoplay = true, Bus = GameAudio.CombatBus, VolumeDb = -13, UnitSize = 15, MaxDistance = 90, PitchScale = 1 }); }
        }
    }
    public Node3D? Sound(SpellPresentationVariant recipe,string preferred,bool fallback=true)
    {
        if(!_spells.TryGetValue(recipe.SourceSpellId,out var spell))return null;
        foreach(var phase in (fallback?new[]{preferred,"cast","impact","aura","channel","area","precast"}:new[]{preferred}).Distinct())
        {
            if(spell[phase] is not JsonObject binding||binding["sounds"]?.AsArray().Count==0)continue;
            var root=new Node3D{Name="AbilitySound"};AddSound(root,binding,1);
            if(root.GetChildCount()>0)return root;root.Free();
        }
        return null;
    }
    public Texture2D? MeteorFlameTexture()
    {
        if(_models["3007"]?["emitters"]?.AsArray().FirstOrDefault()?["texture"]?.GetValue<string>() is not {} id)return null;
        if(!_textures.TryGetValue(id,out var texture))_textures[id]=texture=_pack.LoadTexture(id);return texture;
    }
    public Node3D? QuestMarker(string name,bool raised=false)
    {
        if(_markers[name]?.GetValue<string>() is not {} key||_models[key] is not JsonObject model||model["model"]?.GetValue<string>() is not {} id)return null;
        var visual=PackGltf.LoadScene(_pack.PathOf(id),_pack.Root);
        var motion=new SpellSourceMotion();visual.AddChild(motion);motion.Initialize(model,1);
        visual.Ready+=()=>{
            foreach(var player in PackGltf.FindNodes<AnimationPlayer>(visual))
                {string animation=raised&&player.HasAnimation("Anim190")?"Anim190":"Stand";if(player.HasAnimation(animation)){player.GetAnimation(animation).LoopMode=Animation.LoopModeEnum.Linear;player.Play(animation);}}
            motion.BindBillboards(visual,model);
        };
        foreach(var mesh in PackGltf.FindNodes<MeshInstance3D>(visual))
            for(int i=0;i<(mesh.Mesh?.GetSurfaceCount()??0);i++)
                if(mesh.GetActiveMaterial(i) is StandardMaterial3D material){
                    var match=System.Text.RegularExpressions.Regex.Match(material.ResourceName,@"_b(\d+)");
                    motion.BindMaterial(mesh,i,material,model["materials"]?[match.Success?int.Parse(match.Groups[1].Value).ToString():""],Colors.White,transient:false);
                }
        return visual;
    }
    private static void StartSourceAnimations(Node3D visual, float speed)
    {
        foreach (var player in PackGltf.FindNodes<AnimationPlayer>(visual).ToArray())
        {
            var names = player.GetAnimationList();
            var first = names.FirstOrDefault(x => x.ToString() != "RESET" && !x.ToString().StartsWith("GlobalSequence_", StringComparison.Ordinal));
            player.SpeedScale = speed;
            if (first is not null) player.Play(first);
            foreach (var name in names.Where(x => x.ToString().StartsWith("GlobalSequence_", StringComparison.Ordinal)))
            {
                var loop = (AnimationPlayer)player.Duplicate(); player.GetParent().AddChild(loop); loop.Stop();
                loop.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear; loop.SpeedScale = speed; loop.Play(name);
            }
        }
    }
    public void Dispose()
    {
        foreach(var scene in _scenes.Values)scene.Dispose();_scenes.Clear();
        _textures.Clear();_sounds.Clear();
    }

    private static Color Tint(string html, double intensity)
    { var c = new Color(html); return new Color(c.R * (float)intensity, c.G * (float)intensity, c.B * (float)intensity, c.A); }
}
