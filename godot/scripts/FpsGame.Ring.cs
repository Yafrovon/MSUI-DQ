using System.Text.Json.Nodes;
using Fps.Core.Encounters;
using Fps.Core.Episode;
using Fps.Client.Enemies;
using Fps.Client.Hud;
using Godot;
namespace Fps.Client;

public partial class FpsGame
{
    private RingEvent? _ring;
    private Encounter? _ringDefinition;
    private Room? _ringRoom;
    private Node3D? _grimstone;
    private readonly List<Enemy> _ringMobs = new();
    private readonly List<Enemy> _ringChampions = new();
    private bool _ringAdvised;
    private readonly Dictionary<int,string> _ringTexts = new();
    public bool EpisodeFinished { get; private set; }
    public float EpisodeSeconds { get; private set; }
    public RingEvent? Ring => _ring;

    private void StageRing(Encounter definition, Room room)
    {
        _ringDefinition=definition;_ringRoom=room;
        _ring=new RingEvent(_run!.Seed,definition.SummonEntries,definition.Champions.Length);
        _grimstone=_creatures!.Instantiate(9329);AddChild(_grimstone);
        _grimstone.GlobalPosition=_coords!.FromWorld(625.559f,-205.618f,-52.735f);
        _grimstone.Rotation=new Vector3(0,World.RegionCoords.YawFromFacing(2.609f)+Mathf.Pi/2,0);
        CreatureVisual.Play(_grimstone,"Stand",true);
        string path=Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","data","vmangos","brd","texts.json");
        foreach(var text in JsonNode.Parse(File.ReadAllText(path))!.AsArray())
            _ringTexts[text!["entry"]!.GetValue<int>()]=text["male_text"]!.GetValue<string>();
        SetRingGate(15309,true);SetRingGate(18280,false);SetRingGate(15332,false);SetRingGate(15295,false);
    }

