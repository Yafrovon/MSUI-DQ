// SuperUI-ARPG VanillaRegionPackCompiler.cs, reduced to ID normalization for MSUI-DQ on 2026-12-26.
using System.Text.RegularExpressions;

namespace Arpg.PackBuilder.Vanilla;

public static partial class VanillaRegionPackCompiler
{
    public static string SanitizeId(string mpqPath)
    {
        string path = mpqPath.Replace('\\', '/').ToLowerInvariant();
        int dot = path.LastIndexOf('.');
        int slash = path.LastIndexOf('/');
        if (dot > slash) path = path[..dot];

        var segments = new List<string>();
        foreach (string raw in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            string cleaned = InvalidIdCharacters().Replace(raw, "-").Trim('-', '.', '_');
            if (cleaned.Length == 0) cleaned = "x";
            if (!char.IsAsciiLetterOrDigit(cleaned[0])) cleaned = "x" + cleaned;
            segments.Add(cleaned);
        }
        return segments.Count == 0 ? "unnamed" : string.Join('/', segments);
    }

    [GeneratedRegex("[^a-z0-9._-]+", RegexOptions.CultureInvariant)]
    private static partial Regex InvalidIdCharacters();
}
