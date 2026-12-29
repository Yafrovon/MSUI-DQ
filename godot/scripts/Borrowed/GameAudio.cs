// Source: SuperUI-ARPG/godot/scripts/GameAudio.cs; copied for PIPE-02. FPS voice extension follows.
using Godot;
using System.Text.Json.Nodes;
using Arpg.Client.World;

namespace Arpg.Client;

/// <summary>Persistent, bounded music transport and UI voices using locally compiled client audio.</summary>
public partial class GameAudio : Node
{
    public const string MusicBus = "Music", CombatBus = "Combat", UiBus = "UI", ActionMusicBus = "ActionMusic";
    public const string PlayerSpellBus = "PlayerSpells";
    private readonly HashSet<uint> _spellWeaponKits = new();
    // DEC-096. What is audible of a kit: where its body starts, and the trim that puts it beside the others.
    private readonly Dictionary<string, (float Start, float Gain)> _weaponShape = new();
    public float LastWeaponStart { get; private set; }
    public float LastWeaponGain { get; private set; }
    public float CombatPeakDb => AudioServer.GetBusPeakVolumeLeftDb(AudioServer.GetBusIndex(CombatBus),0);
    public int SourceCueCount { get; private set; }
    public int WeaponSoundCount { get; private set; }
    public uint LastWeaponKit { get; private set; }
    public string LastWeaponAsset { get; private set; } = "";
    public int ActiveWeaponSounds => _weaponFire.Count(v=>v.Playing)+(_weaponChannel.Playing?1:0);
    public float SpellPeakDb => AudioServer.GetBusPeakVolumeLeftDb(AudioServer.GetBusIndex(PlayerSpellBus),0);
    private RegionPack _pack = null!;
    private JsonObject? _data;
    private readonly AudioStreamPlayer[] _music = [new(), new()];
    private readonly AudioStreamPlayer[] _ui = [new(), new(), new(), new()];
    private readonly AudioStreamPlayer[] _weaponFire = Enumerable.Range(0, 8).Select(_ => new AudioStreamPlayer()).ToArray();
    private readonly AudioStreamPlayer _weaponChannel = new();
    // DEC-076 / PRES-04: dedicated listener-relative player speech and continuous source prison bed.
    private readonly AudioStreamPlayer _playerSpeech=new(), _prison=new();
    private readonly AudioStreamPlayer3D _battleCall = new() { Bus = CombatBus, UnitSize = 22, MaxDistance = 65 };
    private int _speaker;
    public Func<bool> GameplayActive {get;set;}=()=>true;
    public bool PrisonMix {get;set;}
    public bool LocalScore { get; set; }
    private float _zoneDuck;
    private float _prisonGain;
    private double _pickupVoiceUntil;
    private float _prisonSourceGain=1;
    private string _lastPlayerAsset="";
    private readonly Dictionary<uint,string> _lastVocalAsset=new();
    private readonly Dictionary<ulong,int> _vocalOwners=new();
    public int PickupVoiceCount {get;private set;}
    public int HeadshotVoiceCount {get;private set;}
    public int AmbientVoiceCount {get;private set;}
    public bool PrisonPlaying=>_prison.Playing;
    private uint _channelKit;
    private double _channelUntil;
    private int _weaponFireIndex;
    private readonly HashSet<uint> _loggedWeaponKits = new();
    private readonly Dictionary<string, AudioStream> _uiCache = new();
    private readonly Dictionary<string, float> _levels = new() { ["Master"] = 1, [MusicBus] = .65f, [CombatBus] = 1, [UiBus] = .8f, [ActionMusicBus] = .56f };
    private string _preferences = "", _context = "", _lastTrack = "";
    private int _active, _uiIndex;
    private uint _kit;
    private float _fade = 1, _incomingGain = 1, _outgoingGain = 1;
    private bool _login;
    private string? _pendingCue;
    private readonly AudioStreamPlayer3D[] _vocals=Enumerable.Range(0,16).Select(_=>new AudioStreamPlayer3D()).ToArray();
    private readonly Dictionary<string,double> _vocalCooldown=new();
    private int _vocalIndex;
    private readonly AudioStreamPlayer3D[] _hounds=[new(),new()];
    private readonly int[] _houndOwners=new int[2];
    private readonly double[] _houndNext=new double[2];
    private readonly string[] _houndLast=["",""];
    public int HoundSnarls {get;private set;}
    public int ActiveHoundVoices=>_hounds.Count(v=>v.Playing);
    public HashSet<string> HoundVariants {get;}=new();
    public string VoiceKey { get; set; }="human-male";
    public int VocalCount {get;private set;}
    public string CurrentTrack { get; private set; } = "";
    public int CueCount { get; private set; }
    public string LastCue { get; private set; } = "";
    public string LastCueAsset { get; private set; } = "";
    public bool MusicPlaying => _music[_active].Playing;
    public double MusicPosition => _music[_active].GetPlaybackPosition();

