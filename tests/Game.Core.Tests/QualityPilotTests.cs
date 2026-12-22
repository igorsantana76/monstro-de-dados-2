using Game.Engine;

namespace Game.Core.Tests;

public sealed class QualityPilotTests
{
    /// <summary>A machine that takes <paramref name="cost"/>[level] seconds to draw a frame once, on a screen with vertical sync.</summary>
    private static void Run(QualityPilot pilot, float[] cost, float seconds, bool menu = true, int refresh = 60, bool exhausted = true)
    {
        for (float t = 0; t < seconds;)
        {
            float frame = MathF.Max(1f / refresh, cost[pilot.Level] * pilot.Load);
            pilot.Update(menu, refresh, refresh, exhausted, frame);
            t += frame;
        }
    }

    [Theory]
    [InlineData(1, 4)]      // a strong machine gets everything
    [InlineData(2.5f, 2)]   // 7.5 ms at level 2 leaves room for twice 60; 10 ms at level 3 does not
    [InlineData(6, 0)]
    [InlineData(60, 0)]     // too slow for anything: still the lightest level, never less
    public void ItFindsTheBestLevelWithRoomForTwiceTheScreen(float unit, int level)
    {
        float[] cost = [.. Enumerable.Range(1, 5).Select(i => i * unit / 1000)];
        var pilot = new QualityPilot(5);
        Run(pilot, cost, 60);
        Assert.True(pilot.Settled);
        Assert.Equal(1, pilot.Load);
        Assert.Equal(level, pilot.Level);
        if (level > 0) Assert.True(cost[level] * 2 <= 1 / 60f * 1.09f);
    }

    [Fact]
    public void ARunIsNeverTested()
    {
        var pilot = new QualityPilot(5);
        for (int i = 0; i < 60 * 30; i++) { pilot.Update(false, 60, 60, true, 1 / 60f); Assert.Equal(1, pilot.Load); }
        Assert.Equal(1, pilot.Level);
    }

    [Fact]
    public void ASlowRunLowersTheQualityOnlyAfterTheSceneSizeCannotHelp()
    {
        float[] cost = [0.01f, 0.03f, 0.04f, 0.05f, 0.06f];
        var pilot = new QualityPilot(5);
        pilot.Resume(3);
        Run(pilot, cost, 30, menu: false, exhausted: false);
        Assert.Equal(3, pilot.Level);
        Run(pilot, cost, 60, menu: false);
        Assert.Equal(0, pilot.Level);
    }

    [Theory]
    [InlineData(60, 60, 2)]
    [InlineData(60, 30, 4)]
    [InlineData(144, 60, 5)]
    [InlineData(144, 144, 2)]
    public void TheTestIsWorthTwiceTheScreen(int refresh, int pace, int load) => Assert.Equal(load, QualityPilot.LoadFor(refresh, pace));
}
