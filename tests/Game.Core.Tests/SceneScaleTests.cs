using Game.Engine;

namespace Game.Core.Tests;

public sealed class SceneScaleTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    [InlineData(144)]
    public void TheRefreshRateIsMeasured(int screen)
    {
        var meter = new RefreshMeter();
        double now = 1;
        for (int i = 0; i < 400; i++) meter.Tick(now += (i % 13 == 0 ? 3.0 : 1.0) / screen);
        for (int i = 0; i < 200; i++) meter.Tick(now += 3.0 / screen); // a slow stretch
        Assert.Equal(screen, meter.Rate);
    }
}
