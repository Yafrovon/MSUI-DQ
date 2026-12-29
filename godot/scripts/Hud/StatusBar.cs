using Arpg.Client;
using Fps.Core.Player;
using Fps.Core.Run;
using Fps.Core.Weapons;
using Godot;

namespace Fps.Client.Hud;

/// <summary>
/// The persistent HUD (FPS-LAW HUD-01..03 as Nico re-laid them on 2026-09-08, DEC-046), in FrameXML art and the
/// client's fonts, three regions:
/// <list type="bullet">
/// <item><b>Top-left, the arsenal:</b> nine vanilla quickslots, one per weapon slot, empty (UI-Quickslot) until the
/// weapon is found, then its real item icon with its count; the held one glows.</item>
/// <item><b>Bottom-left, the portrait block:</b> health big and red with armor under it, and the weapon's power big
/// beside it, named for what it is: MAGIC POWER (wands, unlimited), SHOTS (guns), ARROWS (bows), MANA (staves).
/// Skurri numerals, status-bar fills behind them, the held keys.</item>
/// <item><b>Bottom-centre, the attacks:</b> the held weapon's two or three fire modes as action buttons with their
/// real spell icons, the mouse button that fires each (LMB / RMB / MMB) where a WoW button shows its hotkey, the
/// cost of a shot, and a pressed face while the button is down (a charge fills as it charges).</item>
/// </list>
/// Reads the engine-free state every frame; decides nothing.
/// </summary>
public partial class StatusBar : Control
{
    private readonly UiArt _art;
    private readonly WeaponTable _table;
    private readonly Func<Vitals> _vitals;
    private readonly Func<Arsenal> _arsenal;
    private readonly Func<RunState> _run;
    private readonly Func<ArsenalInput>? _input;

    // Arsenal (top-left).
    private readonly TextureRect[] _slotFaces = new TextureRect[9];
    private readonly TextureRect[] _slotIcons = new TextureRect[9];
    private readonly TextureRect[] _slotHighlights = new TextureRect[9];
    private readonly Label[] _slotCounts = new Label[9];
    private Texture2D? _faceHeld, _faceEmpty;

    // Portrait block (bottom-left).
    private Label _health = null!, _armor = null!, _power = null!, _powerCaption = null!;
    private TextureRect _healthFill = null!, _powerFill = null!, _armorFill = null!, _portrait = null!;
    private readonly Func<string> _voice;
    private TextureRect _barBack=null!, _leftCap=null!, _rightCap=null!;
    private float _healthFillWidth, _powerFillWidth;
    private HBoxContainer _keys = null!;
    private readonly Dictionary<string, TextureRect> _keyIcons = new();

    // Attacks (bottom-centre).
    private Control _modesRoot = null!;
    private Label _weaponName = null!;
    private readonly List<ModeCell> _modeCells = new();
    private string? _modesFor;
    private readonly int[] _slotItems = new int[9];
    private readonly float[] _slotPulse = new float[9];
    private float _modeSize;
    private Control _portraitRoot = null!, _arsenalRoot = null!;
    private float _layoutHeight, _modeBottomOffset;

    private sealed class ModeCell
    {
        public Control Root = null!;
        public TextureRect Face = null!, Pushed = null!, Icon = null!, Charge = null!, ReadyGlow = null!;
        public Label Button = null!, Cost = null!, Cooldown = null!;
        public FireMode Mode = null!;
        public float PreviousCooldown, ReadyRemaining, FillFraction;
    }

    public (float Fill, bool Glow) SecondaryFeedback => _modeCells.FirstOrDefault(c=>c.Mode.Slot==ModeSlot.Secondary) is {} c
        ? (c.FillFraction,c.ReadyGlow.Visible) : (0,false);

    public static readonly Color HealthRed = new(0.95f, 0.15f, 0.1f);
    public static readonly Color ArmorYellow = new(1f, 0.82f, 0.1f);
    public static readonly Color AmmoGreen = new(0.35f, 0.95f, 0.3f);
    public static readonly Color ManaBlue = new(0.35f, 0.6f, 1f);
    public static readonly Color LabelGold = new(1f, 0.82f, 0f);
    private static readonly Color PanelTint = new(0.75f, 0.55f, 0.45f);

