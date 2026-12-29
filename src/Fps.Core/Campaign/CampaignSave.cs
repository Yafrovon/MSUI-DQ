using System.Text.Json;
using Fps.Core.Run;
using Fps.Core.Weapons;

namespace Fps.Core.Campaign;

/// <summary>What the player carries: the part of a run that travels between chapters and onto disk (DEC-108).</summary>
public sealed record Loadout
{
    public string[] Held { get; init; } = [];
    public Dictionary<AmmoKind, int> Ammo { get; init; } = [];
    public string? Active { get; init; }
    public Dictionary<string, int> Upgrades { get; init; } = [];
    public int Health { get; init; } = 100;
    public int Armor { get; init; }
    public Fps.Core.Player.ArmorTier Tier { get; init; }

    public static Loadout From(Arsenal.Snapshot a, int health, int armor, Fps.Core.Player.ArmorTier tier) => new()
    {
        Held = a.Held, Active = a.Active, Ammo = a.Ammo.ToDictionary(k => k.Key, k => k.Value), Upgrades = a.Upgrades.ToDictionary(k => k.Key, k => k.Value),
        Health = health, Armor = armor, Tier = tier,
    };
    public Arsenal.Snapshot Arsenal() => new(Held, Ammo.ToArray(), Active) { Upgrades = Upgrades.ToArray() };
}

/// <summary>Where the player last saved inside a chapter.</summary>
public sealed record SavedPlace
{
    /// <summary>WoW-space feet, so the file means the same whatever tile the world is loaded around.</summary>
    public float[] Feet { get; init; } = [];
    public float Yaw { get; init; }
    public float Pitch { get; init; }
    public Loadout Kit { get; init; } = new();
    public RunState.Snapshot Run { get; init; } = new(0, 0, 0, [], [], []);
    public ObjectiveBoard.Snapshot Board { get; init; } = new([], []);
    public string[] Switches { get; init; } = [];
    public string[] Rooms { get; init; } = [];
    public SavedItem[] Floor { get; init; } = [];
    public double Seconds { get; init; }
}
public sealed record SavedItem(string Id, float[] At, string? Secret);

/// <summary>The campaign on disk (DEC-108): the chapters reached, what the player carried into each, and the last save.</summary>
public sealed record CampaignSave
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    public const int CurrentSchema = 1;
    public int SchemaVersion { get; init; } = CurrentSchema;
    public string Campaign { get; init; } = "";
    public ulong Seed { get; init; }
    public string Chapter { get; init; } = "";
    /// <summary>Every chapter reached, with what was carried in. A chapter in here can be played again from its start.</summary>
    public Dictionary<string, Loadout> Entries { get; init; } = [];
    public SavedPlace? Place { get; init; }
    public int Kills { get; init; }
    public double Seconds { get; init; }
    public bool Finished { get; init; }

    public bool Unlocked(string chapter) => Entries.ContainsKey(chapter);
    /// <summary>The chapter is won: its successor opens with the same kit, healed to full.</summary>
    public CampaignSave Advance(CampaignDefinition campaign, Loadout carried, int kills, double seconds)
    {
        var next = campaign.After(Chapter);
        var kit = carried with { Health = Math.Max(100, carried.Health) };
        var entries = new Dictionary<string, Loadout>(Entries);
        if (next is not null) entries[next.Id] = kit;
        return this with { Chapter = next?.Id ?? Chapter, Entries = entries, Place = null, Kills = Kills + kills, Seconds = Seconds + seconds, Finished = Finished || next is null };
    }
    public CampaignSave Replay(string chapter) => Entries.ContainsKey(chapter) ? this with { Chapter = chapter, Place = null } : throw new ArgumentException($"{chapter} is not unlocked");

    public string ToJson() => JsonSerializer.Serialize(this, Options);
    /// <summary>Null when the file is not a save this build can read; the caller starts afresh and keeps the file.</summary>
    public static CampaignSave? Read(string json)
    {
        try { return JsonSerializer.Deserialize<CampaignSave>(json, Options) is { SchemaVersion: CurrentSchema } s && s.Entries.ContainsKey(s.Chapter) ? s : null; }
        catch (JsonException) { return null; }
    }
}
