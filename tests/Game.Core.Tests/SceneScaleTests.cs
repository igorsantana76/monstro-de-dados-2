using Game.Engine;

namespace Game.Core.Tests;

public sealed class SceneScaleTests
{
    private static readonly QualityDef[] Levels = Content.Load(SimulationTests.FindContent()).Quality;

    [Theory]
    [InlineData(1080, 2340, "high", 50)] // phones stay as they were
    [InlineData(1920, 950, "high", 50)]  // a maximised browser used to draw every pixel
    [InlineData(1920, 1080, "high", 50)]
    [InlineData(1920, 1080, "low", 25)]
    [InlineData(1920, 1080, "max", 100)]
    [InlineData(3840, 2000, "low", 25)]
    public void AQualityFitsItsBudget(int width, int height, string quality, int percent) =>
        Assert.Equal(percent, SceneScale.ForBudget(PixelViewport.Fit(width, height), Levels.Single(q => q.Id == quality).Pixels));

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
