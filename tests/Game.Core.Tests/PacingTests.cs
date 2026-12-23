using Game.Engine;
using Xunit;

namespace Game.Core.Tests;

public sealed class PacingTests
{
    [Theory]
    [InlineData(60, 30, 30)]
    [InlineData(60, 60, 60)]
    [InlineData(60, 120, 60)]
    [InlineData(90, 60, 60)]
    [InlineData(120, 30, 30)]
    [InlineData(120, 60, 60)]
    [InlineData(120, 120, 120)]
    [InlineData(144, 60, 60)]
    [InlineData(144, 0, 144)]
    [InlineData(240, 0, 240)]
    [InlineData(360, 0, 360)]
    [InlineData(1000, 0, 1000)]
    [InlineData(1000, 144, 144)]
    [InlineData(120, 144, 120)]
    [InlineData(144, -1, 144)]
    public void DrawsAtTheChosenRateOnAnyScreen(int screen, int choice, int expected)
    {
        var pacer = new FramePacer();
        var random = new Random(3);
        int drawn = 0;
        for (int i = 0; i < screen * 10; i++)
            if (pacer.Due(5 + (i + random.NextDouble() * 0.1) / screen, FramePacer.Limit(choice, screen))) drawn++;
        Assert.InRange(drawn / 10.0, expected * 0.97, expected * 1.03);
    }

    [Fact]
    public void ThePoseChangesEvery66MillisecondsAtAnyFrameRate()
    {
        foreach (int fps in new[] { 30, 60, 120, 240 })
        {
            var poses = new HashSet<float>();
            for (int i = 0; i < fps * 10; i++)
            {
                float time = i / (float)fps, held = AnimationClock.Hold(time, 0.066f);
                Assert.InRange(time - held, -0.0002f, 0.0661f);
                poses.Add(held);
            }
            Assert.InRange(poses.Count, 150, 152);
        }
        Assert.Equal(1.234f, AnimationClock.Hold(1.234f, 0));
    }

    [Fact]
    public void TheOptionGoesThroughEveryRate()
    {
        int choice = 0;
        var seen = new List<int>();
        for (int i = 0; i < 6; i++) seen.Add(choice = FramePacer.After(choice));
        Assert.Equal([30, 60, 120, 144, FramePacer.Auto, FramePacer.Unlimited], seen);
    }

    /// <summary>Chrome on Android holds the page's own clock to 60, and only a clock that waits for nothing goes past the screen.</summary>
    [Theory]
    [InlineData(30, 120, ClockKind.Page)]
    [InlineData(60, 120, ClockKind.Page)]
    [InlineData(120, 120, ClockKind.Screen)]
    [InlineData(120, 144, ClockKind.Screen)]
    [InlineData(144, 120, ClockKind.Free)]
    [InlineData(120, 60, ClockKind.Free)]
    [InlineData(FramePacer.Auto, 60, ClockKind.Screen)]
    [InlineData(FramePacer.Unlimited, 240, ClockKind.Free)]
    public void EachChoiceHasAClockThatReachesIt(int choice, int refresh, ClockKind clock) => Assert.Equal(clock, FramePacer.Clock(choice, refresh));
}
