using Game.Core;
using Game.Engine;
using Xunit;

namespace Game.Screen.Tests;

/// <summary>"Distância de visão": how far the third person sees, and how the scenery gets simpler on the way.</summary>
[Collection("window")]
public sealed class ViewTests(GameWindow window)
{
    private const string Behind = """{"version":2,"quality":4,"looks":{"sight":SIGHT},"upright":{"controls":2,"camera":1},"sideways":{"camera":1}}""";

    /// <summary>The picture has more in it at each step, and the simple models and the drawings keep it far below the full ones.</summary>
    [Theory, InlineData(1280, 720), InlineData(720, 1280)]
    [Trait("Group", "graphics")]
    public void EachLevelShowsMoreAndSimpleModelsCostLess(int width, int height)
    {
        int[] cost = [.. Enumerable.Range(1, 5).Select(sight =>
        {
            int found = 0;
            window.Play(width, height, p =>
            {
                p.App.AutoStart(0, autopilot: false);
                p.App.PutHero("512,900"); // the whole map lies ahead
                p.Frames(3);
                p.App.LookFromBehind(0, 9);
                p.Frames(2);
                p.Seen.FlatOnly = false; p.Frames(2);
                found = p.App.Triangles;
                ScreenTests.Fits(p);
            }, Behind.Replace("SIGHT", $"{sight}"));
            return found;
        })];
        for (int i = 1; i < 5; i++) Assert.True(cost[i] > cost[i - 1], string.Join(", ", cost));
        Assert.True(cost[4] > cost[2] * 1.8f, string.Join(", ", cost));
    }

    /// <summary>Asked for by Igor: seen from above nothing changes, whatever the distance.</summary>
    [Fact]
    [Trait("Group", "graphics")]
    public void FromAboveTheDistanceChangesNothing()
    {
        int Cost(int sight)
        {
            int found = 0;
            window.Play(720, 1280, p => { p.App.AutoStart(0, autopilot: false); p.Seen.FlatOnly = false; p.Frames(5); found = p.App.Triangles; },
                """{"version":2,"quality":4,"looks":{"sight":SIGHT},"upright":{"controls":2,"camera":2},"sideways":{"camera":2}}""".Replace("SIGHT", $"{sight}"));
            return found;
        }
        Assert.InRange(Cost(1), 1000, 1_000_000);
        Assert.Equal(Cost(1), Cost(5));
    }

    [Theory, InlineData(1280, 720), InlineData(720, 1280)]
    [Trait("Group", "graphics")]
    public void TheDistanceIsChosenInTheVideoOptions(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Advanced");
        p.Frames(2);
        foreach (string name in (string[])["Alto", "Ultra", "Máximo", "Baixo", "Médio"])
        {
            p.Tap("Distância");
            Assert.Contains(p.Seen.Touch, t => t.Label.StartsWith("Distância", StringComparison.Ordinal) && t.Label.EndsWith(name, StringComparison.Ordinal));
            ScreenTests.Fits(p);
        }
        Assert.Equal(2, Profile.Parse(p.Save.Text).Looks["sight"]);
        // Asked for by Igor: a new quality brings its own distance.
        foreach (string name in (string[])["Alto", "Ultra", "Baixo", "Baixo", "Médio"])
        {
            p.App.Open("Graphics");
            p.Frames(2);
            Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Distância", StringComparison.Ordinal));
            p.Tap("Qualidade");
            p.App.Open("Advanced");
            p.Frames(2);
            Assert.Contains(p.Seen.Touch, t => t.Label == $"Distância de visão: {name}");
        }
    });
}
