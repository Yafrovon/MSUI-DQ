using Arpg.Client.World;
using Fps.Client.Player;
using Fps.Core.Loot;
using Godot;

namespace Fps.Client.World;

/// <summary>
/// A pickup on the floor (FPS-LAW ENC-07, ENC-09, DEC-029): touch to collect, nothing needs a key.
/// Weapons show their real item model spinning slowly with the ARPG loot beam and a name plaque in
/// quality colour; everything else shows its real inventory icon on a bobbing card. The collect rule
/// lives in the engine-free <see cref="PickupTable"/>; this node only presents and detects the touch.
/// </summary>
public partial class Pickup : Area3D
{
    private readonly PickupDefinition _def;
    private readonly Func<Pickup, PickupResult> _collect;
    private readonly Node3D? _model;
    private readonly Texture2D? _icon;
    private readonly Color _quality;
    private readonly bool _ceremony;
    private Node3D _visual = null!;
    private int _ticks;
    private Sprite3D? _card;
    private List<Pickup>? _cardGroup;
    private Vector3 _cardAnchor;

    public bool HasCard => _card is not null;
    public Func<bool>? CanAppear { get; init; }
    /// <summary>DEC-100: a forced upgrade shows itself for a moment, then comes to the player through anything. Null while it has nobody to go to.</summary>
    public Func<Vector3?>? Seeks { get; init; }
    private const int ShowTicks = 80;
    private float _seekSpeed = 4f;
    public bool Available { get; private set; } = true;
    public Vector3 CardAnchor => _cardGroup is null ? GlobalPosition : _cardAnchor;

    // DEC-065: co-located cards share one billboard plane and clock, with separate slots.
    // Only presentation moves; source pickup positions and touch volumes are unchanged.
    public void ArrangeCardsWith(Pickup? neighbour)
    {
        if (_card is null) return;
        _cardGroup = neighbour?._cardGroup ?? new List<Pickup>();
        _cardAnchor = neighbour?.CardAnchor ?? GlobalPosition;
        _cardGroup.Add(this);
        _cardGroup.RemoveAll(p => !GodotObject.IsInstanceValid(p) || p.Collected);
        var ordered = _cardGroup.OrderBy(p => p.Definition.Kind switch
        {
            PickupKind.Key => 0, PickupKind.Weapon => 1, PickupKind.Health => 2,
            PickupKind.Armor or PickupKind.ArmorBonus => 3, _ => 4,
        }).ThenBy(p => p.Definition.Id, StringComparer.Ordinal).ToArray();
        float cell = ordered.Max(p => Math.Max(p._card!.Texture.GetWidth(), p._card.Texture.GetHeight())) + 8;
        int columns = Math.Min(4, ordered.Length);
        for (int i = 0; i < ordered.Length; i++)
        {
            ordered[i]._cardAnchor = _cardAnchor;
            ordered[i]._card!.Offset = new Vector2((i % columns - (columns - 1) * .5f) * cell, i / columns * cell);
            ordered[i]._card!.RenderPriority = Math.Min(127, i);
        }
    }

    public PickupDefinition Definition => _def;
    public bool Collected { get; private set; }
    public Font? PlaqueFont { get; init; }
    public bool Ceremony => _ceremony;

    public Pickup(PickupDefinition def, Func<Pickup, PickupResult> collect, Node3D? model, Texture2D? icon, Color quality, bool ceremony)
    {
        _def = def;
        _collect = collect;
        _model = model;
        _icon = icon;
        _quality = quality;
        _ceremony = ceremony;
        Name = $"Pickup_{def.Id}";
    }

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = PlayerBody.PlayerLayer;
        Available = CanAppear?.Invoke() ?? true;
        Visible = Available;
        Monitoring = Available;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.9f }, Position = Vector3.Up * 0.5f });
        BodyEntered += OnBodyEntered;

        _visual = new Node3D { Name = "Visual", Position = Vector3.Up * 0.55f };
        AddChild(_visual);
        if (_model is not null)
        {
            _model.Scale = Vector3.One * 1.15f;
            _model.RotationDegrees = new Vector3(0f, 0f, 90f); // lay a long weapon across, Quake style
            _visual.AddChild(_model);
        }
        else if (_icon is not null)
        {
            _card = new Sprite3D { Texture = _icon, PixelSize = 0.011f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, Shaded = false, DoubleSided = true, NoDepthTest = false, Modulate = Colors.White };
            _visual.AddChild(_card);
        }
        if (_ceremony)
        {
            // The ARPG's beam is sized for an overhead camera; at eye level a third of it reads as a pillar of light.
            AddChild(new LootBeacon { Tint = _quality, Position = Vector3.Zero, Scale = new Vector3(0.45f, 0.35f, 0.45f) });
            var plaque = new Label3D
            {
                Font = PlaqueFont, Text = _def.Label, Modulate = _quality, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = false,
                PixelSize = 0.0035f, Position = Vector3.Up * 1.15f, OutlineSize = 8, OutlineModulate = new Color(0, 0, 0, 0.9f), FontSize = 40,
            };
            AddChild(plaque);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _ticks++;
        if (Seeks is not null && _ticks > ShowTicks && !Collected && Seeks() is { } hands)
        {
            _seekSpeed = MathF.Min(46f, _seekSpeed + 40f * (float)delta);
            Vector3 to = hands - GlobalPosition;
            if (to.Length() <= MathF.Max(.7f, _seekSpeed * (float)delta)) { Take(); return; }
            GlobalPosition += to.Normalized() * _seekSpeed * (float)delta;
        }
        bool available = CanAppear?.Invoke() ?? true;
        if (available == Available) return;
        Available = available;
        Visible = available;
        SetDeferred(PropertyName.Monitoring, available);
        if (available && HasCard)
        {
            Pickup? neighbour = GetParent().GetChildren().OfType<Pickup>().FirstOrDefault(p =>
                p != this && !p.Collected && p.Available && p.HasCard &&
                MathF.Abs(p.CardAnchor.Y - GlobalPosition.Y) < .3f &&
                new Vector2(p.CardAnchor.X - GlobalPosition.X, p.CardAnchor.Z - GlobalPosition.Z).LengthSquared() < .81f);
            _cardGroup?.Remove(this);
            ArrangeCardsWith(neighbour);
        }
    }

    public override void _Process(double delta)
    {
        if (_model is not null) _visual.RotateY((float)delta * 1.2f);
        float bob = 0.55f + 0.08f * (float)Math.Sin(Time.GetTicksMsec() * .0022);
        if (_cardGroup is not null) _visual.GlobalPosition = _cardAnchor + Vector3.Up * bob;
        else _visual.Position = Vector3.Up * bob;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (Collected || !Available || body is not PlayerBody || _ticks == 0) return; // first-tick grace: a pickup placed by a checkpoint restore must not read a stale body transform
        Take();
    }

    private void Take()
    {
        PickupResult result = _collect(this);
        if (!result.Consumed) return;
        Collected = true;
        QueueFree();
    }
}
