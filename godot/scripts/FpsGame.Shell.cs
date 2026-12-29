using Fps.Client.Hud;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    private FpsShell? _shell;
    public bool HasStarted {get;private set;}
    public float MusicVolume=>_audio?.Level("Music")??.65f;
    public float ActionMusicVolume=>_audio?.Level("ActionMusic")??.18f;
    // Held here as well: the title screen offers the options before there is a body to carry them.
    private float _sensitivity=.0025f,_fieldOfView=74;private bool _invertY;
    public float MouseSensitivity=>_body?.Sensitivity??_sensitivity;
    public float FieldOfView=>_body?.Camera.Fov??_fieldOfView;
    public bool InvertY=>_body?.InvertY??_invertY;
    public float SoundVolume=>_audio?.Level("Combat")??1;
    public int SpeedBoostPercent {get;private set;}=25;
    private string OptionsPath=>Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","_work","profiles","fps-options.cfg");
    private void InitializeShell()
    {
        if(_ui is null)return;
        OpenShell();
        if(!IsFixture&&_body is not null)
        {
            _body.Sensitivity=_sensitivity;_body.InvertY=_invertY;_body.Camera.Fov=_fieldOfView;
        }
        _body?.SetSpeedBoost(_fixture?0:SpeedBoostPercent);
        GD.Print($"[movement] shared boost {(_fixture?0:SpeedBoostPercent)}%; player {_body?.Tuning.GroundSpeed} yd/s; enemy combat/patrol/formation scaled together");
    }
    private void OpenShell()
    {
        if(_shell is not null)return;
        _shell=new FpsShell(this,_ui!);AddChild(_shell);
        var config=new ConfigFile();string path=Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","_work","profiles","fps-voice.cfg");
        if(config.Load(path)==Error.Ok)
        {
            VoiceKey=config.GetValue("player","race","human").AsString()+"-"+config.GetValue("player","sex","male").AsString();
            if(_audio is not null)_audio.VoiceKey=VoiceKey;
        }
        if(_fixture||config.Load(OptionsPath)!=Error.Ok)return;
        _sensitivity=Math.Clamp((float)config.GetValue("input","sensitivity",.0025).AsDouble(),.0005f,.01f);
        _invertY=config.GetValue("input","invertY",false).AsBool();
        _fieldOfView=Math.Clamp((float)config.GetValue("video","fov",74).AsDouble(),70,105);
        SpeedBoostPercent=Fps.Core.Movement.MovementTuning.NormalizeBoost(config.GetValue("movement","boostPercent",25).AsInt32());
    }
    public void PausePlay(){GetTree().Paused=true;Input.MouseMode=Input.MouseModeEnum.Visible;_shell?.Show("pause");_audio?.Cue("open");}
    public void ResumePlay(){if(!HasStarted)EpisodeSeconds=0;HasStarted=true;_shell?.Close();GetTree().Paused=false;Input.MouseMode=Input.MouseModeEnum.Captured;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled);_audio?.PlayerVoice("charge",_body!.GlobalPosition);}
    public void ShellClick()=>_audio?.Cue("click");
    public void SetMusic(float v)=>_audio?.SetLevel("Music",Math.Clamp(v,0,1));
    public void SetActionMusic(float v)=>_audio?.SetLevel("ActionMusic",Math.Clamp(v,0,1));
    public void SetSound(float v){_audio?.SetLevel("Combat",Math.Clamp(v,0,1));_audio?.SetLevel("UI",Math.Clamp(v,0,1));}
    public void SetSensitivity(float v){_sensitivity=v;if(_body is not null)_body.Sensitivity=v;SaveOptions();}
    public void SetFieldOfView(float v){_fieldOfView=v;if(_body is not null)_body.Camera.Fov=v;SaveOptions();}
    public void ToggleInvert(){_invertY=!InvertY;if(_body is not null)_body.InvertY=_invertY;SaveOptions();}
    public void SetSpeedBoost(int percent)
    {
        SpeedBoostPercent=Fps.Core.Movement.MovementTuning.NormalizeBoost(percent);
        _body?.SetSpeedBoost(SpeedBoostPercent);SaveOptions();
        GD.Print($"[movement] shared boost {SpeedBoostPercent}%; player {_body?.Tuning.GroundSpeed} yd/s");
    }
    private void SaveOptions()
    {
        if(_fixture)return;
        var c=new ConfigFile();c.SetValue("input","sensitivity",MouseSensitivity);c.SetValue("input","invertY",InvertY);c.SetValue("video","fov",FieldOfView);c.SetValue("movement","boostPercent",SpeedBoostPercent);Directory.CreateDirectory(Path.GetDirectoryName(OptionsPath)!);c.Save(OptionsPath);
    }
    public void CycleResolution()
    {
        var size=DisplayServer.WindowGetSize();var next=size.X<1920?new Vector2I(1920,1080):size.X<2560?new Vector2I(2560,1440):new Vector2I(1280,720);
        DisplayServer.WindowSetSize(next);
        // The UI uses a fixed 1080p design canvas; stretch it as a whole so changing resolution
        // during play never strands controls at their old pixel positions.
        GetTree().Root.ContentScaleSize=new Vector2I(1920,1080);GetTree().Root.ContentScaleMode=Window.ContentScaleModeEnum.CanvasItems;
    }
    public void ToggleFullscreen()=>DisplayServer.WindowSetMode(DisplayServer.WindowGetMode()==DisplayServer.WindowMode.Fullscreen?DisplayServer.WindowMode.Windowed:DisplayServer.WindowMode.Fullscreen);
}
