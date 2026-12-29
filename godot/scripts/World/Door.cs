using System.Text.Json.Nodes;
using Arpg.Client.World;
using Fps.Client.Player;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// The fps-gameobjects pack (FPS-LAW ENC-03/04, PRES-01/04): door, gate and lock displays as skinned
/// GLBs with the door clips, their collision meshes and their open/close sounds.
/// </summary>
public sealed class GameObjectVisual
{
    private readonly RegionPack _pack;
    private readonly JsonObject _index;
    private readonly Dictionary<string, AudioStream?> _sounds = new();

    private GameObjectVisual(RegionPack pack)
    {
        _pack = pack;
        _index = pack.ReadJson("data/vanilla/gameobjects");
    }

    public static GameObjectVisual? Open(string packRoot, out string? error)
    {
        RegionPack? pack = RegionPack.Open(packRoot, out error, verifyHashes: false);
        return pack is null ? null : new GameObjectVisual(pack);
    }

    public bool Has(int displayId) => _index["displays"]?[displayId.ToString()] is not null;

    public Node3D Instantiate(int displayId)
    {
        JsonObject entry = _index["displays"]![displayId.ToString()]!.AsObject();
        Node3D model = PackGltf.LoadScene(_pack.PathOf(entry["asset"]!.GetValue<string>()), _pack.Root);
        model.Name = $"GameObject_{displayId}";
        return model;
    }

    public ConcavePolygonShape3D? Collision(int displayId)
    {
        string? id = _index["displays"]?[displayId.ToString()]?["collision"]?.GetValue<string>();
        if (id is null || !_pack.Has(id)) return null;
        Vector3[] faces = CollisionMeshReader.Read(_pack.PathOf(id));
        if (faces.Length < 3) return null;
        var shape = new ConcavePolygonShape3D();
        shape.SetFaces(faces);
        return shape;
    }

    /// <summary>The open (slot 3) or close (slot 6) sound of the display, when the DBC names one.</summary>
    public AudioStream? Sound(int displayId, bool open)
    {
        string? id = _index["displays"]?[displayId.ToString()]?["sounds"]?[open ? "slot3" : "slot6"]?["asset"]?.GetValue<string>();
        if (id is null) return null;
        if (_sounds.TryGetValue(id, out var cached)) return cached;
        byte[] bytes = _pack.ReadBytes(id);
        AudioStream? stream = _pack.Find(id)?.MediaType switch
        {
            "audio/wav" => AudioStreamWav.LoadFromBuffer(bytes),
            "audio/ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes),
            "audio/mpeg" => new AudioStreamMP3 { Data = bytes },
            _ => null,
        };
        _sounds[id] = stream;
        return stream;
    }
}

/// <summary>
/// A real BRD door gameobject (FPS-LAW ENC-03/04, MOVE-07, LEVEL-01): placed from the map-230 snapshot,
/// its baked model plays the source Closed/Open/Opened/Close clips (MSUIClient GameObjectAnimationLaw
/// ids 147/148/149/146; a missing rest pose is frame zero of the motion, as that law remaps), its
/// collision follows the state (solid while closed), and its DBC sounds play on open and close. It
/// opens when the player comes within reach unless it is locked: a locked door names its key
/// (HUD-07) or waits for its switch or its encounter.
/// </summary>
public partial class Door : Node3D
{
    public const float TriggerYards = 2.5f;

    private readonly GameObjectVisual _visuals;
    private readonly int _displayId;
    private Node3D _model = null!;
    private StaticBody3D _body = null!;
    private AudioStreamPlayer3D _audio = null!;
    private AnimationPlayer? _player;
    private double _sinceMessage = 10;

    public int Guid { get; init; }
    public int Entry { get; init; }
    public string DisplayName { get; init; } = "";
    /// <summary>Key id from data/game/pickups.json the door needs, or null.</summary>
    public string? RequiredKey { get; init; }
    /// <summary>A locked door never opens on approach; an encounter or a switch opens it.</summary>
    public bool Locked { get; set; }
    public bool Open { get; private set; }
    public bool Moving { get; private set; }
    /// <summary>Half the doorway, from the source collision mesh (DEC-093).</summary>
    public float HalfWidth => _halfModel * Scale.X; // placed doors carry the source size, 1.5 for the Lyceum.
    private float _halfModel = 2.5f, _thickModel;
    /// <summary>From the middle to either face. The Giant Doors are yards thick, so reach starts at the leaf and not at its core.</summary>
    public float HalfDepth => _thickModel * Scale.X;
    public event Action<Door>? Opened;
    public event Action<Door, string>? LockedMessage;

    public Door(GameObjectVisual visuals, int displayId)
    {
        _visuals = visuals;
        _displayId = displayId;
    }

    public override void _Ready()
    {
        _model = _visuals.Instantiate(_displayId);
        AddChild(_model);
        _model.RotateY(Mathf.Pi / 2f); // DEC-052: baked M2 front is +X; door facing is the world's -Z convention.
        VanillaWorldMaterials.Apply(_model);
        _player = PackGltf.FindNodes<AnimationPlayer>(_model).FirstOrDefault();
        _body = new StaticBody3D { Name = "Collision", CollisionLayer = RegionScene.WorldLayer, CollisionMask = 0 };
        if (_visuals.Collision(_displayId) is { } shape)
        {
            _body.AddChild(new CollisionShape3D { Shape = shape });
            // The body turns a quarter below, so the model's Z runs across the doorway and its X through it.
            Vector3[] faces = shape.GetFaces();
            _halfModel = Math.Max(1f, faces.Max(p => Math.Abs(p.Z)));
            _thickModel = faces.Max(p => Math.Abs(p.X));
        }
        AddChild(_body);
        _body.RotateY(Mathf.Pi / 2f);
        _audio = new AudioStreamPlayer3D { Name = "Audio", UnitSize = 12f, MaxDistance = 60f };
        AddChild(_audio);
        Rest(open: false);
    }

