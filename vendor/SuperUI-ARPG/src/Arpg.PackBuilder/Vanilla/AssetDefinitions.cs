// SuperUI-ARPG AssetDefinitions.cs, limited to FPS spell recipes on 2026-12-26.
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Arpg.PackBuilder.Vanilla;
internal static class AssetDefinitions
{
    private static readonly JsonSerializerOptions Options=new(){PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
    public static int[] Spells(string directory)=>JsonSerializer.Deserialize<SpellRecipe>(File.ReadAllText(Path.Combine(directory,"spells.json")),Options)?.SpellIds??throw new InvalidDataException("Missing spell recipes.");
    private sealed record SpellRecipe(int[] SpellIds);
}
