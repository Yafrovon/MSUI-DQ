using System.Numerics;

namespace Fps.Core.Navigation;

/// <summary>
/// DEC-107. Walking over an open zone: the baked floor polygons, who borders whom, and a way between two of them (A* over the
/// polygons, then the string pulled tight). The engine's server goes through all of a zone's 160,000 polygons for every
/// question; this looks in a grid and expands only what lies toward the goal. Engine-free, one thread, no allocation per step.
/// </summary>
public sealed class NavGraph
{
    private readonly record struct Link(int To, Vector3 A, Vector3 B);
    private readonly Vector3[] _v; private readonly int[] _start, _index;
    private readonly Link[][] _links;
    private readonly Dictionary<(int, int), List<int>> _grid = [];
    private readonly int[] _island;
    private readonly float[] _cost; private readonly int[] _from, _via, _seen, _closed; private readonly Vector3[] _entry; private int _stamp;
    private readonly PriorityQueue<int, float> _open = new();
    private const float Cell = 8;
    /// <summary>How far to the side a floor below a ledge may begin.</summary>
    private const float Hop = 8;
    public int Polygons => _start.Length - 1;
    public int Joins { get; }
    public int Islands { get; }
    /// <summary>Polygons the last question opened (evidence).</summary>
    public int LastOpened { get; private set; }