    public StatusBar(UiArt art, WeaponTable table, Func<Vitals> vitals, Func<Arsenal> arsenal, Func<RunState> run, Func<ArsenalInput>? input = null, Func<string>? voice = null)
    {
        _art = art;
        _table = table;
        _vitals = vitals;
        _arsenal = arsenal;
        _run = run;
        _input = input;
        _voice = voice ?? (()=>"human-male");
    }

    /// <summary>What the weapon spends, in the player's words (Nico, 2026-09-08): a wand's magic power is unlimited.</summary>
    public static string PowerLabel(WeaponDefinition? weapon) => weapon?.Family switch
    {
        "wand" => "MAGIC POWER",
        "gun" => "SHOTS",
        "bow" or "crossbow" => "ARROWS",
        "staff" => "MANA",
        _ => "POWER",
    };

    public static Color PowerColor(WeaponDefinition? weapon) => weapon?.Family is "wand" or "staff" ? ManaBlue : AmmoGreen;

    public static string MouseButtonLabel(ModeSlot slot) => slot switch { ModeSlot.Primary => "LMB", ModeSlot.Secondary => "RMB", _ => "MMB" };

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Vector2 viewport = GetViewportRect().Size;
        float h = viewport.Y;
        _layoutHeight = h;
        FontFile? friz = _art.Font("friz");
        FontFile? skurri = _art.Font("skurri") ?? friz;
        int small = (int)MathF.Round(h * 0.016f);
        int medium = (int)MathF.Round(h * 0.03f);
        int big = (int)MathF.Round(h * 0.068f); // HUD-01: digits ≥ 5 % of screen height
        _faceHeld = _art.ActionSlotFace();
        _faceEmpty = _art.Texture("action-slot-empty") is { } empty ? new AtlasTexture { Atlas = empty, Region = new Rect2(12, 12, 40, 40), FilterClip = true } : null;
        Texture2D? highlight = _art.Texture("action-highlight");

