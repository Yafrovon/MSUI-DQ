// Source: SuperUI-ARPG/src/Arpg.PackBuilder/Vanilla/VanillaGameAudioAssets.cs; FPS extension for source creature/player voices.
using System.Text.Json;
using System.Text.Json.Nodes;
using Arpg.PackBuilder.Packaging;
using Arpg.Formats;

namespace Fps.PackBuilder;

/// <summary>Client zone music and FrameXML cues, adapted from MSUIClient's soundscape tables.</summary>
public static class FpsAudioAssets
{
    public static void Append(MpqMount mount, string directory, List<RecipeAsset> assets, List<string> fingerprints)
    {
        byte[] Read(string source)
        {
            byte[] bytes = mount.ReadFile(source) ?? throw new InvalidDataException("Missing game audio source: " + source);
            fingerprints.Add(source.ToLowerInvariant() + ":" + ContentHash.Sha256Hex(bytes));
            return bytes;
        }
        DbcFile Table(string name) => DbcFile.Parse(Read(@"DBFilesClient\" + name + ".dbc"), name);
        var sounds = Table("SoundEntries"); var music = Table("ZoneMusic"); var areas = Table("AreaTable");
        if (sounds.FieldCount < 29 || music.FieldCount < 8 || areas.FieldCount < 20)
            throw new InvalidDataException("Unexpected vanilla audio table layout.");
        var soundRows = Enumerable.Range(0, sounds.RecordCount).ToDictionary(r => sounds.GetUInt(r, 0));
        var areaRows = Enumerable.Range(0, areas.RecordCount).ToDictionary(r => areas.GetUInt(r, 0));
        var kits = new JsonObject(); var sets = new JsonObject(); var zones = new JsonObject(); var cues = new JsonObject();
        // PRES-04: many displays share a kit. Report a missing kit once per bake.
        var attempted = new HashSet<uint>();
        void Kit(uint id)
        {
            if (id == 0 || !attempted.Add(id)) return;
            if (!soundRows.TryGetValue(id, out int row)) { Console.WriteLine("[audio] unavailable client kit " + id); return; }
            var variants = new JsonArray();
            for (int i = 3; i < 13; i++)
            {
                string file = sounds.GetString(row, i); if (file.Length == 0) continue;
                string source = sounds.GetString(row, 23).TrimEnd('\\') + "\\" + file;
                string ext = Path.GetExtension(file).ToLowerInvariant();
                string media = ext switch { ".mp3" => "audio/mpeg", ".wav" => "audio/wav", ".ogg" => "audio/ogg", _ => throw new InvalidDataException("Unsupported audio: " + source) };
                string asset = $"audio/vanilla/game/{id}-{i - 3}", local = $"sound-{id}-{i - 3}{ext}";
                byte[]? bytes = mount.ReadFile(source);
                if (bytes is null) { Console.WriteLine("[audio] unavailable client variant: " + source); continue; }
                fingerprints.Add(source.ToLowerInvariant() + ":" + ContentHash.Sha256Hex(bytes));
                File.WriteAllBytes(Path.Combine(directory, local), bytes);
                assets.Add(new RecipeAsset { Id = asset, Kind = "audio", Source = local, MediaType = media,
                    Metadata = new JsonObject { ["sourcePath"] = source, ["soundKit"] = id } });
                variants.Add(new JsonObject { ["asset"] = asset, ["weight"] = Math.Max(1, sounds.GetUInt(row, i + 10)) });
            }
            if (variants.Count == 0) return;
            float volume = BitConverter.Int32BitsToSingle(sounds.GetInt(row, 24));
            kits[id.ToString()] = new JsonObject { ["volume"] = float.IsFinite(volume) ? Math.Clamp(volume, 0, 1) : 1,
                ["variants"] = variants };
        }
        // Retain all named areas and their parent fallback, so content zone names need no invented music IDs.
        for (int row = 0; row < areas.RecordCount; row++)
        {
            string name = areas.GetString(row, 11); if (string.IsNullOrWhiteSpace(name)) continue;
            uint id = areas.GetUInt(row, 8); int parentRow = row; var visited = new HashSet<int>();
            while (id == 0 && visited.Add(parentRow) && areaRows.TryGetValue(areas.GetUInt(parentRow, 2), out parentRow))
                id = areas.GetUInt(parentRow, 8);
            if (id != 0) zones[name.ToLowerInvariant()] = id;
        }
        // Interior music overrides AreaTable. WMOAreaTable's named whole-WMO defaults
        // include BRD (row 26723, WMO 2213, ZoneMusic 196); no hand-picked music kit.
        var wmoAreas=Table("WMOAreaTable");
        for(int row=0;row<wmoAreas.RecordCount;row++)
        {
            string name=wmoAreas.GetString(row,11);uint set=wmoAreas.GetUInt(row,7);
            if(wmoAreas.GetUInt(row,3)==uint.MaxValue && set!=0 && !string.IsNullOrWhiteSpace(name))zones[name.ToLowerInvariant()]=set;
        }
        for (int row = 0; row < music.RecordCount; row++)
        {
            uint day = music.GetUInt(row, 6), night = music.GetUInt(row, 7);
            Kit(day); Kit(night);
            sets[music.GetUInt(row, 0).ToString()] = new JsonObject { ["day"] = kits.ContainsKey(day.ToString()) ? day : 0, ["night"] = kits.ContainsKey(night.ToString()) ? night : 0 };
        }
        foreach (var (cue, name) in new[] { ("click", "igMainMenuOption"), ("open", "igMainMenuOpen"),
            ("close", "igMainMenuClose"), ("shop-open", "igCharacterInfoOpen"), ("shop-close", "igCharacterInfoClose"),
            ("menu-switch", "igSpellBookSpellIconDrop"), ("enter-world", "gsCharacterSelectionEnterWorld") })
        {
            int row = Enumerable.Range(0, sounds.RecordCount).FirstOrDefault(r => sounds.GetString(r, 2).Equals(name, StringComparison.OrdinalIgnoreCase), -1);
            if (row < 0) throw new InvalidDataException("Missing UI sound " + name);
            uint id = sounds.GetUInt(row, 0); Kit(id);
            if (!kits.ContainsKey(id.ToString())) throw new InvalidDataException("Required UI sound has no available audio: " + name);
            cues[cue] = id;
        }
        // DEC-069: firing cues are explicit SoundEntries identities, independent of spell visual phases.
        var weaponRows = JsonNode.Parse(File.ReadAllText("data/game/weapons.json"))!["weapons"]!.AsArray();
        foreach (var weapon in weaponRows)
        {
            var modes = weapon!["modes"]!.AsArray().Concat(weapon["itemProfiles"]!.AsArray().SelectMany(p => p!["modes"]!.AsArray()))
                .Concat(weapon["upgrades"]?.AsArray().SelectMany(p => p!["modes"]!.AsArray()) ?? []);
            foreach (var mode in modes)
            {
                uint id = mode!["fireSoundKitId"]?.GetValue<uint>() ?? 0;
                if (id == 0) throw new InvalidDataException("Every weapon mode needs a source firing sound.");
                Kit(id);
                if (!kits.ContainsKey(id.ToString())) throw new InvalidDataException($"Missing required weapon firing sound {id}");
                foreach (string more in new[] { "layerSoundKitId", "impactSoundKitId" })
                {
                    uint extra = mode![more]?.GetValue<uint>() ?? 0;
                    if (extra == 0) continue;
                    Kit(extra);
                    if (!kits.ContainsKey(extra.ToString())) throw new InvalidDataException($"Missing weapon {more} {extra}");
                }
            }
        }
        // DEC-095: boss patterns may layer a source cue over their spell kit (a spectral pack's howl).
        foreach (string file in Directory.GetFiles("data/encounters", "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            foreach (System.Text.RegularExpressions.Match cue in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "\"cueSoundKitId\"\\s*:\\s*(\\d+)"))
            {
                uint id = uint.Parse(cue.Groups[1].Value); Kit(id);
                if (!kits.ContainsKey(id.ToString())) throw new InvalidDataException($"{Path.GetFileName(file)}: missing source cue {id}");
            }
        // DEC-109: cues the films and the Scourge city name outright (boss yells, the necropolis, bells, storms).
        if (File.Exists("data/build/audio.json"))
            foreach (var named in JsonNode.Parse(File.ReadAllText("data/build/audio.json"))!["kits"]!.AsObject())
            {
                uint id = named.Value!.GetValue<uint>(); Kit(id);
                if (!kits.ContainsKey(id.ToString())) throw new InvalidDataException($"audio.json {named.Key}: missing source cue {id}");
            }
        // DBC chain inspected in MSUIClient Formats/CreatureVoiceCatalog.cs (read-only law).
        var display=Table("CreatureDisplayInfo");var model=Table("CreatureModelData");var voice=Table("CreatureSoundData");
        var vr=Enumerable.Range(0,voice.RecordCount).ToDictionary(r=>voice.GetUInt(r,0));
        var mr=Enumerable.Range(0,model.RecordCount).ToDictionary(r=>model.GetUInt(r,0));
        var byDisplay=new JsonObject();var players=new JsonObject();var emotes=new JsonObject();
        var wanted=JsonNode.Parse(File.ReadAllText("data/build/creatures.json"))!["displayIds"]!.AsArray().Select(n=>n!.GetValue<uint>()).ToHashSet();
        string[] races={"Human","Orc","Dwarf","NightElf","Scourge","Tauren","Gnome","Troll"};
        for(int d=0;d<display.RecordCount;d++)
        {
            uint id=display.GetUInt(d,0),mid=display.GetUInt(d,1),sid=display.GetUInt(d,2);
            if(!mr.TryGetValue(mid,out int m))continue;
            string path=model.GetString(m,2);string? playerKey=null;
            foreach(string race in races)foreach(string sex in new[]{"Male","Female"})
                if(path.EndsWith($"{race}{sex}.mdx",StringComparison.OrdinalIgnoreCase)||path.EndsWith($"{race}{sex}.m2",StringComparison.OrdinalIgnoreCase))playerKey=race.ToLowerInvariant()+"-"+sex.ToLowerInvariant();
            if(!wanted.Contains(id)&&playerKey is null)continue;
            if(sid==0)sid=model.GetUInt(m,13);
            if(!vr.TryGetValue(sid,out int v))continue;
            var mapping=new JsonObject();
            foreach(var (role,col) in new[]{("attack",1),("pain",3),("death",6),("idle",8),("aggro",10),("alert",13),("jump",25),("land",26)})
            { uint kit=voice.GetUInt(v,col);Kit(kit);mapping[role]=kits.ContainsKey(kit.ToString())?kit:0; }
            if(wanted.Contains(id))byDisplay[id.ToString()]=mapping.DeepClone();
            if(playerKey is not null && !players.ContainsKey(playerKey))players[playerKey]=mapping.DeepClone();
        }
        // Spoken player emotes retain their race/sex key from the actual client table.
        var es=Table("EmotesTextSound");
        var et=Table("EmotesText");var names=Enumerable.Range(0,et.RecordCount).ToDictionary(r=>et.GetUInt(r,0),r=>et.GetString(r,1).ToLowerInvariant());
        for(int r=0;r<es.RecordCount;r++)
        {
            uint race=es.GetUInt(r,2),sex=es.GetUInt(r,3),text=es.GetUInt(r,1),kit=es.GetUInt(r,4);
            if(race<1||race>8||sex>1)continue;Kit(kit);
            if(kits.ContainsKey(kit.ToString()))emotes[$"{races[race-1].ToLowerInvariant()}-{(sex==0?"male":"female")}-{names.GetValueOrDefault(text,text.ToString())}"]=kit;
        }
        // DEC-076 / PRES-04: the source jail soundscape is separate from ZoneMusic.
        int jailRow=Enumerable.Range(0,sounds.RecordCount).Single(r=>sounds.GetString(r,2)=="BlackRockDepthJail");
        uint jailKit=sounds.GetUInt(jailRow,0); Kit(jailKit);
        if(!kits.ContainsKey(jailKit.ToString()))throw new InvalidDataException("Missing BRD jail ambience");
        cues["prison-ambience"]=jailKit;
        var broadcasts=new JsonObject();
        foreach(var row in JsonNode.Parse(File.ReadAllText("data/vmangos/brd/texts.json"))!.AsArray())
        { uint kit=row!["sound_id"]!.GetValue<uint>();Kit(kit);broadcasts[row["entry"]!.ToString()]=kits.ContainsKey(kit.ToString())?kit:0; }
        var data = new JsonObject { ["schemaVersion"] = 1, ["kits"] = kits, ["music"] = sets, ["areas"] = zones, ["cues"] = cues, ["creatures"]=byDisplay,["players"]=players,["emotes"]=emotes,["broadcasts"]=broadcasts };
        File.WriteAllText(Path.Combine(directory,"audio-ledger.json"),data.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"[fps-audio] {players.Count} race/sex voices, {byDisplay.Count} creature displays, {emotes.Count} spoken emotes, {kits.Count} source sound kits");
        File.WriteAllBytes(Path.Combine(directory, "game-audio.json"), JsonSerializer.SerializeToUtf8Bytes(data));
        assets.Add(new RecipeAsset { Id = "data/vanilla/audio", Kind = "data", Source = "game-audio.json", MediaType = MediaTypes.Json });
    }
}

