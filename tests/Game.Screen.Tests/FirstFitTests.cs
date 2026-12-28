using Game.Core;
using Game.Engine;

namespace Game.Screen.Tests;

/// <summary>Asked for by Igor: the first time the game opens, it finds the graphics for the device by itself.</summary>
[Collection("window")]
public sealed class FirstFitTests(GameWindow window)
{
    private static void UntilDone(Player p)
    {
        for (int i = 0; i < 3000 && p.Seen.Scene == Scene.FirstFit; i++)
        {
            p.Frames();
            if (i % 60 == 0 && p.Seen.Scene == Scene.FirstFit) ScreenTests.Fits(p);
        }
    }

    [Theory, InlineData(720, 1280, true), InlineData(1280, 720, true), InlineData(1920, 1080, false), InlineData(480, 320, true)]
    [Trait("Group", "graphics")]
    public void TheFirstOpeningChoosesTheGraphicsOnce(int width, int height, bool touch)
    {
        string? saved = null;
        window.Play(width, height, p =>
        {
            p.App.PretendWork = (level, percent) => level > 1 || percent > 67 ? 0.04f : 0.02f;
            p.Frames(2);
            Assert.Equal(Scene.FirstFit, p.Seen.Scene);
            ScreenTests.Fits(p);
            // Pictures and words of the game hide the test: nothing on the glass speaks of it.
            Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Preparando", StringComparison.Ordinal));
            Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("Testando", StringComparison.Ordinal) || t.Text.Contains('%'));
            Assert.Empty(p.Seen.Touch); // it cannot be left (asked for by Igor)
            p.Frames(40);
            p.Turn(height, width); // begins again, for the new shape
            p.Frames(10);
            p.Turn(width, height);
            UntilDone(p);
            p.Frames(2);
            Assert.Equal(touch ? Scene.Setup : Scene.Title, p.Seen.Scene);
            Profile kept = Profile.Parse(p.Save.Text);
            Assert.Equal((2, 67, false), (kept.Quality, kept.Resolution, kept.FitDue));
            Assert.Contains("medium 67%", kept.FitReport);
            Assert.Equal(touch ? 60 : 120, kept.MaxFps);
            saved = p.Save.Text;
        }, touch: touch, fits: true);
        window.Play(width, height, p => { p.Frames(2); Assert.NotEqual(Scene.FirstFit, p.Seen.Scene); }, saved, touch: touch, fits: true);
    }

    /// <summary>A device too slow to finish keeps the lightest when the time is up, and the game opens.</summary>
    [Fact]
    [Trait("Group", "graphics")]
    public void TheWaitHasAnEnd() => window.Play(720, 1280, p =>
    {
        p.App.PretendWork = (_, _) => 0.0001f; // so little that the settling of each choice never ends
        p.Frames(41 * 60);
        Assert.NotEqual(Scene.FirstFit, p.Seen.Scene);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((1, 33, false), (kept.Quality, kept.Resolution, kept.FitDue));
    }, touch: true, fits: true);

    [Theory]
    [InlineData("""{"version":2,"chips":5}""", true)]        // an older save whose graphics were never touched
    [InlineData("""{"version":2,"quality":1}""", false)]     // chosen by the person
    [InlineData("""{"version":2,"resolution":50}""", false)]
    [InlineData("""{"version":2,"looks":{"shadows":0}}""", false)]
    [InlineData("""{"version":2,"fitTries":1}""", true)]     // closed half way
    [InlineData("""{"version":2,"fitTries":2}""", false)]    // twice: it may be the test that brings the page down
    [InlineData("""{"version":2,"fitTries":100,"quality":1,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", true)]  // chosen by the first, too severe test
    [InlineData("""{"version":2,"fitTries":100,"quality":4,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", false)] // and then changed by hand
    [InlineData("""{"version":2,"fitTries":100}""", false)]  // skipped
    [InlineData("""{"version":2,"fitTries":101,"quality":3,"resolution":75,"fitReport":"1440x2760: high 75% 49 fps -> high 75%"}""", true)]  // chosen by the rules before decision 84
    [InlineData("""{"version":2,"fitTries":102,"quality":1,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", false)]
    [Trait("Group", "graphics")]
    public void WhoChoseTheirGraphicsKeepsThem(string save, bool due) => window.Play(1920, 1080, p =>
    {
        p.Frames(2);
        Assert.Equal(due ? Scene.FirstFit : Scene.Title, p.Seen.Scene);
    }, save, fits: true);
}