        _arsenalRoot = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_arsenalRoot);
        // ── Arsenal: top-left, empty until found ─────────────────────────────
        float slot = MathF.Round(h * 0.048f);
        var arsenalBack=new TextureRect{Texture=_art.ArsenalBackdrop(),Position=new Vector2(0,10),Size=new Vector2(slot*9+86,slot+small+20),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=MouseFilterEnum.Ignore};_arsenalRoot.AddChild(arsenalBack);
        var slots = new HBoxContainer { Position = new Vector2(18, 18), MouseFilter = MouseFilterEnum.Ignore };
        slots.AddThemeConstantOverride("separation", 6);
        _arsenalRoot.AddChild(slots);
        for (int i = 0; i < 9; i++)
        {
            var cell = new Control { CustomMinimumSize = new Vector2(slot, slot + small + 2), MouseFilter = MouseFilterEnum.Ignore };
            var face = new TextureRect { Texture = _faceEmpty ?? _faceHeld, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Size = new Vector2(slot, slot) };
            cell.AddChild(face);
            var icon = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Position = Vector2.One*slot*.10f, Size = Vector2.One*slot*.80f, Visible = false };
            cell.AddChild(icon);
            var hl = new TextureRect { Texture = highlight, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Visible = false, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }, Modulate = new Color(1f, 0.85f, 0.4f, 0.9f), Position = new Vector2(-4, -4), Size = new Vector2(slot + 8, slot + 8) };
            cell.AddChild(hl);
            var number = new Label { Text = (i + 1).ToString(), MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(3, 0) };
            Style(number, friz, small, LabelGold);
            cell.AddChild(number);
            var count = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(0, slot), Size = new Vector2(slot, small + 2) };
            Style(count, friz, small, Colors.White);
            cell.AddChild(count);
            slots.AddChild(cell);
            _slotFaces[i] = face; _slotIcons[i] = icon; _slotHighlights[i] = hl; _slotCounts[i] = count;
        }

        // DEC-051: source frame mirrored so the selected portrait is on the left.
        float u=h/1080f;
        var panel=new Control {Position=new Vector2(10,h-218*u),Size=new Vector2(520,218)*u,MouseFilter=MouseFilterEnum.Ignore};AddChild(panel);_portraitRoot=panel;
        TextureRect Art(Control parent,Texture2D? tex,Vector2 pos,Vector2 size,Color? tint=null,bool flip=false)
        {var image=new TextureRect{Texture=tex,Position=pos*u,Size=size*u,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore,FlipH=flip,Modulate=tint??Colors.White};parent.AddChild(image);return image;}
        Label Text(Control parent,string text,Vector2 pos,Vector2 size,int fontSize,Color color)
        {var label=new Label{Text=text,Position=pos*u,Size=size*u,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MouseFilter=MouseFilterEnum.Ignore};Style(label,text.Any(char.IsLetter)?friz:skurri,(int)(fontSize*u),color);parent.AddChild(label);return label;}
        _portrait=Art(panel,_art.RacePortrait(_voice()),new Vector2(85,29),new Vector2(126,126));
        var mask=new ShaderMaterial{Shader=new Shader{Code="shader_type canvas_item; void fragment(){vec4 c=texture(TEXTURE,UV); if(distance(UV,vec2(0.5))>0.5)discard; COLOR=c*COLOR;}"}};_portrait.Material=mask;
        Art(panel,_art.Texture("status-bar"),new Vector2(211,46),new Vector2(245,40),new Color(.16f,.03f,.02f));
        _healthFill=Art(panel,_art.Texture("status-bar"),new Vector2(211,46),new Vector2(245,40),new Color(.7f,.03f,.01f));_healthFillWidth=245*u;
        Art(panel,_art.Texture("status-bar"),new Vector2(211,87),new Vector2(245,26),new Color(.18f,.15f,.03f));
        _armorFill=Art(panel,_art.Texture("status-bar"),new Vector2(211,87),new Vector2(245,26),new Color(.65f,.5f,.12f));
        Art(panel,_art.Texture("targeting-frame"),Vector2.Zero,new Vector2(512,256),flip:true);
        Text(panel,"N",new Vector2(85,111),new Vector2(40,40),25,LabelGold);
        _health=Text(panel,"100",new Vector2(218,32),new Vector2(232,59),58,HealthRed);
        _armor=Text(panel,"0",new Vector2(218,80),new Vector2(232,40),32,ArmorYellow);
        Text(panel,"HEALTH",new Vector2(220,15),new Vector2(230,23),17,LabelGold);
        Text(panel,"ARMOR",new Vector2(222,114),new Vector2(225,23),15,LabelGold);
        _powerCaption=Text(panel,"MAGIC POWER",new Vector2(93,164),new Vector2(216,28),19,LabelGold);
        _powerFill=Art(panel,_art.Texture("status-bar"),new Vector2(313,164),new Vector2(144,34),new Color(.1f,.2f,.5f));_powerFillWidth=144*u;
        _power=Text(panel,"∞",new Vector2(314,154),new Vector2(142,52),39,ManaBlue);
        _keys=new HBoxContainer{Position=new Vector2(22,167)*u,Size=new Vector2(64,36)*u,MouseFilter=MouseFilterEnum.Ignore};panel.AddChild(_keys);

        // ── Attacks: bottom-centre, the held weapon's fire modes ──────────────
        _modeSize = MathF.Round(h * 0.066f);
        _modeBottomOffset = 18 + _modeSize + small + 6;
        _modesRoot = new Control { MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(viewport.X * 0.5f, h - 18 - _modeSize - small - 6) };
        AddChild(_modesRoot);
        _weaponName = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(-viewport.X * 0.25f, -(medium + 36)), Size = new Vector2(viewport.X * 0.5f, medium + 4) };
        Style(_weaponName, friz, medium, LabelGold);
        _modesRoot.AddChild(_weaponName);
        _barBack=Art(_modesRoot,_art.BarPlate(),Vector2.Zero,new Vector2(240,86));
        _leftCap=Art(_modesRoot,_art.Texture("action-endcap"),Vector2.Zero,new Vector2(128,128));
        _rightCap=Art(_modesRoot,_art.Texture("action-endcap"),Vector2.Zero,new Vector2(128,128),flip:true);
        GetViewport().SizeChanged += ApplyLayout;
        ApplyLayout();
    }

    // DEC-068: these controls live in the HUD canvas, never under the weapon pivot.
    private void ApplyLayout()
    {
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        float scale = viewport.Y / Math.Max(1f, _layoutHeight);
        _arsenalRoot.Scale = _portraitRoot.Scale = _modesRoot.Scale = Vector2.One * scale;
        _portraitRoot.Position = new Vector2(10 * scale, viewport.Y - 218 * viewport.Y / 1080f);
        _modesRoot.Position = new Vector2(viewport.X * .5f, viewport.Y - _modeBottomOffset * scale);
        float nameWidth = Math.Min(viewport.X / scale, 960f * _layoutHeight / 1080f);
        _weaponName.Position = new Vector2(-nameWidth * .5f, _weaponName.Position.Y);
        _weaponName.Size = new Vector2(nameWidth, _weaponName.Size.Y);
        GD.Print($"[hud-layout] viewport {viewport}, portrait {_portraitRoot.Position}, attacks {_modesRoot.Position}, scale {scale:F3}");
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= ApplyLayout;

    private const float SwapFlare = 1.8f;
    private int ItemOf(string weaponId) => _arsenal().UpgradeOf(weaponId) ?? _run().DisplayFor(weaponId);

    private void BuildModes(WeaponDefinition weapon, FontFile? friz, FontFile? skurri, int small)
    {
        foreach (ModeCell old in _modeCells) old.Root.QueueFree();
        _modeCells.Clear();
        _modesFor = weapon.Id + ItemOf(weapon.Id);
        int item = ItemOf(weapon.Id);
        _weaponName.Text = _art.ItemName(item) is { Length: > 0 } named && named != item.ToString() ? named : weapon.Name;
        float gap = 10f;
        float total = weapon.Modes.Length * _modeSize + (weapon.Modes.Length - 1) * gap;
        float x = -total * 0.5f;
        _barBack.Position=new Vector2(x-12,-4);_barBack.Size=new Vector2(total+24,_modeSize+24);
        float cap=_modeSize*2.7f;
        _leftCap.Position=new Vector2(x-cap*.78f,_modeSize+22-cap);_leftCap.Size=Vector2.One*cap;
        _rightCap.Position=new Vector2(-x-cap*.22f,_modeSize+22-cap);_rightCap.Size=Vector2.One*cap;
        Texture2D? pushed = _art.Texture("action-pushed");
        foreach (FireMode mode in weapon.Modes)
        {
            var cell = new ModeCell { Mode = mode };
            cell.Root = new Control { Position = new Vector2(x, 0), Size = new Vector2(_modeSize, _modeSize), MouseFilter = MouseFilterEnum.Ignore };
            cell.Face = new TextureRect { Texture = _faceHeld, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = new Vector2(_modeSize, _modeSize), MouseFilter = MouseFilterEnum.Ignore };
            cell.Root.AddChild(cell.Face);
            cell.Icon = new TextureRect { Texture = _art.SpellIcon(mode.IconSpellId > 0 ? mode.IconSpellId : mode.KitSpellId), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Position = Vector2.One*_modeSize*.10f, Size = Vector2.One*_modeSize*.80f, MouseFilter = MouseFilterEnum.Ignore };
            cell.Root.AddChild(cell.Icon);
            // A charge fills the button from the bottom as it charges (the kit fires on release, WEAP §4 Charge).
            cell.Charge = new TextureRect { Texture = _art.Texture("status-bar"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Position = new Vector2(3, _modeSize - 3), Size = new Vector2(_modeSize - 6, 0), Modulate = new Color(1f, 0.85f, 0.3f, 0.6f), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            cell.Root.AddChild(cell.Charge);
            // UI-Quickslot-Depress is the pressed face of a vanilla action button.
            cell.Pushed = new TextureRect { Texture = pushed, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = new Vector2(_modeSize, _modeSize), MouseFilter = MouseFilterEnum.Ignore, Visible = false, Modulate = new Color(1f, 1f, 1f, 0.55f) };
            cell.Root.AddChild(cell.Pushed);
            // DEC-082: vanilla reactive-button highlight; the short pulse marks recovery completion.
            cell.ReadyGlow = new TextureRect { Texture = _art.Texture("action-highlight"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
                Position = Vector2.One * -8, Size = Vector2.One * (_modeSize + 16),
                MouseFilter = MouseFilterEnum.Ignore, Visible = false,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
            cell.Root.AddChild(cell.ReadyGlow);
            cell.Button = new Label { Text = MouseButtonLabel(mode.Slot), HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(0, 1), Size = new Vector2(_modeSize - 4, small + 2) };
            Style(cell.Button, friz, small, Colors.White);
            cell.Root.AddChild(cell.Button);
            cell.Cooldown = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(0, small), Size = new Vector2(_modeSize, _modeSize-small), Visible = false };
            Style(cell.Cooldown, friz, small*2, Colors.White);
            cell.Root.AddChild(cell.Cooldown);
            cell.Cost = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Position = new Vector2(0, _modeSize), Size = new Vector2(_modeSize, small + 4) };
            Style(cell.Cost, friz, small, PowerColor(weapon));
            cell.Root.AddChild(cell.Cost);
            _modesRoot.AddChild(cell.Root);
            _modeCells.Add(cell);
            x += _modeSize + gap;
        }
    }

    private static void Style(Label label, FontFile? font, int size, Color color)
    {
        if (font is not null) label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.9f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        label.AddThemeConstantOverride("outline_size", Math.Max(2, size / 12));
        label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
    }

    private Color? _lastPowerColor;
    public override void _Process(double delta)
    {
        Vitals v = _vitals();
        Arsenal a = _arsenal();
        RunState run = _run();
        WeaponDefinition? active = a.Active;

        // Portrait block.
        _health.Text = v.Health.ToString();
        _health.Modulate = v.Health <= 25 ? new Color(1f, 0.45f, 0.45f) : Colors.White;
        _healthFill.Size = new Vector2(_healthFillWidth * Mathf.Clamp(v.Health / (float)Vitals.HealthNormalMax, 0f, 1f), _healthFill.Size.Y);
        _armor.Text = v.Armor.ToString();
        _armorFill.Size=new Vector2(_healthFillWidth*Mathf.Clamp(v.Armor/200f,0,1),_armorFill.Size.Y);
        _portrait.Texture=_art.RacePortrait(_voice());
        _portrait.Modulate=v.Dead?new Color(.3f,.3f,.3f):v.Health<=25?new Color(1,.4f,.3f):Colors.White;
        var reserveMode=active?.Modes.FirstOrDefault(m=>active.AmmoFor(m)!=AmmoKind.None);
        bool splitAmmo=active?.Ammo==AmmoKind.None && reserveMode is not null;
        _powerCaption.Text = splitAmmo ? "RMB" : PowerLabel(active);
        Color powerColor = PowerColor(active);
        if(_lastPowerColor!=powerColor){_power.AddThemeColorOverride("font_color",powerColor);_lastPowerColor=powerColor;}
        _powerFill.Modulate = active?.Family is "wand" or "staff" ? new Color(0.1f, 0.2f, 0.5f) : new Color(0.1f, 0.35f, 0.1f);
        if (active is null || (active.Ammo == AmmoKind.None && !splitAmmo))
        {
            _power.Text = "∞";
            _power.Modulate = Colors.White;
            _powerFill.Size = new Vector2(_powerFillWidth, _powerFill.Size.Y);
        }
        else
        {
            int have = splitAmmo ? a.ShotsRemaining(active,reserveMode!) : a.Ammo(active.Ammo);
            int cap = Math.Max(1,splitAmmo ? a.AmmoCap(active.AmmoFor(reserveMode!))/Math.Max(1,reserveMode!.AmmoCost) : a.AmmoCap(active.Ammo));
            _power.Text = have.ToString();
            _power.Modulate = have == 0 ? new Color(1f, 0.45f, 0.45f) : Colors.White;
            _powerFill.Size = new Vector2(_powerFillWidth * Mathf.Clamp(have / (float)cap, 0f, 1f), _powerFill.Size.Y);
        }
        foreach (string key in _keyIcons.Keys.Where(k => !run.HasKey(k)).ToArray())
        {
            _keyIcons[key].QueueFree();
            _keyIcons.Remove(key);
        }
        foreach (string key in run.Keys)
        {
            if (_keyIcons.ContainsKey(key)) continue;
            var icon = new TextureRect { Texture = KeyIcon(key), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(28, 28), MouseFilter = MouseFilterEnum.Ignore, TooltipText = key };
            _keys.AddChild(icon);
            _keyIcons[key] = icon;
        }

        // Arsenal.
        foreach (var w in _table.Weapons)
        {
            int i = w.Slot - 1;
            if (i < 0 || i >= 9) continue;
            bool held = a.Held.Contains(w.Id);
            _slotFaces[i].Texture = held ? _faceHeld : _faceEmpty ?? _faceHeld;
            _slotIcons[i].Visible = held;
            int item = held ? ItemOf(w.Id) : 0;
            if (item != _slotItems[i])
            {
                // DEC-100. A forced swap flares in its slot, so the hand and the bar tell the same story.
                if (_slotItems[i] != 0 && a.UpgradeOf(w.Id) == item) _slotPulse[i] = SwapFlare;
                _slotItems[i] = item;
                _slotIcons[i].Texture = held ? _art.ItemIcon(item) ?? _art.ItemIcon(w.DisplayCandidates.FirstOrDefault()) : null;
            }
            _slotPulse[i] = Math.Max(0, _slotPulse[i] - (float)delta);
            float flare = _slotPulse[i] / SwapFlare;
            _slotHighlights[i].Visible = active?.Id == w.Id || flare > 0;
            _slotHighlights[i].Modulate = Colors.White.Lerp(new Color(3.2f, 2.1f, .5f), flare * (.6f + .4f * Mathf.Sin(flare * 22f)));
            _slotCounts[i].Text = held ? (w.Ammo == AmmoKind.None ? "∞" : a.Ammo(w.Ammo).ToString()) : "";
        }

        // Attacks.
        if (active is null) { _modesRoot.Visible = false; return; }
        _modesRoot.Visible = true;
        if (_modesFor != active.Id + ItemOf(active.Id))
        {
            FontFile? friz = _art.Font("friz");
            BuildModes(active, friz, _art.Font("skurri") ?? friz, (int)MathF.Round(_layoutHeight * 0.016f));
        }
        ArsenalInput input = _input?.Invoke() ?? ArsenalInput.None;
        foreach (ModeCell cell in _modeCells)
        {
            FireMode m = cell.Mode;
            bool down = input.Held(m.Slot);
            cell.Pushed.Visible = down;
            cell.Cost.Text = active.AmmoFor(m) == AmmoKind.None || m.AmmoCost == 0 ? "∞" : splitAmmo ? a.ShotsRemaining(active,m).ToString() : m.Archetype == ShotArchetype.Beam ? $"{m.AmmoCost}/s" : m.AmmoCost.ToString();
            bool starved = active.AmmoFor(m) != AmmoKind.None && a.Ammo(active.AmmoFor(m)) < (m.Archetype == ShotArchetype.Beam ? 1 : m.AmmoCost);
            float cooldown = m.CooldownSeconds > 0 ? a.CooldownRemaining(m.Slot) : 0;
            cell.ReadyRemaining = Math.Max(0,cell.ReadyRemaining-(float)delta);
            if (cell.PreviousCooldown > 0 && cooldown <= 0 && !starved) cell.ReadyRemaining = .9f;
            if (cooldown > 0 || starved) cell.ReadyRemaining = 0;
            cell.PreviousCooldown = cooldown;
            cell.ReadyGlow.Visible = cell.ReadyRemaining > 0;
            float pulse = Mathf.Sin((.9f-cell.ReadyRemaining)*Mathf.Pi*4f);
            cell.ReadyGlow.Modulate = new Color(2.4f,1.4f,.2f,Mathf.Min(1,cell.ReadyRemaining/.2f)*(.8f+.2f*pulse));
            cell.Cooldown.Visible = cooldown > 0 || starved;
            cell.Cooldown.Text = starved ? "LOW" : cooldown >= 1 ? MathF.Ceiling(cooldown).ToString("0") : cooldown.ToString("0.0");
            cell.Cost.Modulate = starved ? new Color(1,.25f,.15f) : Colors.White;
            cell.Icon.Modulate = starved || cooldown > 0 ? new Color(0.35f, 0.35f, 0.35f) : Colors.White;
            if (m.Archetype == ShotArchetype.Charge || m.CooldownSeconds > 0)
            {
                float fraction = cooldown > 0 ? 1f-cooldown/m.CooldownSeconds : m.Archetype==ShotArchetype.Charge && (down || m.AutoCharge) ? a.ChargeFraction : 0f;
                cell.FillFraction = fraction;
                cell.Charge.Visible = fraction > 0f;
                float fh = _modeSize*.8f * fraction;
                cell.Charge.Position = new Vector2(_modeSize*.1f, _modeSize*.9f - fh);
                cell.Charge.Size = new Vector2(_modeSize*.8f, fh);
                cell.Charge.Modulate = fraction >= 1f ? new Color(1f, 1f, 0.6f, 0.75f) : new Color(1f, 0.85f, 0.3f, 0.6f);
            }
        }
    }

    private Texture2D? KeyIcon(string keyId) => keyId switch
    {
        "prison-cell-key" => _art.ItemIcon(11140),
        "shadowforge-torch" => _art.ItemIcon(11885),
        "shadowforge-key" => _art.ItemIcon(11000),
        _ => _art.Texture("key-icon-fallback"),
    };
}