    private void SetRingGate(int guid,bool open)
    {
        if (_stage is null || !_stage.Doors.TryGetValue(guid,out var door)) return;
        door.Locked=true;if(open)door.OpenDoor();else door.CloseDoor();
    }
    private void ResetRing()
    {
        if (_ring is null || _ring.State == RingState.Dormant) return;
        foreach(var e in _ringMobs.ToArray()) if(GodotObject.IsInstanceValid(e)) RemoveEnemy(e);
        _ringMobs.Clear();
        foreach(var champion in _ringChampions) if(GodotObject.IsInstanceValid(champion)) RemoveEnemy(champion);
        _ringChampions.Clear();_arenas.RemoveAll(a=>a.encounter.Key=="ring-of-law");_arenasLocked.Remove("ring-of-law");
        _ring.Reset();SetRingGate(15309,true);SetRingGate(18280,false);SetRingGate(15332,false);SetRingGate(15295,false);
        if(_grimstone is not null)_grimstone.Visible=true;
        GD.Print("[ring] reset all summons and champion after death");
    }
    private void TickRing(float dt)
    {
        if(_ring is null || _body is null)return;
        if(_ring.State==RingState.Dormant)
        {
            Vector3 center=_stage!.WorldToRegion(_ringRoom!.Waypoint);
            float away=_body.GlobalPosition.DistanceTo(center);
            if(_run!.Defeated("ring-of-law") || Math.Abs(_body.GlobalPosition.Y-center.Y)>4 || away>70)return;
            // DEC-093. As in the source, stepping inside starts it. Nothing else gates it: the prison's three weapons are advice.
            if(!_ringAdvised)
            {
                _ringAdvised=true;
                string[] armed=new[]{"gerstahn","roccor","grebmar"}.Where(k=>!_run.Defeated(k)).Select(k=>_encounters[k].Name).ToArray();
                if(armed.Length>0)Message($"Two champions fight together in the Ring. You could still take a weapon from {string.Join(" and ",armed)}.",HudMessages.Info);
            }
            // Inside means past the entrance gate that is about to fall, never merely near it.
            if(away>32 || _stage.Doors.TryGetValue(15309,out var entrance) && GateSide(entrance,center,_body.GlobalPosition)<2.5f)return;
            _ring.Begin();SetRingGate(15309,false);
            GD.Print($"[ring] event starts; champions {string.Join(" + ",_ring.Champions.Select(i=>_ringDefinition!.Champions[i].Name))}");
        }
        int living=_ringMobs.Count(e=>GodotObject.IsInstanceValid(e)&&!e.Dead);
        foreach(var cue in _ring.Step(dt,living,_ringChampions.Count(c=>!GodotObject.IsInstanceValid(c)||c.Dead)))
        {
            GD.Print($"[ring] {_ring.Elapsed:F1}: {cue.Action} {cue.Value}");
            switch(cue.Action)
            {
                case RingAction.Say:
                    _audio?.Broadcast(cue.Value,_grimstone!.GlobalPosition);
                    if(_ringTexts.TryGetValue(cue.Value,out var words))Message("High Justice Grimstone: "+words,HudMessages.Error);
                    if(_grimstone is not null)CreatureVisual.Play(_grimstone,"EmoteTalk",false,restart:true);
                    break;
                case RingAction.OpenMobGate:SetRingGate(18280,true);break;
                case RingAction.Summon:
                    var row=_roster!.ByEntry(cue.Value)!;
                    var mob=SpawnEnemy(row,_coords!.FromWorld(608.960f,-235.322f,-53.907f)+Vector3.Up*.2f,2300+_ringMobs.Count);
                    mob.Alert();_ringMobs.Add(mob);break;
                case RingAction.SummonChampion:
                    SetRingGate(18280,false);SetRingGate(15332,true);
                    SpawnBoss(_ringDefinition!.Champions[cue.Value],_ringRoom!,_coords!.FromWorld(644.300f,-175.989f,-53.739f),0);
                    var champion=_boss!;
                    _ringChampions.Add(champion);
                    champion.SpawnPoint=_stage!.WorldToRegion(_ringRoom!.Waypoint); // source script's arena home, not the summon tunnel.
                    champion.Brain.Alert();
                    _arenasLocked.Add("ring-of-law"); // the event already closed the entrance.
                    break;
                case RingAction.Complete:
                    SetRingGate(15332,false);SetRingGate(15309,true);SetRingGate(15295,true);
                    _stage!.Doors[15309].Locked=false;
                    Message("The gates are open. Climb to the Monument of Franclorn Forgewright.", HudMessages.Pickup);
                    RequestCheckpoint();
                    break;
            }
        }
    }
    private void FinishEpisode()
    {
        if(EpisodeFinished || _run is null)return;
        EpisodeFinished=true;_body!.InputEnabled=false;_rig!.Scripted=true;_rig.ScriptedInput=Fps.Core.Weapons.ArsenalInput.None;
        Input.MouseMode=Input.MouseModeEnum.Visible;
        int total=_episode!.Rooms.Sum(r=>r.Spawns.Length)+_episode.Rooms.Count(r=>r.Encounter!=null)+8, secrets=_episode.Gates(_pickups!).secrets;
        EpisodeTally=$"KILLS  {_run.Kills} / {total}   {_run.Kills*100/Math.Max(1,total)}%\n\nSECRETS  {_run.SecretsFound} / {secrets}   {_run.SecretsFound*100/Math.Max(1,secrets)}%\n\nTIME  {(int)EpisodeSeconds/60}:{(int)EpisodeSeconds%60:00}";
        if(!IsFixture)GetTree().Paused=true;
        _shell?.Show("end");_audio?.PlayerVoice("cheer",_body.GlobalPosition);
        GD.Print($"[episode] complete {EpisodeSeconds:F1}s kills {_run.Kills} secrets {_run.SecretsFound}");
    }
    public string EpisodeTally {get;private set;}="";
}
