using System.Numerics;
using Fps.Core.Movement;
using Xunit;
namespace Fps.Core.Tests.Movement;

public class SourceMovementTests
{
    [Fact]
    public void WanderStaysInSourceRadiusAndReplaysAfterReset()
    {
        var wander=new Wander(5,91032);var home=new Vector3(31,-70,18);
        var first=wander.Candidate(home);
        for(int i=0;i<500;i++){var p=wander.Candidate(home);Assert.InRange(Vector3.Distance(p,home),0,5);Assert.Equal(home.Y,p.Y);}
        wander.Reset();Assert.Equal(first,wander.Candidate(home));
        wander.Accept(first);Assert.False(wander.WantsDestination(home+Vector3.UnitY*10,1f/60));
        Assert.False(wander.WantsDestination(first,1f/60)); // source pauses after arrival
        float waited=0;while(!wander.WantsDestination(first,1f/60)&&waited<11)waited+=1f/60;
        Assert.InRange(waited,3.9f,10.1f);
    }
    [Fact]
    public void PatrolWaitsFacesThenLoopsAndResets()
    {
        var patrol=new Patrol(new[]{new PatrolPoint(Vector3.Zero,2,1.2f),new PatrolPoint(Vector3.UnitX*10,0)});
        Assert.False(patrol.Step(Vector3.Zero,.1f));Assert.Equal(1.2f,patrol.WaitingFacing);
        for(int i=0;i<10;i++)Assert.False(patrol.Step(Vector3.Zero,.1f));
        Assert.Equal(0,patrol.Index);
        for(int i=0;i<11;i++)patrol.Step(Vector3.Zero,.1f);
        Assert.Equal(1,patrol.Index);Assert.True(patrol.Step(Vector3.Zero,.1f));
        patrol.Step(Vector3.UnitX*10,.1f);Assert.Equal(0,patrol.Index);
        patrol.Reset();Assert.Equal(0,patrol.Index);Assert.Null(patrol.WaitingFacing);
    }
}
