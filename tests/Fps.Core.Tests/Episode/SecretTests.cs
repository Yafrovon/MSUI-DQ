using Fps.Core.Run;
using Fps.Core.Weapons;
using Xunit;
namespace Fps.Core.Tests.Episode;
public class SecretTests
{
    [Fact]
    public void ReenteringAfterDeathDoesNotCountASecretTwice()
    {
        var run = new RunState(7, WeaponTable.Load(RepoData.Read("data/game/weapons.json")));
        Assert.True(run.DiscoverSecret("supply-room"));
        Assert.False(run.DiscoverSecret("supply-room"));
        Assert.True(run.DiscoverSecret("detention-cells"));
        Assert.Equal(2, run.SecretsFound);
    }
}
