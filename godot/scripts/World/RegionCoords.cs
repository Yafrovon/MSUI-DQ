using Godot;

namespace Fps.Client.World;

/// <summary>
/// The one WoW-space to region-space conversion the runtime is allowed (FPS-LAW PIPE-05): the same
/// function the bake uses (Arpg.Formats.WorldPlacement.WorldToPlacement) minus the region origin.
/// WoW space is X north, Y west, Z up, yards; region space is Y-up, relative to the tile origin.
/// </summary>
public sealed class RegionCoords
{
    public const float TileSize = 533.33333f;
    public const float MapCorner = 32f * TileSize;

    public float OriginX { get; }
    public float OriginZ { get; }

    public RegionCoords(float originX, float originZ)
    {
        OriginX = originX;
        OriginZ = originZ;
    }

    public Vector3 FromWorld(float x, float y, float z) => new(MapCorner - y - OriginX, z, MapCorner - x - OriginZ);

    public Vector3 ToWorld(Vector3 region) => new(MapCorner - region.Z - OriginZ, MapCorner - region.X - OriginX, region.Y);

    /// <summary>A WoW facing (radians about up, 0 = +X north) as a Godot yaw about +Y (0 = −Z).</summary>
    public static float YawFromFacing(float facing) => facing;
}
