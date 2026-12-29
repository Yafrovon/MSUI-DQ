// Source: SuperUI-ARPG/godot/scripts/World/PackCharacter.cs and src/Arpg.Core/CharacterGeosetNames.cs.
// PIPE-02, DEC-112. Static NPC outfits only.
using Godot;

namespace Arpg.Client.World;

internal static class CharacterParts
{
    public static int? Geoset(MeshInstance3D mesh, Node root)
    {
        static int? Read(string name)
        {
            int start = name.IndexOf("Geoset_", StringComparison.Ordinal);
            if (start < 0 || start > 0 && char.IsLetterOrDigit(name[start - 1])) return null;
            start += 7;
            int end = start;
            while (end < name.Length && char.IsAsciiDigit(name[end])) end++;
            return int.TryParse(name.AsSpan(start, end - start), out int id) ? id : null;
        }

        if ((Read(mesh.Name) ?? Read(mesh.Mesh.ResourceName)) is int id) return id;
        for (var node = mesh.GetParent(); node != null && node != root; node = node.GetParent())
            if (Read(node.Name) is int parent) return parent;
        return null;
    }
}
