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
            p.App.PretendWork = (level, _) => level > 1 ? 0.03f : 0.02f;
            p.Frames(2);
            Assert.Equal(Scene.FirstFit, p.Seen.Scene);
            ScreenTests.Fits(p);
            // Pictures and words of the game hide the test: nothing on the glass speaks of it.
            Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Preparando", StringComparison.Ordinal));
            Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("Testando", StringComparison.Ordinal) || t.Text.Contains('%'));
            Assert.Equal(["Pular"], p.Seen.Touch.Select(t => t.Label));
            p.Frames(40);
            p.Turn(height, width); // begins again, for the new shape
            p.Frames(10);
            p.Turn(width, height);
            UntilDone(p);
            p.Frames(2);
            Assert.Equal(touch ? Scene.Setup : Scene.Title, p.Seen.Scene);
            Profile kept = Profile.Parse(p.Save.Text);
            Assert.Equal((2, 75, false), (kept.Quality, kept.Resolution, kept.FitDue));
            Assert.Contains("medium 75%", kept.FitReport);
            saved = p.Save.Text;
        }, touch: touch, fits: true);
        window.Play(width, height, p => { p.Frames(2); Assert.NotEqual(Scene.FirstFit, p.Seen.Scene); }, saved, touch: touch, fits: true);
    }

    [Fact]
    [Trait("Group", "graphics")]
    public void SkippingKeepsTheUsualGraphics() => window.Play(1920, 1080, p =>
    {
        p.Frames(5);
        p.Tap("Pular");
        p.Frames(2);
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((Profile.DefaultQuality, 100, false), (kept.Quality, kept.Resolution, kept.FitDue));
    }, fits: true);

    [Theory]
    [InlineData("""{"version":1,"chips":5}""", true)]        // an older save whose graphics were never touched
    [InlineData("""{"version":1,"quality":1}""", false)]     // chosen by the person
    [InlineData("""{"version":1,"resolution":50}""", false)]
    [InlineData("""{"version":1,"looks":{"shadows":0}}""", false)]
    [InlineData("""{"version":1,"fitTries":1}""", true)]     // closed half way
    [InlineData("""{"version":1,"fitTries":2}""", false)]    // twice: it may be the test that brings the page down
    [InlineData("""{"version":1,"fitTries":100,"quality":1,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", true)]  // chosen by the first, too severe test
    [InlineData("""{"version":1,"fitTries":100,"quality":4,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", false)] // and then changed by hand
    [InlineData("""{"version":1,"fitTries":100}""", false)]  // skipped
    [InlineData("""{"version":1,"fitTries":101,"quality":1,"resolution":25,"fitReport":"1440x2760: low 25% 49 fps (nao) -> low 25%"}""", false)]
    [Trait("Group", "graphics")]
    public void WhoChoseTheirGraphicsKeepsThem(string save, bool due) => window.Play(1920, 1080, p =>
    {
        p.Frames(2);
        Assert.Equal(due ? Scene.FirstFit : Scene.Title, p.Seen.Scene);
    }, save, fits: true);
}
