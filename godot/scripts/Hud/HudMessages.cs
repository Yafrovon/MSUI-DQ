using Godot;

namespace Fps.Client.Hud;

/// <summary>Top-centre one-line messages in the vanilla UIErrorsFrame style (FPS-LAW HUD-07): pickups
/// in yellow, errors in red, one line at a time, three seconds, fading.</summary>
public partial class HudMessages : Control
{
    private readonly UiArt _art;
    private Label _label = null!;
    private double _until;
    private Control _headshot=null!;
    private float _headAge=2;
    private readonly List<TextureRect> _headSparks=[];
    public bool HeadshotVisible=>_headshot.Visible;
    public int HeadshotFlashes {get;private set;}

    public static readonly Color Pickup = new(1f, 0.82f, 0f);
    public static readonly Color Error = new(1f, 0.1f, 0.1f);
    public static readonly Color Info = new(1f, 1f, 1f);

    public HudMessages(UiArt art) => _art = art;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Vector2 viewport = GetViewportRect().Size;
        _label = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _label.Position = new Vector2(0f, viewport.Y * 0.22f);
        _label.Size = new Vector2(viewport.X, viewport.Y * 0.05f);
        if (_art.Font("friz") is { } friz) _label.AddThemeFontOverride("font", friz);
        _label.AddThemeFontSizeOverride("font_size", (int)(GetViewportRect().Size.Y * 0.024f));
        _label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.9f));
        _label.AddThemeConstantOverride("shadow_offset_x", 2);
        _label.AddThemeConstantOverride("shadow_offset_y", 2);
        AddChild(_label);
        _headshot=new Control{MouseFilter=MouseFilterEnum.Ignore,Visible=false};AddChild(_headshot);
        if(_art.Texture("glow") is {} star)
        {
            var flare=new TextureRect{Texture=star,MouseFilter=MouseFilterEnum.Ignore,
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale,
                Position=new Vector2(viewport.X/2-viewport.Y*.19f,viewport.Y*.055f),Size=new Vector2(viewport.Y*.38f,viewport.Y*.022f),
                Modulate=new Color(1,.55f,.12f,.55f),Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
            _headshot.AddChild(flare);
            for(int i=0;i<4;i++)
            {
                var spark=new TextureRect{Texture=star,MouseFilter=MouseFilterEnum.Ignore,
                    ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale,
                    Size=Vector2.One*(viewport.Y*.019f),Modulate=new Color(1,.7f,.2f,.8f),
                    Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add}};
                _headshot.AddChild(spark);_headSparks.Add(spark);
            }
        }
        for(int i=0;i<3;i++)
        {
            var text=new Label{Text="HEADSHOT",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                MouseFilter=MouseFilterEnum.Ignore,Size=new Vector2(viewport.X,viewport.Y*.07f)};
            if(_art.Font("friz") is {} font)text.AddThemeFontOverride("font",font);
            text.AddThemeFontSizeOverride("font_size",(int)(viewport.Y*.038f));
            text.AddThemeColorOverride("font_color",i==2?new Color(1,.97f,.75f):new Color(1,.55f,.1f,.35f));
            text.AddThemeConstantOverride("outline_size",i==0?18:i==1?8:2);
            text.AddThemeColorOverride("font_outline_color",i==2?new Color(.25f,.08f,.015f,.9f):new Color(1,.4f,.02f,i==0?.1f:.25f));
            if(i<2)text.Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
            _headshot.AddChild(text);
        }
        _headshot.Size=new Vector2(viewport.X,viewport.Y*.07f);
        _headshot.PivotOffset=_headshot.Size/2;

    }

    private (string text, Color color, double seconds)? _after;
    /// <summary>A quiet line waits for the one on screen. News of a new weapon is not wiped by a checkpoint (DEC-100).</summary>
    public void Show(string text, Color color, double seconds = 3.0, bool quiet = false)
    {
        if (quiet && _label.Visible) { _after = (text, color, seconds); return; }
        _label.Text = text;
        _label.AddThemeColorOverride("font_color", color);
        _label.Modulate = Colors.White;
        _label.Visible = true;
        _until = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public void Headshot()
    {
        _headAge=0;_headshot.Visible=true;HeadshotFlashes++;
    }

    public override void _Process(double delta)
    {
        _headAge+=(float)delta;
        _headshot.Visible=_headAge<1.15f;
        if(_headshot.Visible)
        {
            Vector2 viewport=GetViewportRect().Size;
            for(int i=0;i<_headSparks.Count;i++)
            {
                var spark=_headSparks[i];float side=i%2==0?-1:1;
                spark.Position=new Vector2(viewport.X/2+side*viewport.Y*(.135f+_headAge*.025f+(i/2)*.025f),viewport.Y*(.028f+(i/2)*.025f-_headAge*.009f));
                spark.PivotOffset=spark.Size/2;spark.Rotation=_headAge*(i%2==0?1:-1);
                spark.Scale=Vector2.One*(.65f+.35f*MathF.Sin(_headAge*14+i));
            }
            float pop=1+MathF.Exp(-_headAge*12)*.14f;
            _headshot.Scale=Vector2.One*pop;
            _headshot.Position=new Vector2(0,GetViewportRect().Size.Y*.125f-Math.Min(1,_headAge)*8);
            _headshot.Modulate=new Color(1,1,1,Math.Clamp((1.15f-_headAge)/.4f,0,1));
        }
        if (!_label.Visible) return;
        double remaining = _until - Time.GetTicksMsec() / 1000.0;
        if (remaining <= 0)
        {
            _label.Visible = false;
            if (_after is { } next) { _after = null; Show(next.text, next.color, next.seconds); }
            return;
        }
        _label.Modulate = new Color(1, 1, 1, (float)Math.Clamp(remaining / 0.6, 0, 1));
    }
}
