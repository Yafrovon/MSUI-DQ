using Arpg.Client;
using Arpg.Client.World;
using Godot;
using System.Text.Json.Nodes;
using Fps.Core.Enemies;

namespace Fps.Client.Enemies;

/// <summary>
/// A creature's baked skinned GLB from the brd-creatures pack (FPS-LAW ENEMY-01, PRES-01): the real
/// model, textures and animation clips (Stand, Walk, Run, Death, CombatWound, AttackUnarmed, …).
/// The static NPC outfit is selected once from the display metadata. Its baked body atlas
/// stays on the model. Hand equipment is attached per creature after instantiation.
/// </summary>
public sealed class CreatureVisual
{
    private readonly RegionPack _pack;
    private readonly Dictionary<int, PackedScene> _scenes = new();
    private RegionPack? _items;
    private JsonObject? _equipment;
    public void ConfigureEquipment(RegionPack? items,string definitions){_items=items;_equipment=JsonNode.Parse(File.ReadAllText(definitions))!.AsObject();}
    /// <summary>Source: ARPG World/PackGear.cs Attach and CharacterWeapons.cs. Item grip at
    /// attachment 1 (right), 2 (left), 0 (shield), with the source animated socket transform.</summary>
    public (int count,string ready) Equip(Node3D model,EnemyRow row)
    {
        if(_items is null||_equipment is null)return(0,"Stand");
        int id=row.SourceEquipmentId??_equipment["creatures"]?[row.Entry.ToString()]?.GetValue<int>()??0;
        var bindings=_equipment["overrides"]?[row.Entry.ToString()]?.AsArray()??_equipment["equipment"]?[id.ToString()]?.AsArray();
        if(bindings is null)return(0,"Stand");
        bool ranged=row.Archetype==EnemyArchetype.Gunner&&bindings.Any(b=>b!["slot"]!.GetValue<string>()=="Ranged");
        int count=0;string ready="Ready1H";
        foreach(var b in bindings)
        {
            string slot=b!["slot"]!.GetValue<string>(),kind=b["weaponClass"]!.GetValue<string>();
            bool drawn=ranged?slot=="Ranged":slot!="Ranged";
            int socket=b["socket"]!.GetValue<int>();
            if(!drawn)socket=slot=="OffHand"?28:32;
            if(model.FindChild("Attachment_"+socket,true,false) is not Node3D hand)
            {
                // DEC-112. HumanThief (watchman 1725) has hand sockets but no hip sheath.
                // Leave the spare weapon hidden when the M2 has nowhere to stow it.
                if (drawn) GD.PushError($"[equipment] {row.Entry} missing animated source socket {socket} for {b["item"]}");
                continue;
            }
            string asset=b["assetId"]!.GetValue<string>();
            if(!_items.Has(asset))throw new InvalidDataException("Missing source NPC equipment: "+asset);
            var weapon=PackGltf.LoadScene(_items.PathOf(asset),_items.Root);
            weapon.Name="Equipped_"+b["item"]!.ToString();weapon.SetMeta("source_item",b["item"]!.GetValue<int>());hand.AddChild(weapon);count++;
            if(drawn&&slot is "MainHand" or "Ranged")ready=kind switch{"Staff"=>"Ready2HL","TwoHanded"=>"Ready2H","Gun" or "Crossbow"=>"ReadyRifle","Bow"=>"ReadyBow",_=>"Ready1H"};
        }
        return(count,ready);
    }

    public CreatureVisual(RegionPack pack) => _pack = pack;

