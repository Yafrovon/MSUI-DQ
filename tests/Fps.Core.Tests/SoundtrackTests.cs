using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace Fps.Core.Tests;

public class SoundtrackTests
{
    // PIPE-01, DEC-113. A checkout must supply the score without either personal music folder.
    [Fact]
    public void BundledTracksMatchThePlaybackManifest()
    {
        var manifest = JsonNode.Parse(RepoData.Read("data/audio/action-music.json"))!;
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in manifest["tracks"]!.AsArray())
        {
            if (track!["bundled"]?.GetValue<bool>() != true) continue;
            string file = track["file"]!.GetValue<string>();
            Assert.Equal(Path.GetFileName(file), file);
            Assert.True(files.Add(file), $"Duplicate soundtrack file {file}");
            using var stream = File.OpenRead(Path.Combine(RepoData.Root, "data", "audio", file));
            Assert.Equal(track["sha256"]!.GetValue<string>(), Convert.ToHexStringLower(SHA256.HashData(stream)));
        }
        Assert.Equal(17, files.Count);
    }
}