    /// <param name="pieces">Separately baked pieces of floor: vertices, and polygons as convex rings of indices. Pieces meet by
    /// shared corners, or by free edges that run along each other within <paramref name="margin"/>.</param>
    public NavGraph(IEnumerable<(Vector3[] Vertices, int[][] Polygons)> pieces, float margin = 1.25f)
    {
        var points = new List<Vector3>(); var weld = new Dictionary<(int, int, int), int>(); var start = new List<int> { 0 }; var index = new List<int>(); var piece = new List<int>(); int number = 0;
        foreach (var (vertices, polygons) in pieces)
        {
            var map = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = ((int)MathF.Round(vertices[i].X * 64), (int)MathF.Round(vertices[i].Y * 64), (int)MathF.Round(vertices[i].Z * 64));
                if (!weld.TryGetValue(key, out map[i])) { weld[key] = map[i] = points.Count; points.Add(vertices[i]); }
            }
            foreach (int[] p in polygons)
            {
                int before = index.Count;
                foreach (int k in p) if (index.Count == before || index[^1] != map[k]) index.Add(map[k]);
                if (index.Count > before && index[^1] == index[before]) index.RemoveAt(index.Count - 1);
                if (index.Count - before < 3) { index.RemoveRange(before, index.Count - before); continue; }
                start.Add(index.Count); piece.Add(number);
            }
            number++;
        }
        _v = points.ToArray(); _start = start.ToArray(); _index = index.ToArray();
        int n = Polygons;
        var links = new List<Link>[n]; for (int i = 0; i < n; i++) links[i] = [];
        var edges = new Dictionary<(int, int), int>();
        for (int p = 0; p < n; p++)
            for (int e = _start[p]; e < _start[p + 1]; e++)
            {
                int a = _index[e], b = _index[e + 1 < _start[p + 1] ? e + 1 : _start[p]]; var key = a < b ? (a, b) : (b, a);
                if (!edges.TryGetValue(key, out int other)) edges[key] = p;
                else if (other >= 0 && other != p) { links[p].Add(new(other, _v[a], _v[b])); links[other].Add(new(p, _v[a], _v[b])); edges[key] = -1; }
            }
        // Free edges of different pieces that run along each other: the seams between squares.
        var free = new Dictionary<(int, int), List<(int P, Vector3 A, Vector3 B)>>(); int joins = 0;
        const float bucket = 4;
        foreach (var ((a, b), p) in edges)
        {
            if (p < 0) continue;
            Vector3 u = _v[a], w = _v[b]; var mine = (P: p, A: u, B: w);
            int x0 = (int)MathF.Floor((MathF.Min(u.X, w.X) - margin) / bucket), x1 = (int)MathF.Floor((MathF.Max(u.X, w.X) + margin) / bucket), z0 = (int)MathF.Floor((MathF.Min(u.Z, w.Z) - margin) / bucket), z1 = (int)MathF.Floor((MathF.Max(u.Z, w.Z) + margin) / bucket);
            if (number > 1)
            {
                var met = new HashSet<(int, Vector3)>();
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                {
                    if (!free.TryGetValue((x, z), out var near)) continue;
                    foreach (var other in near)
                        if (piece[other.P] != piece[p] && met.Add((other.P, other.A)) && Join(mine.A, mine.B, other.A, other.B, margin, out Vector3 s, out Vector3 t))
                        { links[p].Add(new(other.P, s, t)); links[other.P].Add(new(p, s, t)); joins++; }
                }
            }
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!free.TryGetValue((x, z), out var list)) free[(x, z)] = list = []; list.Add(mine); }
        }
        Joins = joins;
        _links = links.Select(l => l.ToArray()).ToArray();
        // Which polygons can reach each other at all, so that a goal behind a wall never costs a search of the whole zone.
        _island = new int[n]; var flood = new Stack<int>();
        for (int p = 0; p < n; p++)
        {
            if (_island[p] != 0) continue;
            Islands++; _island[p] = Islands; flood.Push(p);
            while (flood.TryPop(out int q)) foreach (Link l in _links[q]) if (_island[l.To] == 0) { _island[l.To] = Islands; flood.Push(l.To); }
        }
        for (int p = 0; p < n; p++)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = x0, z1 = x1;
            for (int e = _start[p]; e < _start[p + 1]; e++) { var c = _v[_index[e]]; x0 = MathF.Min(x0, c.X); x1 = MathF.Max(x1, c.X); z0 = MathF.Min(z0, c.Z); z1 = MathF.Max(z1, c.Z); }
            for (int x = G(x0); x <= G(x1); x++) for (int z = G(z0); z <= G(z1); z++) { if (!_grid.TryGetValue((x, z), out var list)) _grid[(x, z)] = list = []; list.Add(p); }
        }
        _cost = new float[n]; _from = new int[n]; _via = new int[n]; _seen = new int[n]; _closed = new int[n]; _entry = new Vector3[n];
    }
    private static int G(float v) => (int)MathF.Floor(v / Cell);

    /// <summary>The stretch two edges share, or false when they are too far apart or side by side only at a point.</summary>
    private static bool Join(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float margin, out Vector3 s, out Vector3 t)
    {
        s = t = default; Vector3 along = b - a; float len = along.LengthSquared(); if (len < 1e-6f) return false;
        float r1 = Vector3.Dot(along, c - a) / len, r2 = Vector3.Dot(along, d - a) / len;
        if (r1 < 0 && r2 < 0 || r1 > 1 && r2 > 1 || MathF.Abs(r2 - r1) < 1e-5f) return false;
        Vector3 On(float r) => a + along * r; Vector3 Other(float r) => c + (d - c) * ((r - r1) / (r2 - r1));
        float lo = MathF.Max(0, MathF.Min(r1, r2)), hi = MathF.Min(1, MathF.Max(r1, r2));
        if ((hi - lo) * MathF.Sqrt(len) < .05f) return false;
        if (Vector3.Distance(On(lo), Other(lo)) > margin || Vector3.Distance(On(hi), Other(hi)) > margin) return false;
        s = (On(lo) + Other(lo)) * .5f; t = (On(hi) + Other(hi)) * .5f; return true;
    }

    // ── the nearest floor ────────────────────────────────────────────────────

    /// <summary>Whether the floor nearest to one place and the floor nearest to another belong together.</summary>
    public bool Joined(Vector3 a, Vector3 b) { int p = Nearest(a, out _), q = Nearest(b, out _); return p >= 0 && q >= 0 && _island[p] == _island[q]; }

    /// <summary>The nearest floor that can be walked to from <paramref name="home"/>.</summary>
    public Vector3 FloorOf(Vector3 point, Vector3 home) { int h = Nearest(home, out _); return h < 0 ? point : Nearest(point, out Vector3 at, _island[h]) < 0 ? point : at; }

    public Vector3 Floor(Vector3 point) => Nearest(point, out Vector3 at) < 0 ? point : at;

    private int Nearest(Vector3 point, out Vector3 at, int island = 0, float top = float.MaxValue)
    {
        int best = -1; float least = float.MaxValue; at = point; int cx = G(point.X), cz = G(point.Z);
        for (int ring = 0; ring < 64; ring++)
        {
            // Everything in this ring is at least so far away; once something nearer is known the search is over.
            float reach = (ring - 1) * Cell + MathF.Min(MathF.Min(point.X - cx * Cell, (cx + 1) * Cell - point.X), MathF.Min(point.Z - cz * Cell, (cz + 1) * Cell - point.Z));
            if (ring > 0 && best >= 0 && reach > 0 && reach * reach > least) break;
            for (int x = cx - ring; x <= cx + ring; x++)
                for (int z = cz - ring; z <= cz + ring; z += Math.Abs(x - cx) == ring || ring == 0 ? 1 : 2 * ring)
                {
                    if (!_grid.TryGetValue((x, z), out var list)) continue;
                    foreach (int p in list) { if (island != 0 && _island[p] != island) continue; Vector3 c = Closest(p, point); if (c.Y > top) continue; float d = Vector3.DistanceSquared(c, point); if (d < least) { least = d; best = p; at = c; } }
                }
        }
        // Far outside the floor (512 yards): every polygon, once.
        if (best < 0 && top == float.MaxValue) for (int p = 0; p < Polygons; p++) { if (island != 0 && _island[p] != island) continue; Vector3 c = Closest(p, point); float d = Vector3.DistanceSquared(c, point); if (d < least) { least = d; best = p; at = c; } }
        return best;
    }

    private Vector3 Closest(int p, Vector3 q)
    {
        Vector3 a = _v[_index[_start[p]]], best = a; float least = float.MaxValue;
        for (int e = _start[p] + 1; e + 1 < _start[p + 1]; e++)
        {
            Vector3 c = OnTriangle(q, a, _v[_index[e]], _v[_index[e + 1]]); float d = Vector3.DistanceSquared(c, q);
            if (d < least) { least = d; best = c; }
        }
        return best;
    }
    private static Vector3 OnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        // Ericson, Real-Time Collision Detection 5.1.5.
        Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap); if (d1 <= 0 && d2 <= 0) return a;
        Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
        Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float k = 1 / (va + vb + vc); return a + ab * (vb * k) + ac * (vc * k);
    }

    // ── a way ────────────────────────────────────────────────────────────────

    /// <summary>Corners from start to goal, or to the nearest place that can be reached; to the nearest one seen when the search
    /// is cut off after <paramref name="most"/> polygons. Empty only when there is no floor.</summary>
    /// <param name="hop">May leave a ledge downwards. The player's guide does; an enemy waits at the edge.</param>
    public Vector3[] Path(Vector3 from, Vector3 to, int most = int.MaxValue, bool hop = true)
    {
        LastOpened = 0;
        int first = Nearest(from, out Vector3 a), last = Nearest(to, out Vector3 b);
        if (first < 0 || last < 0) return [];
        Vector3? ledge = null;
        if (_island[first] != _island[last])
        {
            // Off a ledge: a body can hop down to a floor that leads there, never up to one.
            int below = Nearest(a, out Vector3 landing, _island[last], a.Y + .8f);
            float gap = new Vector2(landing.X - a.X, landing.Z - a.Z).Length();
            if (hop && below >= 0 && gap < Hop) { ledge = a; first = below; a = landing; }
            // No way there: go to the nearest place there is a way to.
            else { last = Nearest(to, out b, _island[first]); if (last < 0) return []; }
        }
        if (first == last) return ledge is { } edge ? [edge, a, b] : [a, b];
        _stamp++; _open.Clear(); _seen[first] = _stamp; _cost[first] = 0; _from[first] = -1; _via[first] = -1; _entry[first] = a; _open.Enqueue(first, 0);
        int near = first; float nearest = Vector3.DistanceSquared(a, b);
        while (_open.TryDequeue(out int p, out _))
        {
            if (_closed[p] == _stamp) continue;
            _closed[p] = _stamp;
            if (p == last) { near = p; break; }
            float d = Vector3.DistanceSquared(Closest(p, b), b); if (d < nearest) { nearest = d; near = p; }
            if (++LastOpened > most) break;
            Vector3 here = _entry[p]; var links = _links[p];
            for (int i = 0; i < links.Length; i++)
            {
                int q = links[i].To; if (_closed[q] == _stamp) continue;
                Vector3 at = OnSegment(here, links[i].A, links[i].B); float cost = _cost[p] + Vector3.Distance(here, at);
                if (_seen[q] == _stamp && _cost[q] <= cost) continue;
                _seen[q] = _stamp; _cost[q] = cost; _from[q] = p; _via[q] = i; _entry[q] = at;
                _open.Enqueue(q, cost + Vector3.Distance(at, b));
            }
        }
        if (near != last) b = Closest(near, b);
        var gates = new List<(Vector3 A, Vector3 B)>();
        for (int p = near; _from[p] >= 0; p = _from[p]) { var l = _links[_from[p]][_via[p]]; gates.Add((l.A, l.B)); }
        gates.Reverse();
        var way = Straighten(Pull(a, b, gates));
        return ledge is { } top ? [top, ..way] : way;
    }
    private static Vector3 OnSegment(Vector3 p, Vector3 a, Vector3 b) { Vector3 d = b - a; float l = d.LengthSquared(); return l < 1e-9f ? a : a + d * Math.Clamp(Vector3.Dot(p - a, d) / l, 0, 1); }

    /// <summary>The string through the gates (Mononen's funnel, seen from above).</summary>
    private static Vector3[] Pull(Vector3 from, Vector3 to, List<(Vector3 A, Vector3 B)> gates)
    {
        static float Side(Vector3 a, Vector3 b, Vector3 c) => (b.X - a.X) * (c.Z - a.Z) - (c.X - a.X) * (b.Z - a.Z);
        var left = new Vector3[gates.Count + 1]; var right = new Vector3[gates.Count + 1];
        Vector3 back = from;
        for (int i = 0; i < gates.Count; i++)
        {
            var (a, b) = gates[i]; Vector3 mid = (a + b) * .5f;
            // Which end is on the left is judged by where the way goes through this gate.
            Vector3 next = i + 1 < gates.Count ? (gates[i + 1].A + gates[i + 1].B) * .5f : to; Vector3 dir = next - back;
            if ((a.X - mid.X) * dir.Z - (a.Z - mid.Z) * dir.X >= 0) { left[i] = a; right[i] = b; } else { left[i] = b; right[i] = a; }
            back = mid;
        }
        left[^1] = right[^1] = to;
        var way = new List<Vector3> { from }; Vector3 apex = from, l = from, r = from; int li = -1, ri = -1; bool open = false;
        for (int i = 0; i < left.Length; i++)
        {
            Vector3 nl = left[i], nr = right[i];
            if (!open) { l = nl; r = nr; li = ri = i; open = true; continue; }
            // side > 0: the point is to the right of the ray, looking along it with +Z down the page
            if (Side(apex, r, nr) <= 0)
            {
                if (Flat(apex, r) || Side(apex, l, nr) > 0) { r = nr; ri = i; }
                else { way.Add(l); apex = l; i = li; open = false; continue; }
            }
            if (Side(apex, l, nl) >= 0)
            {
                if (Flat(apex, l) || Side(apex, r, nl) < 0) { l = nl; li = i; }
                else { way.Add(r); apex = r; i = ri; open = false; continue; }
            }
        }
        if (way.Count == 0 || Vector3.DistanceSquared(way[^1], to) > 1e-4f) way.Add(to);
        return way.ToArray();
    }
    /// <summary>The search picks polygons by their near edges, so over even ground its corridor can lean off the straight line.
    /// Corners that can be passed by without leaving the floor are dropped.</summary>
    private Vector3[] Straighten(Vector3[] way)
    {
        if (way.Length < 3) return way;
        var kept = new List<Vector3> { way[0] };
        for (int i = 0; i < way.Length - 1;)
        {
            int j = i + 1; int start = Nearest(way[i], out _);
            for (int k = Math.Min(way.Length - 1, i + 8); k > j; k--) if (Clear(start, way[i], way[k])) { j = k; break; }
            kept.Add(way[j]); i = j;
        }
        return kept.ToArray();
    }

    /// <summary>Whether a straight walk stays on the floor: polygon to polygon through the gates the line crosses.</summary>
    private bool Clear(int p, Vector3 a, Vector3 b)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z, at = 0; int came = -1;
        for (int steps = 0; steps < 400; steps++)
        {
            Vector3 c = Closest(p, b); if (MathF.Abs(c.X - b.X) + MathF.Abs(c.Z - b.Z) < 2e-3f && MathF.Abs(c.Y - b.Y) < 1.5f) return true;
            int next = -1; float far = at;
            foreach (Link l in _links[p])
            {
                if (l.To == came) continue;
                float ex = l.B.X - l.A.X, ez = l.B.Z - l.A.Z, det = dx * ez - dz * ex; if (MathF.Abs(det) < 1e-7f) continue;
                float t = ((l.A.X - a.X) * ez - (l.A.Z - a.Z) * ex) / det, s = ((l.A.X - a.X) * dz - (l.A.Z - a.Z) * dx) / det;
                if (s < -1e-4f || s > 1.0001f || t < at - 1e-4f || t > 1.0001f || next >= 0 && t <= far) continue;
                far = t; next = l.To;
            }
            if (next < 0) return false;
            came = p; p = next; at = far;
        }
        return false;
    }
    private static bool Flat(Vector3 a, Vector3 b) { float x = a.X - b.X, z = a.Z - b.Z; return x * x + z * z < 1e-6f; }
}
