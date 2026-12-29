using Arpg.PackBuilder.Vanilla;
using System.Globalization;
using System.Numerics;
using Fps.PackBuilder;

// Fps.PackBuilder global-wmo --client-data <Data dir> --output <world dir> --map BlackrockDepths
//                            [--force] [--spawn x,y,z,facing --spawn-source "areatrigger_teleport 1466"]
static string? Value(string[] args, string name)
{
    for (int i = 0; i + 1 < args.Length; i++)
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
    return null;
}

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine("usage: Fps.PackBuilder global-wmo|tiles|ui|items|gameobjects|spells|creatures --client-data <Data> --output <dir> [--map <MapDirectory>] [--recipe <json>] [--force] [--spawn x,y,z,o] [--spawn-source text]");
    return 2;
}

switch (args[0].ToLowerInvariant())
{
    // PIPE-02, DEC-092. Only the two presentation stages used by BRD.
    case "spells":
    case "creatures":
    {
        string Require(string key) => Value(args, key) ?? throw new ArgumentException($"{key} is required");
        string client = Require("--client-data");
        string output = Require("--output");
        bool force = args.Contains("--force", StringComparer.OrdinalIgnoreCase);
        if (args[0].Equals("spells", StringComparison.OrdinalIgnoreCase))
            await new VanillaSpellVisualPackCompiler().BuildAsync(client, Require("--recipes"), output, force);
        else
        {
            var requests = Require("--displays").Split(',').Select(id =>
                uint.TryParse(id, out uint display) && display > 0 ? new CreatureRequest(display)
                    : throw new ArgumentException($"Invalid creature display ID: {id}")).ToArray();
            await new VanillaCreaturePackCompiler().BuildAsync(client, output, "brd-creatures", requests, force, Console.Out);
            await CreaturePartsBake.RunAsync(client, output, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, "fps-creature-parts"), Console.Out);
        }
        return 0;
    }
    case "list-client":
    {
        using var mount=new Arpg.Formats.MpqMount(Value(args,"--client-data")!);
        var pattern=new System.Text.RegularExpressions.Regex(Value(args,"--match")!,System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach(string file in mount.ListedFiles().Where(f=>pattern.IsMatch(f)))Console.WriteLine(file);
        return 0;
    }
    case "inspect-client":
    {
        using var mount=new Arpg.Formats.MpqMount(Value(args,"--client-data")!);
        string path=Value(args,"--file")!;
        byte[] bytes=mount.ReadFile(path)??throw new FileNotFoundException(path);
        string output=Value(args,"--output")!;Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        if(path.EndsWith(".blp",StringComparison.OrdinalIgnoreCase))bytes=Arpg.Formats.TextureDecoding.TryDecodePng(bytes)??throw new InvalidDataException(path);
        File.WriteAllBytes(output,bytes);Console.WriteLine(output);return 0;
    }
    case "global-wmo":
    {
        string clientData = Value(args, "--client-data") ?? throw new ArgumentException("--client-data is required");
        string output = Value(args, "--output") ?? throw new ArgumentException("--output is required");
        string map = Value(args, "--map") ?? throw new ArgumentException("--map is required");
        bool force = args.Contains("--force", StringComparer.OrdinalIgnoreCase);
        Vector3? spawn = null;
        float facing = 0f;
        if (Value(args, "--spawn") is { } spawnText)
        {
            float[] parts = spawnText.Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            if (parts.Length < 3) throw new ArgumentException("--spawn needs x,y,z[,facing]");
            spawn = new Vector3(parts[0], parts[1], parts[2]);
            facing = parts.Length > 3 ? parts[3] : 0f;
        }
        var options = new GlobalWmoWorldBake.Options(clientData, output, map, force, spawn, facing, Value(args, "--spawn-source"));
        return await GlobalWmoWorldBake.RunAsync(options, Console.Out, CancellationToken.None);
    }
    // DEC-106. Terrain maps: the open zones, Stormwind and the Deadmines.
    case "tiles":
        return await TiledWorldBake.RunAsync(new TiledWorldBake.Options(
            Value(args, "--client-data") ?? throw new ArgumentException("--client-data is required"),
            Value(args, "--output") ?? throw new ArgumentException("--output is required"),
            Value(args, "--map") ?? throw new ArgumentException("--map is required"),
            Value(args, "--tiles") ?? "all", int.Parse(Value(args, "--workers") ?? "4", CultureInfo.InvariantCulture), args.Contains("--force", StringComparer.OrdinalIgnoreCase)), Console.Out, CancellationToken.None);
    case "ui":
    {
        string clientData = Value(args, "--client-data") ?? throw new ArgumentException("--client-data is required");
        string output = Value(args, "--output") ?? throw new ArgumentException("--output is required");
        string recipe = Value(args, "--recipe") ?? "data/build/ui.json";
        string items = Value(args, "--items") ?? "data/vmangos/brd/items.json;data/vmangos/elwynn/items.json;data/vmangos/westfall/items.json;data/vmangos/deadmines/items.json;data/vmangos/stormwind/items.json";
        bool force = args.Contains("--force", StringComparer.OrdinalIgnoreCase);
        return await UiPackBake.RunAsync(clientData, recipe, items, output, force, Console.Out, CancellationToken.None);
    }
    case "items":
    {
        string clientData = Value(args, "--client-data") ?? throw new ArgumentException("--client-data is required");
        string output = Value(args, "--output") ?? throw new ArgumentException("--output is required");
        string recipe = Value(args, "--recipe") ?? "data/build/gear.json";
        bool force = args.Contains("--force", StringComparer.OrdinalIgnoreCase);
        return await ItemModelBake.RunAsync(clientData, recipe, output, force, Console.Out, CancellationToken.None);
    }
    case "gameobjects":
    {
        string clientData = Value(args, "--client-data") ?? throw new ArgumentException("--client-data is required");
        string output = Value(args, "--output") ?? throw new ArgumentException("--output is required");
        string recipe = Value(args, "--recipe") ?? "data/build/gameobjects.json";
        bool force = args.Contains("--force", StringComparer.OrdinalIgnoreCase);
        return await GameObjectBake.RunAsync(clientData, recipe, output, force, Console.Out, CancellationToken.None);
    }
    default:
        Console.Error.WriteLine($"unknown command '{args[0]}'");
        return 2;
}
