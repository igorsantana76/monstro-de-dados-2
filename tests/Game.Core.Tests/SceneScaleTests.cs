using Game.Engine;

namespace Game.Core.Tests;

public sealed class SceneScaleTests
{
    private const int Budget = 700_000;

    [Theory]
    [InlineData(1080, 2340, 2)] // phones stay as they were
    [InlineData(720, 1600, 2)]
    [InlineData(1366, 650, 2)]
    [InlineData(1920, 950, 2)]  // a maximised browser used to draw every pixel
    [InlineData(1920, 1080, 2)]
    [InlineData(2560, 1300, 3)]
    [InlineData(3840, 2000, 4)]
    public void AutomaticStartsLightInAnyWindow(int width, int height, int pixel)
    {
        PixelViewport view = PixelViewport.Fit(width, height);
        Assert.Equal(pixel, SceneScale.Start(view, 3, Budget));
        Assert.True((long)width / pixel * (height / pixel) <= Budget * 1.7);
    }

    /// <summary>Runs a machine that needs <paramref name="cost"/> seconds per million scene pixels, plus a fixed part.</summary>
    private static SceneScale Run(float cost, float other, float seconds, int choice = SceneScale.Auto, int target = 60, int refresh = 60)
    {
        PixelViewport view = PixelViewport.Fit(1920, 1080);
        var scale = new SceneScale();
        for (float t = 0; t < seconds;)
        {
            float pixels = 1920 * 1080 / 1e6f / (scale.Pixel * scale.Pixel), frame = MathF.Max(1f / refresh, other + cost * pixels);
            scale.Update(choice, target, view, 3, Budget, 20, frame);
            t += frame;
        }
        return scale;
    }

    [Fact]
    public void AFastMachineKeepsTheScene() => Assert.Equal(2, Run(0.01f, 0.005f, 120).Pixel);

    [Fact]
    public void ASlowMachineGetsFewerPixels() => Assert.True(Run(0.06f, 0.005f, 30).Pixel > 2);

    [Fact]
    public void AHigherTargetTradesPixelsForSpeed()
    {
        // 0.02 s per million pixels: 60 a second at half size, 120 only below that.
        Assert.Equal(2, Run(0.02f, 0.003f, 60, target: 60, refresh: 120).Pixel);
        Assert.True(Run(0.02f, 0.003f, 60, target: 120, refresh: 120).Pixel > 2);
    }

    [Fact]
    public void ItRaisesTheSceneWhenThereIsRoom()
    {
        PixelViewport view = PixelViewport.Fit(1920, 950);
        var scale = new SceneScale();
        for (int i = 0; i < 60 * 40; i++) scale.Update(SceneScale.Auto, 60, view, 3, Budget, 20, 1 / 60f);
        Assert.Equal(1, scale.Pixel); // started at 2
        for (int i = 0; i < 35 * 20; i++) scale.Update(SceneScale.Auto, 60, view, 3, Budget, 20, scale.Pixel == 1 ? 1 / 35f : 1 / 60f);
        Assert.Equal(2, scale.Pixel); // the run got heavier
    }

    [Theory]
    [InlineData(60, new[] { 30, 60 })]
    [InlineData(75, new[] { 30, 60 })]
    [InlineData(119, new[] { 30, 60, 120 })]
    [InlineData(144, new[] { 30, 60, 120 })]
    public void TargetsNeverPassTheScreen(int refresh, int[] offered)
    {
        int target = 30;
        var seen = new List<int>();
        do { seen.Add(target); target = SceneScale.TargetAfter(target, refresh); } while (target != 30);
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

    [Fact]
    public void FewerPixelsThatDoNotHelpAreUndone() => Assert.Equal(2, Run(0.0001f, 0.04f, 25).Pixel);

    [Fact]
    public void AChoiceOfThePlayerIsNeverChanged() => Assert.Equal(1, Run(0.1f, 0.01f, 60, choice: 1).Pixel);

    [Fact]
    public void ThereIsNoCoarserSceneThanThePanel()
    {
        PixelViewport small = PixelViewport.Fit(400, 720);
        Assert.Equal(2, small.Scale);
        int choice = SceneScale.Auto, count = 0;
        do { choice = SceneScale.After(choice, small); count++; } while (choice != SceneScale.Auto);
        Assert.Equal(3, count); // 100%, 50%, automatic
        var scale = new SceneScale();
        scale.Update(4, 60, small, 3, Budget, 20, 0.016f);
        Assert.Equal(2, scale.Pixel);
    }
}