    public static CreatureVisual? Open(string packRoot, out string? error)
    {
        RegionPack? pack = RegionPack.Open(packRoot, out error, verifyHashes: false);
        if (pack is null) return null;
        // DEC-105. Written by the same build stage; an older set of packs simply has none.
        string parts = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(packRoot))!, "fps-creature-parts");
        RegionPack? beside = Directory.Exists(parts) ? RegionPack.Open(parts, out _, verifyHashes: false) : null;
        if (beside is null) GD.PushWarning("[creatures] no part visibility; run the creatures stage of tools/compile-data.ps1");
        return new CreatureVisual(pack) { _parts = beside?.ReadJson("data/vanilla/creature-parts")["models"] as JsonObject };
    }

    public bool Has(int displayId) => _pack.Has($"models/vanilla/creature/{displayId}");

    public float Scale(int displayId)
    {
        PackAsset? asset = _pack.Find($"models/vanilla/creature/{displayId}");
        return asset?.Metadata?["scale"]?.GetValue<double>() is { } s ? (float)s : 1f;
    }

    /// <summary>Which local axis the baked GLB's face points along. Every family faces local +X (WoW's native
    /// forward survives the bake): verified on the four-variant creature preview for the DarkHound 8180, the
    /// DwarfMale 8750 and the FireElemental 2172 on 2026-09-08 (the earlier "+Z" note was wrong; the hounds
    /// and dwarves ran sideways until then).</summary>
    public Vector3 Forward(int displayId) => Vector3.Right;

    public string WowPath(int displayId) => _pack.Find($"models/vanilla/creature/{displayId}")?.Metadata?["wowPath"]?.GetValue<string>() ?? "";

    public IReadOnlyList<string> Animations(int displayId)
    {
        PackAsset? asset = _pack.Find($"models/vanilla/creature/{displayId}");
        return asset?.Metadata?["animations"]?.AsArray().Select(x => x!.GetValue<string>()).ToList() ?? new List<string>();
    }

    private JsonObject? _parts;

    /// <summary>
    /// DEC-105. The client shows and hides parts of a model by clip: the heap a rock elemental falls into, the bracers a
    /// fire elemental drops. Each such part gets a visibility track in every clip, so whatever plays, seeks or freezes the
    /// animation carries it along, and it starts as it stands.
    /// </summary>
    private void KeyParts(Node3D model, int displayId)
    {
        if (_parts?[WowPath(displayId)] is not JsonObject parts) return;
        foreach (MeshInstance3D mesh in PackGltf.FindNodes<MeshInstance3D>(model))
        {
            // The compiler names every surface by its source batch: ..__b002_...
            string name = mesh.Mesh.SurfaceGetMaterial(0)?.ResourceName ?? "";
            int at = name.IndexOf("__b", StringComparison.Ordinal);
            if (at < 0 || !int.TryParse(name.AsSpan(at + 3, 3), out int batch) || parts[batch.ToString()] is not JsonObject clips) continue;
            if (clips["Stand"] is JsonArray stand) mesh.Visible = stand[0]![1]!.GetValue<bool>();
            foreach (AnimationPlayer player in PackGltf.FindNodes<AnimationPlayer>(model))
            {
                var path = new NodePath(player.GetNode(player.RootNode).GetPathTo(mesh) + ":visible");
                foreach (string clip in player.GetAnimationList())
                {
                    if (clips[clip] is not JsonArray turns) continue;
                    Animation animation = player.GetAnimation(clip);
                    int track = animation.AddTrack(Animation.TrackType.Value);
                    animation.TrackSetPath(track, path);
                    animation.ValueTrackSetUpdateMode(track, Animation.UpdateMode.Discrete);
                    foreach (JsonNode? turn in turns) animation.TrackInsertKey(track, turn![0]!.GetValue<double>(), turn[1]!.GetValue<bool>());
                }
            }
        }
    }

    /// <summary>Instantiate the display's scene; the caller owns and positions it.</summary>
    public Node3D Instantiate(int displayId)
    {
        string id = $"models/vanilla/creature/{displayId}";
        if (!_scenes.TryGetValue(displayId, out PackedScene? packed))
        {
            Node3D original = PackGltf.LoadScene(_pack.PathOf(id), _pack.Root, cache: false);
            // DEC-112. The GLB includes all outfits. Select this display before adding clip tracks
            // and before packing, otherwise movement and death can expose the discarded meshes.
            if (_pack.Find(id)?.Metadata is { } meta && meta["characterAppearance"] != null &&
                meta["visibleGeosets"] is JsonArray { Count: > 0 } sets)
            {
                var visible = sets.Select(n => n!.GetValue<int>()).ToHashSet();
                visible.Add(0);
                if (!visible.Any(i => i is > 0 and < 100)) visible.Add(1);
                foreach (var mesh in PackGltf.FindNodes<MeshInstance3D>(original).ToArray())
                    if (CharacterParts.Geoset(mesh, original) is int part && part <= 1700 && !visible.Contains(part))
                    {
                        if (mesh.GetChildCount() == 0) mesh.Free();
                        else mesh.Visible = false;
                    }
            }
            KeyParts(original, displayId);
            packed = new PackedScene();
            void Own(Node n) { foreach (Node child in n.GetChildren()) { child.Owner = original; Own(child); } }
            Own(original);
            if (packed.Pack(original) != Error.Ok) throw new InvalidDataException($"Could not cache creature {displayId}.");
            original.Free();
            _scenes[displayId] = packed;
        }
        Node3D instance = packed.Instantiate<Node3D>();
        instance.Name = $"Creature_{displayId}";
        return instance;
    }

    /// <summary>Play a clip by its AnimationData name on every AnimationPlayer under the root.</summary>
    public static bool Play(Node3D root, string clip, bool loop, float speed = 1f, bool restart = false)
    {
        bool any = false;
        foreach (AnimationPlayer player in PackGltf.FindNodes<AnimationPlayer>(root))
        {
            if (!player.HasAnimation(clip)) continue;
            Animation animation = player.GetAnimation(clip);
            animation.LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            if (restart || player.CurrentAnimation != clip)
            {
                player.Play(clip, customBlend: 0.08, customSpeed: speed);
                if (restart) player.Seek(0, true);
            }
            any = true;
        }
        return any;
    }

    public static double ClipLength(Node3D root, string clip)
    {
        foreach (AnimationPlayer player in PackGltf.FindNodes<AnimationPlayer>(root))
            if (player.HasAnimation(clip)) return player.GetAnimation(clip).Length;
        return 0.6;
    }
}