    // The compiler names these clips by id before DEC-092 and by word after it. A local pack may hold either.
    private string Clip(int id)
    {
        string byId = $"Anim{id}";
        if (_player?.HasAnimation(byId) == true) return byId;
        return id switch { 146 => "Close", 147 => "Closed", 148 => "Open", 149 => "Opened", _ => byId };
    }
    /// <summary>The source swings the Giant Doors for sixteen seconds. The way is clear from the first, so the leaves may not lag that far behind.</summary>
    private const double LongestMotion = 3;

    private bool Owns(int id) => _player?.HasAnimation(Clip(id)) == true;

    /// <summary>Hold the closed or opened rest pose (GameObjectAnimationLaw.RemapMissing: frame zero of Open stands in for Closed, the end of Open for Opened).</summary>
    private void Rest(bool open)
    {
        Open = open;
        _body.ProcessMode = open ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        foreach (CollisionShape3D shape in _body.GetChildren().OfType<CollisionShape3D>()) shape.Disabled = open;
        if (_player is null) return;
        if (open)
        {
            if (Owns(149)) { _player.Play(Clip(149)); }
            else if (Owns(148)) { _player.Play(Clip(148)); _player.Seek(_player.GetAnimation(Clip(148)).Length, true); _player.Pause(); }
        }
        else
        {
            if (Owns(147)) { _player.Play(Clip(147)); }
            else if (Owns(148)) { _player.Play(Clip(148)); _player.Seek(0, true); _player.Pause(); }
        }
    }

    /// <summary>Play the motion clip (148 open / 146 close; the reverse of the other when one is missing), then rest.</summary>
    private int _motion;
    public void Restore(bool open, bool locked)
    {
        _motion++;
        Open = open;
        Locked = locked;
        Moving = false;
        Rest(open);
        foreach (var shape in _body.GetChildren().OfType<CollisionShape3D>()) shape.Disabled = open;
    }

    private void Motion(bool open)
    {
        int generation = ++_motion;
        Moving = true;
        double seconds = 0.8;
        if (_player is not null)
        {
            int wanted = open ? 148 : 146, other = open ? 146 : 148;
            string? clip = Owns(wanted) ? Clip(wanted) : Owns(other) ? Clip(other) : null;
            if (clip is not null)
            {
                double length = _player.GetAnimation(clip).Length;
                seconds = Math.Min(length, LongestMotion);
                float speed = (float)(length / Math.Max(.01, seconds));
                _player.Play(clip, customSpeed: Owns(wanted) ? speed : -speed, fromEnd: !Owns(wanted));
            }
        }
        if (_visuals.Sound(_displayId, open) is { } sound) { _audio.Stream = sound; _audio.Play(); }
        // The collider follows the state from the motion's start (CollisionFollowsState), so the player is never stuck in a closing door.
        foreach (CollisionShape3D shape in _body.GetChildren().OfType<CollisionShape3D>()) shape.Disabled = open;
        var timer = GetTree().CreateTimer(Math.Max(0.1, seconds));
        timer.Timeout += () => { if (GodotObject.IsInstanceValid(this) && generation == _motion) { Rest(open); Moving = false; } };
        Open = open;
    }

    public void OpenDoor()
    {
        if (Open || Moving) return;
        Motion(open: true);
        Opened?.Invoke(this);
    }

    public void CloseDoor()
    {
        if (!Open || Moving) return;
        Motion(open: false);
    }

    /// <summary>Approach rule (Quake doors open when reached): call each tick with the player and the keys held.</summary>
    public void Approach(PlayerBody player, Func<string, bool> hasKey, double delta)
    {
        _sinceMessage += delta;
        if (Open || Moving) return;
        Vector3 to = player.GlobalPosition - GlobalPosition;
        // Reach is measured from the doorway, not its middle: the Giant Doors are wide enough to walk up to one side.
        Vector3 local = GlobalBasis.Orthonormalized().Inverse() * to;
        local.X = Math.Max(0f, Math.Abs(local.X) - Math.Max(0f, HalfWidth - 1.5f));
        local.Z = Math.Max(0f, Math.Abs(local.Z) - Math.Max(0f, HalfDepth - 1f));
        if (new Vector2(local.X, local.Z).Length() > TriggerYards || MathF.Abs(to.Y) > 3f) return;
        if (Locked) return;
        if (RequiredKey is not null && !hasKey(RequiredKey))
        {
            if (_sinceMessage >= 2.5) { _sinceMessage = 0; LockedMessage?.Invoke(this, $"You need the {KeyName(RequiredKey)}."); }
            return;
        }
        OpenDoor();
    }

    private static string KeyName(string keyId) => keyId switch { "prison-cell-key" => "Prison Cell Key", "shadowforge-key" => "Shadowforge Key", "shadowforge-torch" => "Shadowforge Torch", _ => keyId };
}
