using Arpg.Client;
using Fps.Client.Hud;
using Arpg.Client.World;
using Fps.Client.Enemies;
using Godot;
namespace Fps.Client;
public partial class FpsGame
{
    private GameAudio? _audio;
    private Audio.ActionSoundtrack? _actionMusic;
    // DEC-090. Follow the player even when backtracking. Weight height in the stacked halls.
    private string MusicSectionAt(Vector3 from)
    {
        if (_chapter is not null) return _chapter.Id;
        string section = "prison";
        float closest = float.PositiveInfinity;
        foreach (var room in _episode!.Rooms)
        {
            var w = room.Waypoint;
            var offset = _coords!.FromWorld(w[0], w[1], w[2]) - from;
            offset.Y *= 3;
            float distance = offset.LengthSquared();
            if (distance >= closest) continue;
            closest = distance;
            section = room.MusicSection;
        }
        return section;
    }
    private void OpenAudio()
    {
        if(_audio is not null)return;
        string path=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(_worldPath!)!,"..","..","packs","fps-ui"));
        var pack=RegionPack.Open(path,out _);if(pack is null||!pack.Has("data/vanilla/audio"))return;
        _audio=new GameAudio{ProcessMode=ProcessModeEnum.Always};AddChild(_audio);_audio.Initialize(pack,Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","_work",_fixture?"qa-profiles":"profiles","fps-interface"));
        _audio.GameplayActive=()=>!GetTree().Paused && (_fixture || HasStarted);
        _audio.VoiceKey=VoiceKey;
    }
    private void InitializeSound()
    {
        OpenAudio();
        if(_audio is null)return;
        if (_table is not null)
        {
        var modes=_table.Weapons.SelectMany(w=>w.Modes.Concat(w.ItemProfiles.SelectMany(p=>p.Modes)).Concat(w.Upgrades.SelectMany(u=>u.Modes))).ToArray();
        _audio.PrepareCues(modes.Select(m=>m.ImpactSoundKitId).Where(k=>k>0).Distinct());
        _audio.PrepareWeaponSounds(
            modes.SelectMany(m=>new[]{m.FireSoundKitId,m.LayerSoundKitId}).Where(k=>k>0),
            _table.Weapons.Where(w=>w.Family is "staff" or "wand").SelectMany(w=>w.Modes.Concat(w.ItemProfiles.SelectMany(p=>p.Modes)).Concat(w.Upgrades.SelectMany(u=>u.Modes))).Select(m=>m.FireSoundKitId));
        }
        PrepareBattleCalls();
        string area = _chapter?.Id switch
        {
            "northshire" => "Northshire Valley",
            "stormwind" => "Stormwind City",
            _ => _chapter?.Name ?? "Blackrock Depths"
        };
        _audio.SetContext(false, area, _chapter is null || _chapter.Hour is >= 6 and < 18);
        _actionMusic = new Audio.ActionSoundtrack { RequestedSection = _chapter?.Id ?? "prison" };
        AddChild(_actionMusic);
        bool scoreFixture = _fixture && OS.GetCmdlineUserArgs().Contains("--with-music");
        _actionMusic.Initialize(Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"),"..")),
            () => (HasStarted || scoreFixture) && !GetTree().Paused && _shell?.Page != "end");
    }
    private double _headMessageUntil;
    private void BindVoice(Enemy enemy)
    {
        double nextBlood=0;
        enemy.HeadshotLanded+=e=>
        {
            _audio?.HeadshotReaction();
            _crosshair?.HeadshotConfirm();double now=Time.GetTicksMsec()/1000.0;
            if(now>=_headMessageUntil){_messages?.Headshot();_headMessageUntil=now+.6;}
        };
        enemy.HitPresented+=(e,hit)=>
        {
            if(e.Row.Entry is 9025 or 8909 or 8910 or 8911 || _fxRoot!.GetChildCount()>128)return;
            double now=Time.GetTicksMsec()/1000.0;
            if(now<nextBlood)return; // One spray per pellet burst/target, bounded at rapid bow cadence.
            nextBlood=now+.06;
            bool physical=hit.Mode?.Physical==true;
            string role=e.Row.Entry is 8925 or 8926 or 8928 or 8932 or 8933?"blood-green":"blood-red";
            if(_ui?.Texture(role) is {} texture){var blood=new World.BloodHit(texture,hit.Direction,physical);_fxRoot.AddChild(blood);blood.GlobalPosition=hit.Point+hit.Normal*.08f;}
        };
        enemy.TellStarted+=e=>_audio?.CreatureVoice(e.DisplayId,"attack",e.GlobalPosition,e.Id);
        enemy.Cue+=(e,kit)=>_audio?.SourceCue((uint)kit,e.GlobalPosition+Vector3.Up,e.Id);
        enemy.Fired+=e=>{if(e.Brain.CurrentAttack.Signature==Fps.Core.Enemies.SpellForm.Pack)_audio?.CreatureVoice(SpectralHound.KennelDisplay,"attack",e.GlobalPosition,e.Id);};
        enemy.Died+=e=>_audio?.CreatureVoice(e.DisplayId,"death",e.GlobalPosition,e.Id);
        enemy.Vocal+= (e,role)=>_audio?.CreatureVoice(e.DisplayId,role,e.GlobalPosition,e.Id);
        enemy.BossWoke+=e=>_audio?.CreatureVoice(e.DisplayId,"aggro",e.GlobalPosition,e.Id);
    }
    // DEC-076: authored soundscape covers the audited prison footprint, with a soft edge.
    private float _ambientNext;
    private readonly Random _ambientRandom=new(76);
    private int _lastAmbientEnemy;
    private bool InPrison => _body is not null && _coords is not null && PrisonContains(_coords.ToWorld(_body.GlobalPosition));
    internal static bool PrisonContains(Vector3 wow) => wow.X is >=270 and <=555 && wow.Y is >=-215 and <=35 && wow.Z is >=-80 and <=-53;
    private void UpdateSoundscape(double delta)
    {
        if(_audio is null || _body is null)return;
        _audio.PrisonMix=InPrison;
        if(GetTree().Paused || (!_fixture && !HasStarted))return;
        _audio.HoundChase(_enemies.Where(e=>GodotObject.IsInstanceValid(e)&&!e.Dead&&e.Row.Entry is 8921 or 8922
            && e.Brain.State!=Fps.Core.Enemies.BrainState.Idle && e.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition)<35*35)
            .OrderBy(e=>e.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition)).Take(2).OrderBy(e=>e.Id)
            .Select(e=>(e.Id,e.DisplayId,e.GlobalPosition)).ToArray());
        _ambientNext-=(float)delta;
        if(_ambientNext>0)return;
        _ambientNext=1.4f+(float)_ambientRandom.NextDouble()*1.4f;
        var nearby=_enemies.Where(e=>GodotObject.IsInstanceValid(e)&&!e.Dead&&e.Id!=_lastAmbientEnemy && !(e.Row.Entry is 8921 or 8922 && e.Brain.State!=Fps.Core.Enemies.BrainState.Idle)
            && e.GlobalPosition.DistanceSquaredTo(_body.GlobalPosition)<35*35).ToArray();
        if(nearby.Length==0)return;
        var enemy=nearby[_ambientRandom.Next(nearby.Length)];
        if(_audio.CreatureAmbience(enemy.DisplayId,enemy.GlobalPosition,enemy.Id))_lastAmbientEnemy=enemy.Id;
    }
    public string VoiceKey {get;private set;}="human-male";
    public void SelectVoice(string race,string sex)
    {
        VoiceKey=race+"-"+sex;if(_audio is not null){_audio.VoiceKey=VoiceKey;if(_body is null)_audio.Greet();else _audio.PlayerVoice("hello",_body.GlobalPosition);}
        var config=new ConfigFile();config.SetValue("player","race",race);config.SetValue("player","sex",sex);
        if(!_fixture)config.Save(Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","_work","profiles","fps-voice.cfg"));
    }
}
