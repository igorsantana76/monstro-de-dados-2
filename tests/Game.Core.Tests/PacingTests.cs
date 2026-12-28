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
    [InlineData(120, 40, 40)]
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

    [Theory]
    [InlineData(60, new[] { 30, 60, 120, FramePacer.Screen, FramePacer.Unlimited })]
    [InlineData(120, new[] { 30, 40, 60, 120, FramePacer.Screen, FramePacer.Unlimited })]
    [InlineData(144, new[] { 30, 40, 60, 120, FramePacer.Screen, FramePacer.Unlimited })]
    public void TheOptionGoesThroughEveryRate(int refresh, int[] expected)
    {
        int choice = FramePacer.Unlimited;
        Assert.Equal(expected, expected.Select(_ => choice = FramePacer.After(choice, refresh)));
        Assert.Equal(30, FramePacer.After(999, refresh)); // not offered here
    }

    /// <summary>The page's own clock is for everybody; the screen's only for a held browser whose canvas was handed over.</summary>
    [Theory]
    [InlineData(30, true, ClockKind.Page)]
    [InlineData(40, true, ClockKind.Screen)]
    [InlineData(40, false, ClockKind.Page)]
    [InlineData(60, true, ClockKind.Page)]
    [InlineData(120, true, ClockKind.Screen)]
    [InlineData(120, false, ClockKind.Page)]
    [InlineData(FramePacer.Screen, true, ClockKind.Screen)]
    [InlineData(FramePacer.Screen, false, ClockKind.Page)]
    [InlineData(FramePacer.Unlimited, false, ClockKind.Free)]
    public void EachChoiceHasItsClock(int choice, bool ready, ClockKind clock) => Assert.Equal(clock, FramePacer.Clock(choice, ready));

    /// <summary>Asked for by Igor: more frames per second must never end in fewer.</summary>
    [Theory]
    [InlineData(110, 60, false)] // well over 60: nothing to try
    [InlineData(35, 60, true)]   // worse than the usual clock
    [InlineData(35, 34, false)]  // a slow device is slow with both
    public void AClockThatDoesWorseGivesWay(int with, int usual, bool gives)
    {
        var guard = new ClockGuard();
        bool gave = false, tried = false;
        for (float t = 0; t < 30 && !gave;)
        {
            float frame = 1f / (guard.Trying ? usual : with);
            t += frame;
            gave = guard.Update(frame, 60);
            tried |= guard.Trying;
        }
        Assert.Equal((gives, with < 60), (gave, tried));
        Assert.False(guard.Trying && gave);
    }
}
