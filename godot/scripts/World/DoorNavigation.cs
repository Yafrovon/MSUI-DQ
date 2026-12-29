using Godot;

namespace Fps.Client.World;

/// <summary>
/// DEC-093 / LEVEL-01, ENEMY-06. The navmesh is baked without doors, so a route would run straight through a locked
/// gate. The polygons under each placed door move into a small region of their own on the same map. A shut door
/// switches its region off: the objective guide, the enemies and the route bot then all go round, and the way
/// through returns the moment the door opens or the player holds its key.
/// </summary>
public sealed class DoorNavigation
{
    private const float Margin = .4f;
    private readonly List<(Door door, NavigationRegion3D region)> _gates = new();
    /// <summary>A fixture that measures the building rather than its locks sets this.</summary>
    public bool IgnoreDoors { get; set; }
    public int Count => _gates.Count;

    public static DoorNavigation Split(NavigationRegion3D navmesh, IEnumerable<Door> doors, Node parent)
    {
        var result = new DoorNavigation();
        NavigationMesh source = navmesh.NavigationMesh;
        Vector3[] vertices = source.GetVertices();
        var gates = doors.Select(d => (door: d, at: d.GlobalPosition, normal: (d.GlobalBasis * Vector3.Forward).Normalized(), half: d.HalfWidth + 1f)).ToArray();
        var rest = new List<int[]>();
        var taken = gates.Select(_ => new List<int[]>()).ToArray();
        for (int i = 0; i < source.GetPolygonCount(); i++)
        {
            int[] polygon = source.GetPolygon(i);
            int gate = Array.FindIndex(gates, g => Crosses(polygon, vertices, g.at, g.normal, g.half));
            (gate < 0 ? rest : taken[gate]).Add(polygon);
        }
        for (int i = 0; i < gates.Length; i++)
        {
            if (taken[i].Count == 0) { GD.PrintErr($"[doors] no walkable floor under {gates[i].door.DisplayName} {gates[i].door.Guid}"); continue; }
            var region = new NavigationRegion3D { Name = $"DoorFloor_{gates[i].door.Guid}", NavigationMesh = Part(source, vertices, taken[i]) };
            parent.AddChild(region);
            NavigationServer3D.RegionSetUseAsyncIterations(region.GetRid(), false); // a handful of polygons; the map must never merge a stale copy.
            GD.Print($"[doors] {gates[i].door.DisplayName} {gates[i].door.Guid}: {taken[i].Count} polygons, {gates[i].door.HalfWidth * 2:F1} yd wide, {gates[i].door.HalfDepth * 2:F1} yd thick");
            result._gates.Add((gates[i].door, region));
        }
        navmesh.NavigationMesh = Part(source, vertices, rest);
        NavigationServer3D.RegionSetUseAsyncIterations(navmesh.GetRid(), false);
        return result;
    }

    private static bool Crosses(int[] polygon, Vector3[] vertices, Vector3 at, Vector3 normal, float half)
    {
        Vector3 along = normal.Cross(Vector3.Up);
        float near = float.MaxValue, far = float.MinValue, left = float.MaxValue, right = float.MinValue;
        foreach (int index in polygon)
        {
            Vector3 p = vertices[index] - at;
            if (Math.Abs(p.Y) > 4f) return false;
            float depth = p.Dot(normal), side = p.Dot(along);
            near = Math.Min(near, depth); far = Math.Max(far, depth);
            left = Math.Min(left, side); right = Math.Max(right, side);
        }
        return near < Margin && far > -Margin && left < half && right > -half;
    }

    // Shared vertices keep their exact coordinates, so the server joins the pieces again edge for edge.
    private static NavigationMesh Part(NavigationMesh source, Vector3[] vertices, List<int[]> polygons)
    {
        var map = new Dictionary<int, int>();
        var points = new List<Vector3>();
        var mesh = new NavigationMesh { CellSize = source.CellSize, CellHeight = source.CellHeight };
        var rebuilt = polygons.Select(polygon => polygon.Select(index =>
        {
            if (!map.TryGetValue(index, out int own)) { map[index] = own = points.Count; points.Add(vertices[index]); }
            return own;
        }).ToArray()).ToArray();
        mesh.SetVertices(points.ToArray());
        foreach (int[] polygon in rebuilt) mesh.AddPolygon(polygon);
        return mesh;
    }

    /// <summary>A door the player can open by walking up to it is not in the way.</summary>
    public bool Refresh(Func<string, bool> hasKey)
    {
        bool changed = false;
        foreach (var (door, region) in _gates)
        {
            bool passable = IgnoreDoors || door.Open || !door.Locked && (door.RequiredKey is null || hasKey(door.RequiredKey));
            if (region.Enabled == passable) continue;
            region.Enabled = passable; // the server rebuilds the map off the main thread; queries keep the old one until it is ready.
            changed = true;
        }
        return changed;
    }

    /// <summary>The first shut door on a route and the walking distance to it.</summary>
    public (Door door, float distance)? FirstShut(Vector3[] path)
    {
        float walked = 0;
        for (int i = 1; i < path.Length; i++)
        {
            foreach (var (door, _) in _gates)
            {
                if (door.Open || door.RequiredKey is null || Math.Abs(door.GlobalPosition.Y - path[i].Y) > 5) continue;
                Vector3 normal = (door.GlobalBasis * Vector3.Forward).Normalized();
                float a = (path[i - 1] - door.GlobalPosition).Dot(normal), b = (path[i] - door.GlobalPosition).Dot(normal);
                if (a * b > 0 || a == b) continue;
                Vector3 through = path[i - 1].Lerp(path[i], a / (a - b));
                if (((through - door.GlobalPosition) with { Y = 0 }).Length() > door.HalfWidth + 1f) continue;
                return (door, walked + path[i - 1].DistanceTo(through));
            }
            walked += path[i - 1].DistanceTo(path[i]);
        }
        return null;
    }
}
