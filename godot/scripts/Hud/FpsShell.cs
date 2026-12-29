using Arpg.Client;
using Godot;
namespace Fps.Client.Hud;

/// <summary>DEC-051/HUD-08: glue art, source fonts and red FrameXML buttons; no default theme.</summary>
public partial class FpsShell : CanvasLayer
{
    private readonly FpsGame _game;private readonly UiArt _art;private Control? _root;
    public string Page {get;private set;}="";
    private readonly string[] _races={"human","orc","dwarf","nightelf","scourge","tauren","gnome","troll"};
    public FpsShell(FpsGame game,UiArt art){_game=game;_art=art;Layer=40;ProcessMode=ProcessModeEnum.Always;}
    public void Close(){ClearPage();DropScene();}
    private void ClearPage(){_root?.QueueFree();_root=null;Page="";}
    public void Show(string page)
    {
        ClearPage();Page=page;if(page=="main"){ShowTitle();return;}if(page!="options")DropScene();
        _root=new Control{MouseFilter=Control.MouseFilterEnum.Stop};_root.SetAnchorsPreset(Control.LayoutPreset.FullRect);AddChild(_root);
        Vector2 size=GetViewport().GetVisibleRect().Size;float u=size.Y/1080;
        var shade=new TextureRect{Texture=_art.Texture("dialog-background"),Size=size,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,Modulate=new Color(.25f,.25f,.25f,_scene is null?.94f:.45f)};_root.AddChild(shade);
        var panel=new FrameXmlPanel{Background=_art.Texture("dialog-background"),Border=_art.Texture("dialog-border"),Size=new Vector2(570,730)*u,Position=new Vector2(size.X/2-285*u,150*u)};_root.AddChild(panel);
        // HUD-08: the login scene already has a logo. Only allocate a second one for in-game menus.
        if (_scene is null)
            _root.AddChild(new TextureRect
            {
                Texture = _art.Texture("wow-logo"), Size = new Vector2(390, 170) * u,
                Position = new Vector2(size.X / 2 - 195 * u, 18 * u),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
            });
        Label Text(string value,float y,int pixels=28)
        {var l=new Label{Text=value,Position=new Vector2(25,y)*u,Size=new Vector2(520,50)*u,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};l.AddThemeFontOverride("font",_art.Font("friz"));l.AddThemeFontSizeOverride("font_size",(int)(pixels*u));l.AddThemeColorOverride("font_color",new Color(1,.82f,0));panel.AddChild(l);return l;}
        void Button(string text,float y,Action click,float x=65,float width=440)
        {
            var b=new Button{Text=text,Position=new Vector2(x,y)*u,Size=new Vector2(width,47)*u};
            foreach(var (state,role) in new[]{("normal","button-up"),("hover","button-up"),("pressed","button-down"),("focus","button-highlight")})
            {var box=new StyleBoxTexture{Texture=_art.Texture(role),RegionRect=new Rect2(0,0,80,23),TextureMarginLeft=8,TextureMarginRight=8,TextureMarginTop=5,TextureMarginBottom=5};b.AddThemeStyleboxOverride(state,box);}
            b.AddThemeFontOverride("font",_art.Font("friz"));b.AddThemeFontSizeOverride("font_size",(int)(23*u));b.AddThemeColorOverride("font_color",new Color(1,.82f,0));
            b.Pressed+=()=>{_game.ShellClick();click();};panel.AddChild(b);
        }
        Text(GameName,24,40);Text(page=="options"?"OPTIONS":page=="pause"?"PAUSED":(_game.Chapter?.Name ?? "Blackrock Depths").ToUpperInvariant(),81,26);
        if(page=="chapter-end")
        {
            Text(_game.NextChapterName is null?"THE CAMPAIGN IS WON":"THE ROAD IS OPEN",152,29);
            Text(_game.EpisodeTally,217,28).Size=new Vector2(520,280)*u;
            if(_game.NextChapterName is {} next)Button($"On to {next}",498,_game.GoOn);
            Button("Return to title",562,_game.ReturnToTitle);return;
        }
        if(page=="end")
        {
            Text("IMPERIAL SEAT — VICTORY",152,29);
            Text(_game.EpisodeTally,217,28).Size=new Vector2(520,280)*u;
            Button("Return to title",562,_game.ReturnToTitle);return;
        }
        if(page=="options")
        {
            Button($"BRD music: {_game.MusicVolume*100:0}%   +",142,()=>{_game.SetMusic(_game.MusicVolume>=.99f?0:_game.MusicVolume+.1f);Show("options");});
            Button($"Action music: {_game.ActionMusicVolume*100:0}%   +",195,()=>{_game.SetActionMusic(_game.ActionMusicVolume>=.49f?0:_game.ActionMusicVolume+.08f);Show("options");});
            Button($"Effects / voices: {_game.SoundVolume*100:0}%   +",248,()=>{_game.SetSound(_game.SoundVolume>=.99f?0:_game.SoundVolume+.1f);Show("options");});
            Button($"Sensitivity: {_game.MouseSensitivity:F4}   +",301,()=>{_game.SetSensitivity(_game.MouseSensitivity>=.005f?.001f:_game.MouseSensitivity+.0005f);Show("options");});
            Button($"Field of view: {_game.FieldOfView:0}   +",354,()=>{_game.SetFieldOfView(_game.FieldOfView>=105?70:_game.FieldOfView+5);Show("options");});
            Text($"Everyone's speed: +{_game.SpeedBoostPercent}%",407,22);
            Button("−",407,()=>{_game.SetSpeedBoost(_game.SpeedBoostPercent-5);Show("options");},65,55);
            Button("+",407,()=>{_game.SetSpeedBoost(_game.SpeedBoostPercent+5);Show("options");},450,55);
            Button($"Invert Y: {(_game.InvertY?"On":"Off")}",460,()=>{_game.ToggleInvert();Show("options");});
            Button($"Resolution: {DisplayServer.WindowGetSize().X} × {DisplayServer.WindowGetSize().Y}",513,()=>{_game.CycleResolution();Show("options");});
            Button("Toggle fullscreen",566,_game.ToggleFullscreen);Text("VSync enabled during play",616,20);Button("Back",666,()=>Show(_game.HasStarted?"pause":"main"));return;
        }
        string[] voice=_game.VoiceKey.Split('-');
        var portrait=new TextureRect{Texture=_art.RacePortrait(_game.VoiceKey),Position=new Vector2(240,130)*u,Size=new Vector2(90,90)*u,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};panel.AddChild(portrait);
        string raceName=RaceName(voice[0]);
        Button("Race: "+raceName,234,()=>{int index=Array.IndexOf(_races,voice[0]);_game.SelectVoice(_races[(index+1)%_races.Length],voice[1]);Show(page);});
        Button("Voice: "+System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(voice[1]),288,()=>{_game.SelectVoice(voice[0],voice[1]=="male"?"female":"male");Show(page);});
        Text("Cosmetic voice and portrait",334,18);
        Button("Resume",380,_game.ResumePlay);
        Button("Options",434,()=>Show("options"));
        Button("Restart episode",488,_game.RestartEpisode);
        Button("Return to title",542,_game.ReturnToTitle);
        Text("WASD · Mouse · 1–9 · E use · Space jump",606,19);
        Text("F9 restores your checkpoint · This session only",644,18);
    }
    public override void _UnhandledInput(InputEvent e)
    {if(_game.IsFixture || _game.EpisodeFinished)return;if(e is InputEventKey{Pressed:true,Echo:false,Keycode:Key.Escape}){if(!_game.HasStarted){if(Page=="options")Show("main");else return;}else if(Page.Length>0)_game.ResumePlay();else if(Page.Length==0)_game.PausePlay();GetViewport().SetInputAsHandled();}}
}
