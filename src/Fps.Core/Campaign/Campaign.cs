using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fps.Core.Campaign;

/// <summary>One chapter of a campaign (DEC-106): a place in the baked 1.12 world, the level played there, its hour and sky,
/// and the films either side of it.</summary>
public sealed record Chapter
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>The line under the name on the chapter card.</summary>
    public string Tagline { get; init; } = "";
    /// <summary>Baked world folder under _work/world.</summary>
    public string World { get; init; } = "";
    public int Map { get; init; }
    /// <summary>Tiles to stand up behind the curtain: "31-33,47-49" (columns, rows), several parts split by ';'.</summary>
    public string Tiles { get; init; } = "";
    /// <summary>Source folder under data/vmangos holding the zone's spawns, objects and movement.</summary>
    public string Snapshot { get; init; } = "";
    /// <summary>Level file under data/episodes.</summary>
    public string Level { get; init; } = "";
    /// <summary>Client hour the zone's light tables are read at.</summary>
    public float Hour { get; init; } = 11f;
    /// <summary>A named sky that replaces the zone's own (the Scourge storm), or null.</summary>
    public string? Sky { get; init; }
    public float[] Start { get; init; } = [];
    public float Facing { get; init; }
    /// <summary>Placements left out by name (a city beyond the mountains that this chapter can never see).</summary>
    public string[] Without { get; init; } = [];
    /// <summary>WoW-space box the chapter is played in: south, north (x), east, west (y). The player is stopped at its edge.</summary>
    public float[] Play { get; init; } = [];

    /// <summary>DEC-110. Older saves can stand beyond a tightened chapter boundary. Keep the kit and objectives.</summary>
    public float[] ResumeFeet(float[] feet) => feet.Length == 3 && feet[0] > Play[0] && feet[0] < Play[1]
        && feet[1] > Play[2] && feet[1] < Play[3] ? feet : Start;
    public string? Intro { get; init; }
    public string? Outro { get; init; }
}

/// <summary>A campaign: chapters in order. Finishing one opens the next.</summary>
public sealed class CampaignDefinition
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    };

    public int SchemaVersion { get; init; }
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    /// <summary>DEC-106. An enemy that sees the player farther off than this keeps to its business.</summary>
    public float SightYards { get; init; } = 100f;
    public Chapter[] Chapters { get; init; } = [];

    public Chapter? Find(string id) => Array.Find(Chapters, c => c.Id == id);
    public Chapter? After(string id) => Array.FindIndex(Chapters, c => c.Id == id) is >= 0 and var i && i + 1 < Chapters.Length ? Chapters[i + 1] : null;

    public static CampaignDefinition Load(string json)
    {
        var campaign = JsonSerializer.Deserialize<CampaignDefinition>(json, Options) ?? throw new InvalidDataException("campaign is empty");
        var problems = campaign.Validate();
        if (problems.Count > 0) throw new InvalidDataException($"campaign {campaign.Id}:\n  " + string.Join("\n  ", problems));
        return campaign;
    }

    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (Chapters.Length == 0) problems.Add("no chapters");
        if (SightYards is < 40 or > 100) problems.Add("sight is capped between 40 and 100 yards (ENEMY-08)");
        var ids = new HashSet<string>();
        foreach (var c in Chapters)
        {
            if (c.Id.Length == 0 || !ids.Add(c.Id)) problems.Add($"{c.Id}: missing or duplicate id");
            if (c.Play.Length != 4 || c.Play[0] >= c.Play[1] || c.Play[2] >= c.Play[3]) problems.Add($"{c.Id}: play needs south, north, east, west");
            else if (c.Start.Length == 3 && (c.Start[0] < c.Play[0] || c.Start[0] > c.Play[1] || c.Start[1] < c.Play[2] || c.Start[1] > c.Play[3])) problems.Add($"{c.Id}: the start is outside the play box");
            if (c.Start.Length != 3) problems.Add($"{c.Id}: start needs x,y,z");
            if (c.World.Length == 0 || c.Snapshot.Length == 0 || c.Level.Length == 0) problems.Add($"{c.Id}: needs a world, a snapshot and a level");
            try { if (TileSet(c.Tiles).Count == 0) problems.Add($"{c.Id}: no tiles"); } catch (FormatException) { problems.Add($"{c.Id}: tiles '{c.Tiles}'"); }
        }
        return problems;
    }

    public static HashSet<(int Col, int Row)> TileSet(string spec)
    {
        var set = new HashSet<(int, int)>();
        foreach (string part in spec.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int[][] r = part.Split(',').Select(p => p.Split('-').Select(int.Parse).ToArray()).ToArray();
            if (r.Length != 2) throw new FormatException(part);
            for (int c = r[0][0]; c <= r[0][^1]; c++) for (int w = r[1][0]; w <= r[1][^1]; w++) set.Add((c, w));
        }
        return set;
    }
}

public enum ObjectiveKind
{
    /// <summary>Kill a number of the named creatures anywhere in the chapter.</summary>
    Kill,
    /// <summary>Beat a named boss.</summary>
    Boss,
    /// <summary>Stand at a place.</summary>
    Reach,
}

