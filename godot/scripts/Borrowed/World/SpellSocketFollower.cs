// Borrowed from SuperUI-ARPG: godot/scripts/World/SpellSocketFollower.cs (FPS-LAW PIPE-02). Local edits are allowed here and only here.
using Godot;
namespace Arpg.Client.World;

/// <summary>A transient effect follows the exported animated character socket.</summary>
public partial class SpellSocketFollower : Node3D
{
    public Node3D? Socket { get; init; }
    public override void _Process(double delta)
    {
        if (Socket is null || !GodotObject.IsInstanceValid(Socket) || !Socket.IsInsideTree()) return;
        GlobalTransform = new Transform3D(Socket.GlobalBasis.Orthonormalized(), Socket.GlobalPosition);
    }
}
