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

    /// <summary>Runs a machine that needs <paramref name="cost"/> seconds per million scene pixels, plus a fixed part.</summary>
    private static SceneScale Run(float cost, float other, float seconds, int chosen = 100, int target = 60, int refresh = 60)
    {
        PixelViewport view = PixelViewport.Fit(1920, 1080);
        var scale = new SceneScale();
        for (float t = 0; t < seconds;)
        {
            float part = scale.Percent / 100f, frame = MathF.Max(1f / refresh, other + cost * 1920 * 1080 / 1e6f * part * part);
            scale.Update(chosen, target, view, 20, frame);
            t += frame;
        }
        return scale;
    }

    [Fact]
    public void AFastMachineKeepsTheScene() => Assert.Equal(100, Run(0.005f, 0.003f, 120).Percent);

    [Fact]
    public void ASlowMachineGetsFewerPixelsButNeverUnder25() => Assert.Equal(25, Run(0.2f, 0.02f, 60).Percent);

    [Theory]
    [InlineData(30, 100)]
    [InlineData(40, 75)]
    [InlineData(60, 50)]
    [InlineData(120, 25)]
    [InlineData(SceneScale.Off, 100)]
    public void AHigherTargetTradesPixelsForSpeed(int target, int percent) =>
        Assert.Equal(percent, Run(0.0145f, 0.002f, 19, target: target, refresh: 120).Percent);

    [Fact]
    public void ItGoesBackUpWhenThereIsRoom()
    {
        PixelViewport view = PixelViewport.Fit(1920, 950);
        var scale = new SceneScale();
        void Play(float seconds, float rate) { for (float t = 0; t < seconds; t += 1 / rate) scale.Update(75, 60, view, 20, scale.Percent > 50 ? 1 / rate : 1 / 60f); }
        Play(10, 35);
        Assert.Equal(50, scale.Percent);
        Play(120, 60);
        Assert.Equal(75, scale.Percent); // and no further than chosen
    }

    [Fact]
    public void FewerPixelsThatDoNotHelpAreUndone()
        => Assert.Equal(100, Run(0.0001f, 0.04f, 25).Percent);

    [Theory]
    [InlineData(60, new[] { 0, 30, 40, 60 })]
    [InlineData(75, new[] { 0, 30, 40, 60 })]
    [InlineData(119, new[] { 0, 30, 40, 60, 120 })]
    [InlineData(144, new[] { 0, 30, 40, 60, 120 })]
    public void TargetsNeverPassTheScreen(int refresh, int[] offered)
    {
        int target = 0;
        var seen = new List<int>();
        do { seen.Add(target); target = SceneScale.TargetAfter(target, refresh); } while (target != 0);
        Assert.Equal(offered, seen);
        Assert.Equal(offered[^1], SceneScale.Target(120, refresh));
    }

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
