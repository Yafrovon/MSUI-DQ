using Fps.Core.Navigation;
using Godot;
using Num = System.Numerics.Vector3;

namespace Fps.Client.World;

/// <summary>
/// DEC-107. Where the floor is and how to walk there. In a campaign chapter the baked squares are answered by
/// <see cref="NavGraph"/>: the engine's server reads every polygon of the map for each question (3 ms in Elwynn, 5 to 50 ms for a
/// path). Without a chapter (Blackrock Depths) these are the server's own calls, unchanged.
/// </summary>
public static class NavQuery
{
    private static NavGraph? _graph;
    public static NavGraph? Graph => _graph;

    public static void Use(Node3D? zone) => _graph = zone is null ? null : new NavGraph(zone.GetChildren().OfType<NavigationRegion3D>().Select(r =>
    {
        NavigationMesh mesh = r.NavigationMesh;
        return (mesh.GetVertices().Select(To).ToArray(), Enumerable.Range(0, mesh.GetPolygonCount()).Select(mesh.GetPolygon).ToArray());
    }));

    public static bool Ready(Rid map) => _graph is not null || NavigationServer3D.MapGetIterationId(map) > 0;

    /// <summary>The nearest floor to a point.</summary>
    public static Vector3 Floor(Rid map, Vector3 point) => _graph is null ? NavigationServer3D.MapGetClosestPoint(map, point) : From(_graph.Floor(To(point)));

    /// <summary>Somebody at one place could walk to the other. Always true without a chapter's floor.</summary>
    public static bool Joined(Vector3 a, Vector3 b) => _graph is null || _graph.Joined(To(a), To(b));

    /// <summary>The nearest place somebody from <paramref name="home"/> can walk to.</summary>
    public static Vector3 FloorOf(Vector3 point, Vector3 home) => _graph is null ? point : From(_graph.FloorOf(To(point), To(home)));

    /// <summary>MOVE-08: where a swimmer can climb out toward <paramref name="to"/>: the nearest floor that leads there, little enough over
    /// the surface, and not right overhead.</summary>
    public static Vector3? Shore(Vector3 here, float surface, Vector3 to, IReadOnlyList<Vector3>? not = null)
    {
        if (_graph is null) return null;
        Vector3? best = null; float least = float.MaxValue;
        for (int turn = 0; turn < 24; turn++) for (float r = 3; r < 90; r += 3)
        {
            Vector3 at = (here + Vector3.Forward.Rotated(Vector3.Up, turn * Mathf.Tau / 24) * r) with { Y = surface + .8f }, floor = Floor(default, at);
            float flat = new Vector2(floor.X - here.X, floor.Z - here.Z).Length();
            if (flat >= least || flat < 1.5f || floor.Y < surface - .8f || floor.Y > surface + 2.2f || not?.Any(x => x.DistanceTo(floor) < 4) == true || !Joined(floor, to)) continue;
            // Under a dock its planks are the nearest floor, and no way out.
            if (flat < 7) { Vector3 over = Floor(default, here with { Y = floor.Y }); if (new Vector2(over.X - here.X, over.Z - here.Z).Length() < 1.6f && Math.Abs(over.Y - floor.Y) < .6f) continue; }
            least = flat; best = floor;
        }
        return best;
    }

    /// <summary>A way between two places on the floor. <paramref name="tireless"/> takes the search limit off, for long guides.</summary>
    public static Vector3[] Path(Rid map, Vector3 from, Vector3 to, bool tireless = false)
    {
        if (_graph is not null) return _graph.Path(To(from), To(to), tireless ? int.MaxValue : 4096, hop: tireless).Select(From).ToArray();
        if (!tireless) return NavigationServer3D.MapGetPath(map, from, to, true);
        using var query = new NavigationPathQueryParameters3D { Map = map, StartPosition = from, TargetPosition = to, PathSearchMaxPolygons = 0, PathSearchMaxDistance = 0 };
        using var result = new NavigationPathQueryResult3D();
        NavigationServer3D.QueryPath(query, result);
        return result.Path;
    }
    private static Num To(Vector3 v) => new(v.X, v.Y, v.Z);
    private static Vector3 From(Num v) => new(v.X, v.Y, v.Z);
}
