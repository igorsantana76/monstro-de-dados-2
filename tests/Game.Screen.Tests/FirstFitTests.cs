using Game.Core;
using Game.Engine;

namespace Game.Screen.Tests;

/// <summary>Asked for by Igor: the first time each version of the game opens, it finds the graphics for the device by itself.</summary>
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
            p.App.PretendWork = (level, percent, sight) => level > 1 || percent > 67 || sight > 1 ? 0.04f : 0.02f;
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
            Assert.Equal((2, 67, false), (kept.Quality, kept.Resolution, kept.FitDue(GameApp.FitVersion)));
            Assert.Contains("medium 67%", kept.FitReport);
            Assert.Equal(touch ? 60 : FramePacer.Screen, kept.MaxFps);
            // A phone held upright sees from above, which has no distance to try.
            bool behind = !touch || width > height;
            Assert.Equal(behind ? 2 : 1, kept.Sight);
            Assert.Equal(behind, kept.FitReport.Contains("distancia", StringComparison.Ordinal));
            saved = p.Save.Text;
        }, touch: touch, fits: true);
        window.Play(width, height, p => { p.Frames(2); Assert.NotEqual(Scene.FirstFit, p.Seen.Scene); }, saved, touch: touch, fits: true);
    }

    /// <summary>A device too slow to finish keeps the lightest when the time is up, and the game opens.</summary>
    [Fact]
    [Trait("Group", "graphics")]
    public void TheWaitHasAnEnd() => window.Play(720, 1280, p =>
    {
        p.App.PretendWork = (_, _, _) => 0.0001f; // so little that the settling of each choice never ends
        p.Frames(3 * 41 * 60); // it lands on the least of all, so it is tried three times
        Assert.NotEqual(Scene.FirstFit, p.Seen.Scene);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((1, 50, 1, false), (kept.Quality, kept.Resolution, kept.Sight, kept.FitDue(GameApp.FitVersion)));
    }, touch: true, fits: true);

    /// <summary>Asked for by Igor: a phone goes from 50% with Baixa to 80% with Ultra, a computer up to 200% with the best.</summary>
    [Theory, InlineData(true, 4, 80), InlineData(false, 5, 200)]
    [Trait("Group", "graphics")]
    public void AStrongDeviceGetsTheBestOfItsKind(bool touch, int quality, int percent) => window.Play(1280, 720, p =>
    {
        p.App.PretendWork = (_, _, _) => 0.006f;
        p.Frames(2);
        UntilDone(p);
        p.Frames(2);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((quality, percent, 3), (kept.Quality, kept.Resolution, kept.Sight)); // Alto is the furthest it goes by itself
    }, touch: touch, fits: true);

    /// <summary>Asked for by Igor: when the test lands on the least of all it may have been a bad moment, so it is tried again, up to three times, and the best stays.</summary>
    [Theory, InlineData(1, 5, 150), InlineData(2, 5, 150), InlineData(9, 1, 50)]
    [Trait("Group", "graphics")]
    public void ABadMomentIsTriedAgain(int bad, int quality, int percent) => window.Play(1280, 720, p =>
    {
        int times = 0;
        bool least = false;
        p.App.PretendWork = (level, size, _) =>
        {
            // The search only comes to the least once everything else has failed, and after it a new one begins.
            if (size > 50 && least) (times, least) = (times + 1, false);
            if (size == 50 && level == 0) least = true;
            return times < bad || size > 150 ? 0.05f : 0.01f;
        };
        p.Frames(2);
        UntilDone(p);
        p.Frames(2);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((quality, percent), (kept.Quality, kept.Resolution));
        Assert.Equal(Math.Min(bad, 2), kept.FitReport.Split("de novo").Length - 1);
    }, touch: false, fits: true);

    [Theory]
    [InlineData("""{"version":2,"chips":5}""", true)]
    [InlineData("""{"version":2,"quality":1,"fitTries":102,"fitVersion":"v0.1.0"}""", true)] // every version asks for it again, also from who chose by hand (asked for by Igor)
    [InlineData("""{"version":2,"quality":1,"fitTries":2,"fitVersion":"v0.1.0"}""", true)]
    [InlineData("""{"version":2,"fitTries":102,"fitVersion":"NOW"}""", false)]
    [InlineData("""{"version":2,"fitTries":1,"fitVersion":"NOW"}""", true)]  // closed half way
    [InlineData("""{"version":2,"fitTries":2,"fitVersion":"NOW"}""", false)] // twice: it may be the test that brings the page down
    [Trait("Group", "graphics")]
    public void EveryVersionFitsTheGraphicsOnce(string save, bool due) => window.Play(1920, 1080, p =>
    {
        p.Frames(2);
        Assert.Equal(due ? Scene.FirstFit : Scene.Title, p.Seen.Scene);
    }, save.Replace("NOW", GameApp.FitVersion), fits: true);
}