    public void Initialize(RegionPack pack, string profilePath)
    {
        _pack = pack; _preferences = profilePath + ".audio.cfg";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_preferences))!);
        foreach (string bus in new[] { MusicBus, CombatBus, UiBus, ActionMusicBus })
            if (AudioServer.GetBusIndex(bus) < 0) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, bus); AudioServer.SetBusSend(i, "Master"); }
        // DEC-110: overlapping hits and tails can exceed full scale even after trimming the trigger.
        // Buses survive scene reloads. Install one ceiling, with no makeup gain.
        int combat = AudioServer.GetBusIndex(CombatBus);
        if (!Enumerable.Range(0, AudioServer.GetBusEffectCount(combat)).Any(i => AudioServer.GetBusEffect(combat, i) is AudioEffectHardLimiter))
            AudioServer.AddBusEffect(combat, new AudioEffectHardLimiter { PreGainDb = 0, CeilingDb = -1 });
        if (AudioServer.GetBusIndex(PlayerSpellBus)<0)
        {
            AudioServer.AddBus();int i=AudioServer.BusCount-1;
            AudioServer.SetBusName(i,PlayerSpellBus);AudioServer.SetBusSend(i,CombatBus);
            // DEC-084: retain elemental transients while lifting quiet source casts over the music.
            AudioServer.AddBusEffect(i,new AudioEffectCompressor { Threshold=-18, Ratio=3, Gain=5, AttackUs=100, ReleaseMs=80 });
        }
        var config = new ConfigFile();
        if (config.Load(_preferences) == Error.Ok)
            foreach (string bus in _levels.Keys.ToArray()) _levels[bus] = Clamp((float)config.GetValue("volume", bus, _levels[bus]).AsDouble());
        foreach (var level in _levels) ApplyLevel(level.Key, level.Value);
        foreach (var voice in _music) { voice.Bus = MusicBus; AddChild(voice); }
        foreach (var voice in _ui) { voice.Bus = UiBus; AddChild(voice); }
        foreach (var voice in _weaponFire) { voice.Bus = CombatBus; AddChild(voice); }
        _weaponChannel.Bus = CombatBus; AddChild(_weaponChannel);
        _playerSpeech.Bus=CombatBus;AddChild(_playerSpeech);AddChild(_battleCall);
        _prison.Bus=MusicBus;_prison.VolumeDb=-80;AddChild(_prison);
        foreach (var voice in _vocals) { voice.Bus=CombatBus;voice.MaxDistance=55;voice.UnitSize=10;AddChild(voice); }
        foreach(var voice in _hounds){voice.Bus=CombatBus;voice.MaxDistance=45;voice.UnitSize=12;AddChild(voice);}
        if (pack.Has("data/vanilla/audio")) _data = pack.ReadJson("data/vanilla/audio");
        else GD.PushWarning("Game music/UI cues need tools/build-audio.ps1.");
        uint prisonKit=_data?["cues"]?["prison-ambience"]?.GetValue<uint>()??0;
        var prison=Pick(prisonKit);
        _prison.Stream=prison.Asset.Length>0?Load(prison.Asset):null;
        _prisonSourceGain=prison.Volume;
        if(_prison.Stream is AudioStreamWav wav){wav.LoopMode=AudioStreamWav.LoopModeEnum.Forward;wav.LoopBegin=0;wav.LoopEnd=(int)Math.Round(wav.GetLength()*wav.MixRate);}
        GD.Print($"[prison-audio] source kit {prisonKit}, {prison.Asset}, {_prison.Stream?.GetLength():F2}s; continuous prison bed");
        // Prewarm all creature and player voices before a dense room can request them.
        foreach(var section in new[]{"creatures","players"})
            if(_data?[section] is JsonObject mappings)
                foreach(var mapping in mappings)if(mapping.Value is JsonObject roles)
                    foreach(var role in roles)PrepareKit(role.Value?.GetValue<uint>()??0);
        if(_data?["emotes"] is JsonObject emotes)
            foreach(var emote in emotes)if(emote.Key.EndsWith("-cheer")||emote.Key.EndsWith("-thank")||emote.Key.EndsWith("-congratulate"))PrepareKit(emote.Value!.GetValue<uint>());
    }


    public object Diagnostics() => new { CurrentTrack, MusicPlaying, MusicPosition, CueCount,
        HeadshotVoiceCount, HoundSnarls, ActiveHoundVoices, houndVariants=HoundVariants, PrisonPlaying, PrisonMix, prisonGain=_prisonGain, prisonSeconds=_prison.Stream?.GetLength(), PickupVoiceCount, AmbientVoiceCount,
        musicVoices = _music.Count(x => x.Playing), uiVoices = _ui.Count(x => x.Playing), levels = _levels,
        peakDb = AudioServer.GetBusPeakVolumeLeftDb(AudioServer.GetBusIndex(MusicBus), 0) };

    private uint PlayerKit(string role)=>_data?["players"]?[VoiceKey]?[role]?.GetValue<uint>() is uint kit && kit!=0
        ?kit:_data?["emotes"]?[$"{VoiceKey}-{role}"]?.GetValue<uint>()??0;
    public void PickupReaction(bool weapon,bool usefulHealth)
    {
        if(!weapon&&!usefulHealth)return;
        double now=Time.GetTicksMsec()/1000.0;
        if(now<_pickupVoiceUntil || _playerSpeech.Playing || _battleCall.Playing)return;
        uint kit=PlayerKit(weapon?"cheer":"thank");
        if(kit==0)return;
        var selected=Pick(kit,_lastPlayerAsset);
        if(!_uiCache.TryGetValue(selected.Asset,out var stream))return;
        _playerSpeech.Stream=stream;_playerSpeech.VolumeDb=-2+Mathf.LinearToDb(Math.Max(.001f,selected.Volume));
        _playerSpeech.Play();_lastPlayerAsset=selected.Asset;_pickupVoiceUntil=now+8;PickupVoiceCount++;
    }
    public bool HeadshotReaction()
    {
        double now=Time.GetTicksMsec()/1000.0;
        if(now<_pickupVoiceUntil || _playerSpeech.Playing || _battleCall.Playing)return false;
        uint kit=PlayerKit("congratulate");if(kit==0)kit=PlayerKit("cheer");
        var selected=Pick(kit,_lastPlayerAsset);
        if(!_uiCache.TryGetValue(selected.Asset,out var stream))return false;
        _playerSpeech.Stream=stream;_playerSpeech.VolumeDb=-2+Mathf.LinearToDb(Math.Max(.001f,selected.Volume));
        _playerSpeech.Play();_lastPlayerAsset=selected.Asset;_pickupVoiceUntil=now+6;HeadshotVoiceCount++;return true;
    }
    public object AuditHeadshotVoices()
    {
        var rows=new List<object>();
        foreach(string race in new[]{"human","orc","dwarf","nightelf","scourge","tauren","gnome","troll"})foreach(string sex in new[]{"male","female"})
        {
            string key=race+"-"+sex;uint kit=_data?["emotes"]?[key+"-congratulate"]?.GetValue<uint>()??0;
            var variants=_data?["kits"]?[kit.ToString()]?["variants"]?.AsArray();
            if(variants is null || variants.Count==0)throw new InvalidDataException("Missing headshot voice: "+key);
            foreach(var v in variants)if(!_uiCache.TryGetValue(v!["asset"]!.GetValue<string>(),out var stream)||stream.GetLength()<=0)throw new InvalidDataException("Undecoded headshot voice: "+key);
            rows.Add(new{key,kit,variants=variants.Count});
        }
        return rows;
    }
    private void PrepareKit(uint kit)
    {
        if(_data?["kits"]?[kit.ToString()]?["variants"] is not JsonArray variants)return;
        foreach(var variant in variants)
        {
            string asset=variant!["asset"]!.GetValue<string>();
            if(!_uiCache.ContainsKey(asset) && Load(asset) is {} stream)_uiCache[asset]=stream;
        }
    }
    /// <summary>DEC-095. Decode boss cues before a fight asks for them.</summary>
    public void PrepareCues(IEnumerable<int> kits)
    {
        foreach(int kit in kits.Where(k=>k>0).Distinct())
        {
            PrepareKit((uint)kit);
            if(Pick((uint)kit).Asset.Length==0)GD.PushError($"[audio] boss cue kit {kit} is not in the fps-ui pack");
        }
    }
    /// <summary>DEC-103. The chosen voice answers on the title screen, where there is no world to stand in.</summary>
    public void Greet()
    {
        uint kit=PlayerKit("hello");if(kit==0)return;
        PrepareKit(kit);var selected=Pick(kit,_lastPlayerAsset);
        if(!_uiCache.TryGetValue(selected.Asset,out var stream))return;
        _playerSpeech.Stream=stream;_playerSpeech.VolumeDb=-2+Mathf.LinearToDb(Math.Max(.001f,selected.Volume));
        _playerSpeech.Play();_lastPlayerAsset=selected.Asset;
    }
    public void PlayerVoice(string role,Vector3 position)
    {
        if(role=="attack" && _playerSpeech.Playing)return;
        if(role=="death")_playerSpeech.Stop();
        uint kit=_data?["players"]?[VoiceKey]?[role]?.GetValue<uint>()??0;
        if(kit==0)kit=_data?["emotes"]?[$"{VoiceKey}-{role}"]?.GetValue<uint>()??0;
        Vocal(kit,position,$"player:{VoiceKey}:{role}",role=="pain"?1.2:3);
    }
    public void PrepareWeaponSounds(IEnumerable<int> kits, IEnumerable<int>? spellKits=null)
    {
        if(spellKits is not null)foreach(int id in spellKits)_spellWeaponKits.Add((uint)id);
        foreach (int kit in kits.Distinct().Where(k => k > 0))
        {
            var variants = _data?["kits"]?[kit.ToString()]?["variants"]?.AsArray();
            if (variants is null || variants.Count == 0) throw new InvalidDataException($"Missing weapon firing sound kit {kit}");
            foreach (var variant in variants)
            {
                string asset = variant!["asset"]!.GetValue<string>();
                if (!_uiCache.ContainsKey(asset)) _uiCache[asset] = Load(asset) ?? throw new InvalidDataException("Cannot decode " + asset);
                float kitVolume = _data!["kits"]![kit.ToString()]!["volume"]!.GetValue<float>();
                if (_weaponShape.ContainsKey(asset)) continue;
                _weaponShape[asset] = Shape(_uiCache[asset], kitVolume, _spellWeaponKits.Contains((uint)kit) ? -15f : -13f);
                if (_weaponShape[asset].Start <= 0f) _uiCache[asset] = LeadIn(_uiCache[asset]);
            }
        }
    }

    /// <summary>DEC-096. Several source casts swell for 100-250 ms before anything is heard, which at a wand's rate is
    /// silence. Find the first 10 ms window within 10 dB of the loudest and begin just ahead of it; then level the
    /// loudest quarter second, bounded so nothing is crushed or lifted out of its own character.</summary>
    internal static (float Start, float Gain) Shape(AudioStream stream, float volume, float targetDb)
    {
        if (stream is not AudioStreamWav { Format: AudioStreamWav.FormatEnum.Format16Bits } wav) return (0f, 0f);
        byte[] data = wav.Data;
        int channels = wav.Stereo ? 2 : 1, frames = data.Length / 2 / channels, window = Math.Max(1, wav.MixRate / 100);
        int count = frames / window;
        if (count < 3) return (0f, 0f);
        var energy = new double[count];
        double top = 0;
        for (int w = 0; w < count; w++)
        {
            double sum = 0;
            for (int i = w * window; i < (w + 1) * window; i++)
            {
                double s = BitConverter.ToInt16(data, i * channels * 2) / 32768.0;
                if (channels == 2) s = (s + BitConverter.ToInt16(data, i * channels * 2 + 2) / 32768.0) * .5;
                sum += s * s;
            }
            energy[w] = sum / window;
            top = Math.Max(top, energy[w]);
        }
        if (top <= 1e-9) return (0f, 0f);
        int onset = Array.FindIndex(energy, e => e >= top * .1);
        float start = onset > 6 ? (onset - 2.5f) * .01f : 0f;
        int span = Math.Min(25, count);
        double loudest = 0, running = 0;
        for (int w = 0; w < count; w++)
        {
            running += energy[w];
            if (w >= span) running -= energy[w - span];
            if (w >= span - 1) loudest = Math.Max(loudest, running / span);
        }
        float level = (float)(10 * Math.Log10(Math.Max(1e-9, loudest))) + Mathf.LinearToDb(Math.Max(.001f, volume));
        return (start, Math.Clamp(targetDb - level, -4f, 9f)); // the bow's short twang is the quietest source kit by 9 dB.
    }

    /// <summary>DEC-096. The mixer ramps a new voice up over its first 512-frame buffer. A bowstring is over by then, and
    /// lost 16 dB to it. Twelve silent milliseconds let the ramp finish before the attack.</summary>
    private static AudioStream LeadIn(AudioStream stream)
    {
        if (stream is not AudioStreamWav { Format: AudioStreamWav.FormatEnum.Format16Bits } wav) return stream;
        int silent = (int)(wav.MixRate * .012f) * (wav.Stereo ? 4 : 2);
        byte[] data = wav.Data, padded = new byte[silent + data.Length];
        data.CopyTo(padded, silent);
        return new AudioStreamWav { Format = wav.Format, MixRate = wav.MixRate, Stereo = wav.Stereo, Data = padded };
    }

    /// <summary>DEC-096. Every prepared weapon variant's start and trim, for the ledger and the fixture.</summary>
    public object WeaponShapes() => _weaponShape.OrderBy(s => s.Key).Select(s => new { asset = s.Key, startSeconds = MathF.Round(s.Value.Start, 3), gainDb = MathF.Round(s.Value.Gain, 1) }).ToArray();

    /// <summary>DEC-095. A SoundEntries cue at a creature, layered over its own voice.</summary>
    public void SourceCue(uint kit, Vector3 position, int instance)
    {
        if (Vocal(kit, position, $"cue:{instance}:{kit}", .5, instance: instance)) SourceCueCount++;
    }

    // DEC-069: the player's firing cue is immediate and listener-relative, separate from impact audio.
    // DEC-101: a layer sits under the shot and is not counted as one.
    public void WeaponLayer(uint kit, float trimDb = 0) => WeaponFire(kit, -4f + trimDb, layer: true);
    public void WeaponFire(uint kit, float trimDb = 0, bool layer = false)
    {
        var selected = Pick(kit);
        if (selected.Asset.Length == 0 || !_uiCache.TryGetValue(selected.Asset, out var stream)) return;
        var voice = _weaponFire[_weaponFireIndex++ % _weaponFire.Length];
        bool spell = _spellWeaponKits.Contains(kit);
        voice.Bus = spell ? PlayerSpellBus : CombatBus;
        voice.Stream = stream;
        var shape = _weaponShape.GetValueOrDefault(selected.Asset);
        voice.VolumeDb = trimDb + (spell ? 0 : -3) + shape.Gain + Mathf.LinearToDb(Math.Max(.001f, selected.Volume));
        voice.Play(shape.Start);
        if (layer) return;
        LastWeaponStart = shape.Start; LastWeaponGain = shape.Gain;
        WeaponSoundCount++;LastWeaponKit=kit;LastWeaponAsset=selected.Asset;
        if (_loggedWeaponKits.Add(kit)) GD.Print($"[weapon-fire] immediate source kit {kit}, {selected.Asset}");
    }
    // DEC-071: one channel voice, never a fresh stacked cast sound for every visual pulse.
    public void WeaponChannel(uint kit)
    {
        _channelUntil = Time.GetTicksMsec() / 1000.0 + .1;
        if (_channelKit == kit && _weaponChannel.Playing) return;
        var selected = Pick(kit);
        if (!_uiCache.TryGetValue(selected.Asset, out var stream)) return;
        _channelKit = kit;
        bool spell = _spellWeaponKits.Contains(kit);
        _weaponChannel.Bus = spell ? PlayerSpellBus : CombatBus;
        _weaponChannel.Stream = stream;
        var shape = _weaponShape.GetValueOrDefault(selected.Asset);
        _weaponChannel.VolumeDb = (spell ? 0 : -3) + shape.Gain + Mathf.LinearToDb(Math.Max(.001f, selected.Volume));
        _weaponChannel.Play(shape.Start);
        LastWeaponStart = shape.Start; LastWeaponGain = shape.Gain;
        WeaponSoundCount++;LastWeaponKit=kit;LastWeaponAsset=selected.Asset;
    }
    // DEC-079: two nearest pursuing hounds use the five real attack/snarl variants with short gaps.
    public void HoundChase(IReadOnlyList<(int id,int display,Vector3 position)> nearby)
    {
        double now=Time.GetTicksMsec()/1000.0;
        for(int i=0;i<_hounds.Length;i++)
        {
            var voice=_hounds[i];
            if(i>=nearby.Count){voice.Stop();_houndOwners[i]=0;continue;}
            var hound=nearby[i];
            if(_houndOwners[i]!=hound.id){voice.Stop();_houndOwners[i]=hound.id;_houndNext[i]=now+i*.15;}
            voice.GlobalPosition=hound.position;
            if(voice.Playing || now<_houndNext[i])continue;
            uint kit=_data?["creatures"]?[hound.display.ToString()]?["attack"]?.GetValue<uint>()??0;
            var selected=Pick(kit,_houndLast[i]);
            if(!_uiCache.TryGetValue(selected.Asset,out var stream))continue;
            voice.Stream=stream;voice.VolumeDb=Mathf.LinearToDb(Math.Max(.001f,selected.Volume));voice.Play();
            _houndNext[i]=now+stream.GetLength()+.1;
            _houndLast[i]=selected.Asset;HoundVariants.Add(selected.Asset);HoundSnarls++;
        }
    }
    // DEC-111. Only preselected variants, so a faction-specific cheer cannot slip into a fight.
    public bool PrepareBattleCall(string variant)
    {
        string asset = "audio/vanilla/game/" + variant;
        if (_uiCache.ContainsKey(asset)) return true;
        if (Load(asset) is not { } stream || stream.GetLength() <= 0) return false;
        _uiCache.Add(asset, stream);
        return true;
    }

    public void StopBattleCall() => _battleCall.Stop();
    public bool Speak(string variant, float pitch, Vector3 position, int instance, bool boss)
    {
        if (!_uiCache.TryGetValue("audio/vanilla/game/" + variant, out var stream)) return false;
        if (!boss && (_battleCall.Playing || _playerSpeech.Playing)) return false;
        if (boss) _playerSpeech.Stop();
        _speaker = instance;
        _battleCall.Stop();
        _battleCall.GlobalPosition = position;
        _battleCall.PitchScale = pitch;
        _battleCall.Stream = stream;
        _battleCall.Play();
        return true;
    }

    public void CreatureVoice(int display,string role,Vector3 position,int instance)
    {
        if (_battleCall.Playing && _speaker == instance)
        {
            if (role != "death") return;
            _battleCall.Stop();
        }
        if(role=="attack" && _houndOwners.Contains(instance))return;
        Vocal(_data?["creatures"]?[display.ToString()]?[role]?.GetValue<uint>()??0,position,$"{instance}:{role}",role=="attack"?2:1,instance:instance);
    }
    public bool CreatureAmbience(int display,Vector3 position,int instance)
    {
        if(_vocals.Count(v=>v.Playing)>=6 || _vocals.Any(v=>v.Playing&&_vocalOwners.GetValueOrDefault(v.GetInstanceId())==instance))return false;
        uint kit=0;
        foreach(string role in new[]{"idle","alert","aggro","attack"})
        {kit=_data?["creatures"]?[display.ToString()]?[role]?.GetValue<uint>()??0;if(kit!=0)break;}
        if(!Vocal(kit,position,$"ambient:{instance}",6,ambient:true,instance:instance))return false;
        AmbientVoiceCount++;return true;
    }
    public void Broadcast(int textId,Vector3 position)
        =>Vocal(_data?["broadcasts"]?[textId.ToString()]?.GetValue<uint>()??0,position,$"broadcast:{textId}",1);
    private bool Vocal(uint kit,Vector3 position,string key,double cooldown,bool ambient=false,int instance=0)
    {
        double now=Time.GetTicksMsec()/1000.0;
        if(kit==0 || now<_vocalCooldown.GetValueOrDefault(key))return false;
        var selected=Pick(kit,_lastVocalAsset.GetValueOrDefault(kit));if(selected.Asset.Length==0)return false;
        if(!_uiCache.TryGetValue(selected.Asset,out var stream) && Load(selected.Asset) is {} loaded)_uiCache[selected.Asset]=stream=loaded;
        if(stream is null)return false;
        var voice=_vocals.FirstOrDefault(v=>!v.Playing);
        if(voice is null){if(ambient)return false;voice=_vocals[_vocalIndex++%_vocals.Length];}
        voice.GlobalPosition=position;voice.Stream=stream;
        _vocalOwners[voice.GetInstanceId()]=instance;
        _lastVocalAsset[kit]=selected.Asset;
        voice.VolumeDb=(ambient?-6:-3)+Mathf.LinearToDb(Math.Max(.001f,selected.Volume));voice.Play();
        _vocalCooldown[key]=now+cooldown;VocalCount++;return true;
    }
    public void AuditDecoding(string output)
    {
        var results = new List<object>();
        foreach (var asset in _pack.Manifest.Assets.Where(x => x.MediaType.StartsWith("audio/")))
        {
            using var stream = Load(asset.Id);
            double seconds = stream?.GetLength() ?? 0;
            if (seconds <= 0 || !double.IsFinite(seconds)) throw new InvalidDataException("Audio decode failed: " + asset.Id);
            results.Add(new { asset.Id, seconds });
        }
        File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(new { passed = true, decoded = results.Count, results }));
    }

    private static float Clamp(float value) => float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 1;
    public float Level(string bus) => _levels[bus];
    public void SetLevel(string bus, float value)
    {
        _levels[bus] = Clamp(value); ApplyLevel(bus, _levels[bus]);
        var config = new ConfigFile();
        foreach (var level in _levels) config.SetValue("volume", level.Key, level.Value);
        if (config.Save(_preferences) != Error.Ok) GD.PushWarning("Could not save audio preferences.");
    }
    private static void ApplyLevel(string bus, float value)
    {
        int index = AudioServer.GetBusIndex(bus);
        AudioServer.SetBusMute(index, value <= 0);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Math.Max(.0001f, value)));
    }

    public void SetContext(bool login, string areaName, bool day)
    {
        uint kit = 0;
        if (!login && _data is not null)
        {
            string area = areaName == "Elwynn: Northshire" ? "northshire valley" : areaName.ToLowerInvariant();
            uint set = _data["areas"]?[area]?.GetValue<uint>() ?? 0;
            kit = _data["music"]?[set.ToString()]?[day ? "day" : "night"]?.GetValue<uint>() ?? 0;
            if (kit == 0) kit = _data["music"]?[set.ToString()]?[day ? "night" : "day"]?.GetValue<uint>() ?? 0;
        }
        string context = login ? "login" : kit.ToString();
        if (_context == context) return;
        _context = context; _login = login; _kit = kit;
        StartTrack();
    }

    private (string Asset, float Volume) Pick(uint kit, string? avoid = null)
    {
        if (_data?["kits"]?[kit.ToString()] is not JsonObject entry) return ("", 1);
        var all = entry["variants"]!.AsArray().Select(x => x!.AsObject()).ToArray();
        if (all.Length == 0) return ("", 1);
        var choices = all.Length > 1 ? all.Where(x => x["asset"]!.GetValue<string>() != avoid).ToArray() : all;
        double total = choices.Sum(x => (double)x["weight"]!.GetValue<uint>()), roll = GD.Randf() * total;
        var selected = choices[^1];
        foreach (var candidate in choices) { roll -= candidate["weight"]!.GetValue<uint>(); if (roll <= 0) { selected = candidate; break; } }
        return (selected["asset"]!.GetValue<string>(), entry["volume"]!.GetValue<float>());
    }
    private AudioStream? Load(string asset)
    {
        if (!_pack.Has(asset)) return null;
        byte[] bytes = _pack.ReadBytes(asset);
        return _pack.Find(asset)!.MediaType switch {
            "audio/mpeg" => new AudioStreamMP3 { Data = bytes },
            "audio/wav" => AudioStreamWav.LoadFromBuffer(bytes),
            "audio/ogg" => AudioStreamOggVorbis.LoadFromBuffer(bytes), _ => null };
    }
    private void StartTrack()
    {
        _music[1 - _active].Stop(); _music[1 - _active].Stream = null;
        _outgoingGain = _incomingGain * _fade;
        _active = 1 - _active; _fade = 0;
        var selected = _login ? (Asset: "audio/vanilla/ui/login", Volume: 1f) : Pick(_kit, _lastTrack);
        CurrentTrack = selected.Asset; _incomingGain = selected.Volume;
        if (selected.Asset.Length == 0 || _levels[MusicBus] <= 0 || _levels["Master"] <= 0) return;
        try
        {
            _music[_active].Stream = Load(selected.Asset);
            _music[_active].VolumeDb = -80;
            if (_music[_active].Stream is not null) { _music[_active].Play(); _lastTrack = selected.Asset; GD.Print("[audio] music " + selected.Asset); }
            else { CurrentTrack = ""; GD.PushWarning("Could not decode music " + selected.Asset); }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException) { CurrentTrack = ""; GD.PushWarning("Music: " + ex.Message); }
    }

    // Flush once per frame: a semantic shop/menu cue replaces the generic click from that same action.
    public void Cue(string cue) { if (_pendingCue is null || cue != "click") _pendingCue = cue; }
    public override void _Process(double delta)
    {
        if (_weaponChannel.Playing && Time.GetTicksMsec() / 1000.0 > _channelUntil) _weaponChannel.Stop();
        if (_pendingCue is { } cue)
        {
            _pendingCue = null;
            uint kit = _data?["cues"]?[cue]?.GetValue<uint>() ?? 0;
            var selected = Pick(kit);
            if (selected.Asset.Length > 0 && _levels[UiBus] > 0 && _levels["Master"] > 0)
            {
                try
                {
                    if (!_uiCache.TryGetValue(selected.Asset, out var stream) && Load(selected.Asset) is { } loaded) _uiCache[selected.Asset] = stream = loaded;
                    if (stream is not null) { var voice = _ui[_uiIndex++ % _ui.Length]; voice.Stream = stream; voice.VolumeDb = -10 + Mathf.LinearToDb(Math.Max(.0001f, selected.Volume)); voice.Play(); CueCount++; LastCue=cue; LastCueAsset=selected.Asset; GD.Print("[audio] cue " + cue); }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException) { GD.PushWarning("UI sound: " + ex.Message); }
            }
        }
        bool active=GameplayActive();
        foreach(var voice in _music)voice.StreamPaused=!active&&!_login;
        foreach(var voice in _vocals)voice.StreamPaused=!active;
        foreach(var voice in _hounds)voice.StreamPaused=!active;
        _prison.StreamPaused=!active;_playerSpeech.StreamPaused=GetTree().Paused;_battleCall.StreamPaused=!active;
        if(!active&&!_login)return;
        _prisonGain=Mathf.MoveToward(_prisonGain,PrisonMix?1:0,(float)delta*.5f);
        if(_prisonGain>0 && !_prison.Playing && _prison.Stream is not null)_prison.Play();
        _prison.VolumeDb=-5+Mathf.LinearToDb(Math.Max(.0001f,_prisonGain*_prisonSourceGain));
        if(_prisonGain<=0)_prison.Stop();
        // DEC-111. The prison environment stays audible. Avoid two competing scores.
        bool duck = !_login && LocalScore && _levels[ActionMusicBus] > 0;
        _zoneDuck = Mathf.MoveToward(_zoneDuck, duck ? 24 : 0, (float)delta * 8);
        float musicDb=-15+6*_prisonGain-_zoneDuck;
        _fade = Math.Min(1, _fade + (float)delta / 2);
        _music[_active].VolumeDb = musicDb + Mathf.LinearToDb(Math.Max(.0001f, _incomingGain * _fade));
        _music[1 - _active].VolumeDb = musicDb + Mathf.LinearToDb(Math.Max(.0001f, _outgoingGain * (1 - _fade)));
        if (_fade >= 1) { _music[1 - _active].Stop(); _music[1 - _active].Stream = null; }
        if (_levels[MusicBus] <= 0 || _levels["Master"] <= 0)
        {
            foreach (var voice in _music) { voice.Stop(); voice.Stream = null; }
        }
        else if (!_music[_active].Playing && CurrentTrack.Length > 0) StartTrack();
    }
}

