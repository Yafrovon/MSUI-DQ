using Fps.Core.Movement;
using Xunit;
namespace Fps.Core.Tests.Movement;
public class SpeedBoostTests
{
    [Fact]
    public void EveryStepScalesDirectionsAndPreservesVerticalMotion()
    {
        for(int boost=0;boost<=50;boost+=5)
        foreach(var input in new[]{new MovementInput(1,0,0,false),new MovementInput(0,1,0,false),new MovementInput(-1,0,0,false),new MovementInput(1,1,0,false)})
        {
            var t=MovementTuning.Default.WithSpeedBoost(boost);var state=MovementState.Rest;
            for(int i=0;i<120;i++)state=QuakeMovement.Step(state,input,Tick.Seconds,t);
            float expected=9*1.2f*(1+boost/100f); // DEC-076: another 20% at every saved setting.
            Assert.InRange(state.HorizontalSpeed,expected*.999f,expected*1.001f);
            var jump=QuakeMovement.Step(state,input with {Jump=true},Tick.Seconds,t);
            var baseJump=QuakeMovement.Step(state,input with {Jump=true},Tick.Seconds,MovementTuning.Default);
            Assert.Equal(baseJump.Velocity.Y,jump.Velocity.Y);
        }
    }
}