/// <summary>What a chapter asks for. The ones before the finale can be done in any order; the finale waits for all of them.</summary>
public sealed record Objective
{
    public string Id { get; init; } = "";
    public ObjectiveKind Kind { get; init; }
    public string Text { get; init; } = "";
    public int[] Entries { get; init; } = [];
    public int Count { get; init; } = 1;
    public string? Encounter { get; init; }
    /// <summary>DEC-110. Supplies dropped once at the end of an objective.</summary>
    public string? Supply { get; init; }
    /// <summary>WoW-space place the guide points at.</summary>
    public float[] At { get; init; } = [];
    public float Radius { get; init; } = 12f;
    /// <summary>A kill counts only this near the place (yards; 0 = anywhere): one quarter of a city, not all of it.</summary>
    public float Within { get; init; }
    /// <summary>Objective ids that must be finished first. The finale lists every other one.</summary>
    public string[] After { get; init; } = [];
    public int ParSeconds { get; init; }
}

/// <summary>Keeps a chapter's objectives (engine-free). Kills count by the creature's source spawn, so a restored checkpoint
/// cannot count the same body twice.</summary>
public sealed class ObjectiveBoard
{
    private readonly Objective[] _all;
    private readonly HashSet<string> _done = [];
    private readonly Dictionary<string, HashSet<string>> _kills = [];

    public ObjectiveBoard(IEnumerable<Objective> objectives) => _all = objectives.ToArray();

    public IReadOnlyList<Objective> All => _all;
    public bool Done(string id) => _done.Contains(id);
    public bool Complete => _all.Length > 0 && _all.All(o => _done.Contains(o.Id));
    public int Finished => _done.Count;
    public bool Open(Objective o) => !Done(o.Id) && o.After.All(Done);
    public int Progress(Objective o) => Done(o.Id) ? o.Count : Math.Min(o.Count, _kills.GetValueOrDefault(o.Id)?.Count ?? 0);
    public Objective? For(string encounter) => Array.Find(_all, o => o.Kind == ObjectiveKind.Boss && o.Encounter == encounter);
    /// <summary>A boss that is an objective fights only once its turn has come.</summary>
    public bool Ready(string encounter) => For(encounter) is not { } o || o.After.All(Done);

    // DEC-112. A soft pace target. Store elapsed simulation time with the objective so
    // pause, death and a restored save cannot charge time from another attempt.
    public Objective? Current => _all.FirstOrDefault(Open);
    public float Elapsed { get; private set; }
    public void Tick(float seconds) { if (!Complete) Elapsed += seconds; }
    private Objective Finish(Objective o)
    {
        _done.Add(o.Id);
        Elapsed = 0;
        return o;
    }

    // Finite enemies killed on the way to an earlier stop cannot be killed again.
    public Objective? BankedKillGoal() =>
        Current is { Kind: ObjectiveKind.Kill } o && Progress(o) == o.Count ? Finish(o) : null;

    /// <summary>Returns the objectives this finished.</summary>
    public IReadOnlyList<Objective> Killed(int entry, string body, float worldX = 0, float worldY = 0)
    {
        var finished = new List<Objective>();
        foreach (var o in _all)
        {
            if (o.Kind != ObjectiveKind.Kill || Done(o.Id) || !o.Entries.Contains(entry)) continue;
            if (o.Within > 0 && MathF.Sqrt((worldX - o.At[0]) * (worldX - o.At[0]) + (worldY - o.At[1]) * (worldY - o.At[1])) > o.Within) continue;
            if (!_kills.TryGetValue(o.Id, out var bodies)) _kills[o.Id] = bodies = [];
            if (bodies.Add(body) && bodies.Count >= o.Count && Open(o)) finished.Add(Finish(o));
        }
        return finished;
    }

    public Objective? Beaten(string encounter) => For(encounter) is { } o && Open(o) ? Finish(o) : null;

    public Objective? Reached(Func<Objective, float> yardsTo)
    {
        foreach (var o in _all)
            if (o.Kind == ObjectiveKind.Reach && Open(o) && yardsTo(o) <= o.Radius) return Finish(o);
        return null;
    }

    public sealed record Snapshot(string[] Done, Dictionary<string, string[]> Kills, float Elapsed = 0);
    public Snapshot Save() => new(_done.ToArray(), _kills.ToDictionary(k => k.Key, k => k.Value.ToArray()), Elapsed);
    public void Restore(Snapshot s)
    {
        Elapsed = s.Elapsed;
        _done.Clear(); _done.UnionWith(s.Done);
        _kills.Clear(); foreach (var (id, bodies) in s.Kills) _kills[id] = [.. bodies];
        // DEC-110: a checkpoint made under a longer quota may already be over the new target.
        foreach (var o in _all)
            if (o.Kind == ObjectiveKind.Kill && Open(o) && Progress(o) == o.Count) Finish(o);
    }

    public static IReadOnlyList<string> Validate(IReadOnlyList<Objective> all, Func<string, bool> encounterStands)
    {
        var problems = new List<string>();
        var ids = all.Select(o => o.Id).ToHashSet();
        if (ids.Count != all.Count) problems.Add("duplicate objective id");
        foreach (var o in all)
        {
            if (string.IsNullOrWhiteSpace(o.Text)) problems.Add($"{o.Id}: an objective says what to do");
            if (o.After.Any(a => a == o.Id || !ids.Contains(a))) problems.Add($"{o.Id}: waits for an unknown objective");
            if (o.Kind == ObjectiveKind.Kill && (o.Entries.Length == 0 || o.Count < 1)) problems.Add($"{o.Id}: a kill needs creatures and a number");
            if (o.Kind == ObjectiveKind.Boss && (o.Encounter is null || !encounterStands(o.Encounter))) problems.Add($"{o.Id}: boss '{o.Encounter}' does not stand in this level");
            if (o.Kind == ObjectiveKind.Reach && o.At.Length != 3) problems.Add($"{o.Id}: reach needs x,y,z");
        }
        return problems;
    }
}
