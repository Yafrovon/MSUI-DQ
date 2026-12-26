// Borrowed from SuperUI-ARPG: godot/scripts/World/WorldStreamer.cs (the interface only; the tile streamer is not used by a one-region global-WMO world).
namespace Arpg.Client.World;

public interface IWorldGround
{
    float? GroundHeight(float x, float z);
}
