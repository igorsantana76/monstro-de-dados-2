using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>The Advanced video page offers Automatic / Off and remembers the choice in the save.</summary>
[Collection("window")]
public class MulticoreTests(GameWindow window)
{
    [Theory]
    [InlineData(360, 640)]
    [InlineData(640, 400)]
    [Trait("Group", "menus")]
    public void SeveralCoresOptionTogglesAndPersists(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Advanced");
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Automático");
        p.Tap("Núcleos");
        Assert.Contains("\"threads\":1", p.Save.Text ?? "");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Desligado");
        p.Tap("Núcleos");
        Assert.Contains("\"threads\":0", p.Save.Text ?? "");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Núcleos: Automático");
    });

    private static Color[] World(Player p)
    {
        Image image = Raylib.LoadImageFromTexture(p.Seen.World);
        var pixels = new Color[image.Width * image.Height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Raylib.GetImageColor(image, i % image.Width, i / image.Width);
        Raylib.UnloadImage(image);
        return pixels;
    }

    /// <summary>A crowd from the middle of a run, which nobody interrupts with cards.</summary>
    private static void Crowd(Player p, int map)
    {
        p.App.AutoChoose = true; // the run goes on through cards that appear, so nobody stops it
        p.App.AutoStart(0, autopilot: true, map: map);
        p.App.FastForward(60);
        while (p.App.Run!.Decision is not null) p.App.Run.Choose(0);
        p.App.Run!.Player.Hp = 1e6f;
        p.Frames(2);
    }

    [Theory]
    [InlineData(360, 640, 0)]
    [InlineData(640, 400, 1)]
    [InlineData(640, 400, 2)]
    [Trait("Group", "graphics")]
    public void SeveralThreadsDrawTheSameRun(int width, int height, int map) => window.PlayTwice(width, height, 4, ahead: false, (one, many) =>
    {
        Crowd(one, map);
        Crowd(many, map);
        for (int i = 0; i < 6; i++)
        {
            one.Frames(5);
            many.Frames(5);
            Assert.Equal(one.App.Checksum, many.App.Checksum);
            Assert.True(World(one).AsSpan().SequenceEqual(World(many)), $"the pictures differ in round {i}");
        }
    });

    [Theory]
    [InlineData(360, 640, 2)]
    [InlineData(640, 400, 3)]
    [Trait("Group", "run")]
    public void RulesBesideTheDrawingPlayTheSameRun(int width, int height, int threads) => window.PlayTwice(width, height, threads, ahead: true, (one, many) =>
    {
        Assert.False(one.App.PlaysAhead);
        Assert.True(many.App.PlaysAhead);
        Crowd(one, 0);
        Crowd(many, 0);
        for (int i = 0; i < 240; i++)
        {
            if (i == 100) foreach (Player p in new[] { one, many }) p.App.Kill(); // the end is played beside a drawing as well
            one.Frames();
            many.Frames();
            Assert.Equal(one.App.Run!.StepCount, many.App.Run!.StepCount);
            Assert.Equal(one.App.Checksum, many.App.Checksum);
            if (one.App.Run.Outcome != Outcome.Running) break;
        }
        Assert.NotEqual(Outcome.Running, many.App.Run!.Outcome);
        for (int i = 0; i < 40; i++)
        {
            one.Frames(10);
            many.Frames(10);
            Assert.Equal(one.App.Checksum, many.App.Checksum);
        }
        Assert.Equal(one.Seen.Scene, many.Seen.Scene);
    });

    [Theory]
    [InlineData(360, 640)]
    [InlineData(640, 400)]
    [Trait("Group", "run")]
    public void TheCheerAfterAWinGoesOnBesideTheDrawing(int width, int height) => window.PlayTwice(width, height, 3, ahead: true, (one, many) =>
    {
        foreach (Player p in new[] { one, many })
        {
            p.App.AutoStart(0, autopilot: true, difficulty: 1);
            p.App.WinMap(1);
        }
        for (int i = 0; i < 90; i++)
        {
            one.Frames(10);
            many.Frames(10);
            foreach (Player p in new[] { one, many }) if (p.App.Run!.Decision is not null) p.App.Run.Choose(0);
            // The frame that raises the curtain has already asked for steps, and they are not played.
            Assert.InRange(Math.Abs(one.App.Run!.StepCount - many.App.Run!.StepCount), 0, 2);
        }
        Assert.Equal((one.App.Run!.Outcome, one.App.Run.MapIndex, one.Seen.Scene), (many.App.Run!.Outcome, many.App.Run.MapIndex, many.Seen.Scene));
        Assert.Equal(1, many.App.Run!.MapIndex);
    });

    [Fact]
    [Trait("Group", "run")]
    public void APauseKeepsTheRunWhereItIs() => window.PlayTwice(640, 400, 3, ahead: true, (_, p) =>
    {
        Crowd(p, 0);
        p.Frames(5);
        p.App.Open("Pause");
        p.Frames();
        long steps = p.App.Run!.StepCount;
        p.Frames(20);
        Assert.Equal(steps, p.App.Run!.StepCount);
        p.App.Open("Play");
        p.Frames(20);
        Assert.InRange(p.App.Run!.StepCount - steps, 15, 25);
    });
}
