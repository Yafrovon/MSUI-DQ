using System.Numerics;
using Fps.Core.Navigation;
using Xunit;

namespace Fps.Core.Tests;

/// <summary>DEC-107: the outdoor path graph.</summary>
public class NavGraphTests
{
    /// <summary>A field of unit squares, open where the picture has a dot; x runs right, z down.</summary>
    private static (Vector3[], int[][]) Field(string[] rows, float x0 = 0, float z0 = 0, float y = 0)
    {
        int w = rows[0].Length + 1; var v = new List<Vector3>(); var p = new List<int[]>();
        for (int z = 0; z <= rows.Length; z++) for (int x = 0; x < w; x++) v.Add(new(x0 + x, y, z0 + z));
        for (int z = 0; z < rows.Length; z++) for (int x = 0; x < rows[z].Length; x++) if (rows[z][x] == '.') p.Add([z * w + x, z * w + x + 1, (z + 1) * w + x + 1, (z + 1) * w + x]);
        return (v.ToArray(), p.ToArray());
    }
    private static float Length(Vector3[] w) { float l = 0; for (int i = 1; i < w.Length; i++) l += Vector3.Distance(w[i - 1], w[i]); return l; }

    [Fact] public void OverOpenGroundTheWayIsStraight()
    {
        var g = new NavGraph([Field(Enumerable.Repeat(new string('.', 20), 20).ToArray())]);
        var way = g.Path(new(.5f, 0, .5f), new(18.5f, 0, 13.5f));
        Assert.Equal(2, way.Length);
        Assert.InRange(Length(way), 22.19f, 22.21f);
    }

    [Theory]
    [InlineData(1.5f, 1.5f, 8.5f, 1.5f)] [InlineData(8.5f, 1.5f, 1.5f, 1.5f)] [InlineData(1.5f, 6.5f, 8.5f, 1.5f)] [InlineData(8.5f, 4.5f, 1.5f, 4.5f)]
    public void AWallIsRoundedAtItsCorners(float ax, float az, float bx, float bz)
    {
        string[] map = ["....#.....", "....#.....", "....#.....", "....#.....", "....#.....", "....#.....", "..........", ".........."];
        var way = new NavGraph([Field(map)]).Path(new(ax, 0, az), new(bx, 0, bz));
        Assert.True(Vector3.Distance(way[^1], new(bx, 0, bz)) < .01f);
        // The shortest way touches both corners of the wall's end and nothing else.
        Vector2 a = new(ax, az), b = new(bx, bz), c = new(4, 6), d = new(5, 6); if (ax > bx) (c, d) = (d, c);
        float shortest = az > 6 ? MathF.Min(Vector2.Distance(a, d) + Vector2.Distance(d, b), 99) : Vector2.Distance(a, c) + 1 + Vector2.Distance(d, b);
        Assert.InRange(Length(way), shortest - .01f, shortest * 1.02f);
    }

    [Fact] public void PiecesBakedApartAreJoinedAlongTheirSeam()
    {
        string[] block = Enumerable.Repeat("..........", 10).ToArray();
        var g = new NavGraph([Field(block), Field(block, 10.2f, .37f, .6f)]);
        Assert.True(g.Joins > 5);
        var way = g.Path(new(1, 0, 5), new(19, .6f, 5));
        Assert.True(Vector3.Distance(way[^1], new(19, .6f, 5)) < .01f); Assert.InRange(Length(way), 17.9f, 18.6f);
        Assert.Equal(0, new NavGraph([Field(block), Field(block, 12f)]).Joins); // two yards is a ditch
    }

    [Fact] public void WhatCannotBeReachedIsApproached()
    {
        var g = new NavGraph([Field([".....", "....."]), Field([".....", "....."], 9)]);
        var way = g.Path(new(.5f, 0, .5f), new(12, 0, .5f));
        Assert.InRange(way[^1].X, 4.99f, 5.01f);
        Assert.InRange(g.FloorOf(new(12, 0, 1), new(1, 0, 1)).X, 4.99f, 5.01f);
        Assert.False(g.Joined(new(1, 0, 1), new(12, 0, 1))); Assert.True(g.Joined(new(1, 0, 1), new(4, 0, 1)));
    }

    [Fact] public void ALedgeIsLeftDownwardsOnly()
    {
        string[] block = Enumerable.Repeat("..........", 4).ToArray();
        var g = new NavGraph([Field(block, y: 3), Field(block, 0, 5)]);
        var down = g.Path(new(1, 3, 2), new(9, 0, 8));
        Assert.True(Vector3.Distance(down[0], new(1, 3, 2)) < .01f); Assert.Equal(0, down[1].Y, 3); Assert.True(Vector3.Distance(down[^1], new(9, 0, 8)) < .01f);
        Assert.Equal(3, g.Path(new(1, 3, 2), new(9, 0, 8), hop: false)[^1].Y, 3);
        // A deck close overhead does not hide the floor below: both belong to where the way goes.
        var ship = new NavGraph([Field(block, y: 3), Field(block, 0, 5), Field([".."], 10, 5, 0), Field(block, 12, 5, 0), (new Vector3[] { new(0, 5, 0), new(10, 5, 0), new(10, 5, 4), new(0, 5, 4), new(0, 0, 9), new(10, 0, 9) }, [[0, 1, 2, 3], [3, 2, 5, 4]])]);
        var off = ship.Path(new(1, 3, 2), new(15, 0, 7));
        Assert.True(off.Length > 1 && off[1].Y < .01f, $"{ship.Islands} islands: {string.Join(" ", off)}");
        var up = g.Path(new(9, 0, 8), new(1, 3, 2));
        Assert.Equal(0, up[^1].Y, 3); Assert.Equal(5, up[^1].Z, 3);
    }

    [Fact] public void TheNearestFloorIsTheNearestOfTwoStoreys()
    {
        string[] block = Enumerable.Repeat("......", 6).ToArray();
        var g = new NavGraph([Field(block), Field(block, y: 5)]);
        Assert.Equal(5, g.Floor(new(2.2f, 3.4f, 3)).Y, 3); Assert.Equal(0, g.Floor(new(2.2f, 1.4f, 3)).Y, 3);
        Assert.Equal(6, g.Floor(new(40, 0, 3)).X, 3);
        Assert.Equal(6, g.Floor(new(4000, 0, 3)).X, 3);
    }

    [Fact] public void RandomMazesGiveWaysThatStayOnTheFloor()
    {
        var random = new Random(4);
        for (int round = 0; round < 60; round++)
        {
            string[] map = Enumerable.Range(0, 24).Select(_ => new string(Enumerable.Range(0, 24).Select(_ => random.NextDouble() < .28 ? '#' : '.').ToArray())).ToArray();
            var g = new NavGraph([Field(map)]);
            Vector3 a = g.Floor(new(random.Next(24) + .5f, 0, random.Next(24) + .5f)), b = g.Floor(new(random.Next(24) + .5f, 0, random.Next(24) + .5f));
            var way = g.Path(a, b);
            for (int i = 1; i < way.Length; i++)
                for (float t = 0; t <= 1; t += .02f) { Vector3 p = Vector3.Lerp(way[i - 1], way[i], t); Assert.True(Vector3.Distance(g.Floor(p), p) < .02f, $"round {round}: {p} is off the floor"); }
        }
    }
}
