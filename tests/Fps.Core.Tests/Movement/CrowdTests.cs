using System.Numerics;
using Fps.Core.Movement;
using Xunit;
namespace Fps.Core.Tests.Movement;

/// <summary>ENEMY-06, DEC-104: a patrol goes round an elemental.</summary>
public class CrowdTests
{
    [Fact]
    public void OnlyWideCreaturesNeedMoreRoomThanTheirCapsule()
    {
        Assert.Equal(0, Crowd.Girth(.65f, .45f)); // a dwarf
        Assert.Equal(1.52f, Crowd.Girth(1.52f, .45f), 3); // the Fireguard Destroyer
        Assert.Equal(1.99f, Crowd.Girth(1.99f, 1.6f), 3); // Roccor
        Assert.Equal(Crowd.WidestKept, Crowd.Girth(4.9f, .95f)); // Bael'Gar's arms do not clear the room
    }

    [Theory]
    [InlineData(0f)] // straight at the middle, where a slide has no side to prefer
    [InlineData(.65f)] // the hounds' route past Roccor
    [InlineData(-1.4f)]
    public void AWalkerGoesRoundAndArrives(float offset)
    {
        const float clearance = 2.5f, speed = 3, dt = 1f / 60;
        var feet = new Vector3(offset, 0, -8); var goal = new Vector3(offset, 0, 8);
        float nearest = float.MaxValue; int ticks = 0;
        while (Vector3.Distance(feet, goal) > .5f && ticks++ < 60 * 12)
        {
            Vector3 v = Vector3.Normalize(goal - feet) * speed;
            v = Crowd.Around(feet, v, speed, [new(Vector3.Zero, clearance)]);
            Assert.True(v.Length() <= speed + .001f);
            feet += v * dt;
            nearest = Math.Min(nearest, feet.Length());
        }
        Assert.True(ticks < 60 * 9, "arrived");
        Assert.True(nearest > clearance * .9f, $"came within {nearest}");
    }

    [Fact]
    public void SomeoneAlreadyInsideIsLetOut()
    {
        var feet = new Vector3(.2f, 0, 0);
        for (int i = 0; i < 90; i++) feet += Crowd.Around(feet, Vector3.Zero, 6, [new(Vector3.Zero, 2)]) / 60;
        Assert.True(feet.Length() > 1.6f);
    }

    [Fact]
    public void FarNeighboursChangeNothing()
    {
        var v = new Vector3(1, 0, 2);
        Assert.Equal(v, Crowd.Around(Vector3.Zero, v, 9, [new(new Vector3(5, 0, 5), 2)]));
    }

    [Fact]
    public void AWalkerPassesAWaypointItCannotReach()
    {
        var patrol = new Patrol([new(Vector3.Zero, 4), new(new Vector3(9, 0, 0), 0)]);
        patrol.Pass();
        Assert.Equal(new Vector3(9, 0, 0), patrol.Target);
        Assert.Null(patrol.WaitingFacing);
    }
}
