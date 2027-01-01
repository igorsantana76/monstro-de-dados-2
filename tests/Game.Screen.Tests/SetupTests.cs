using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>The first questions about controls and camera, answered by touch.</summary>
[Collection("window")]
public sealed class SetupTests(GameWindow window)
{
    private const string Progress = """{"version":2,"gold":77,"cleared":["cabos:1"],"stickSide":2}""";

    private static Hold Read(Player p, bool wide)
    {
        Profile profile = Profile.Parse(p.Save.Text);
        return wide ? profile.Sideways : profile.Upright;
    }

    private static (ControlsChoice, CameraChoice) Of(Hold hold) => (hold.Controls, hold.Camera);

    /// <summary>Touches the nth picture of the page.</summary>
    private static void Pick(Player p, int n)
    {
        Rectangle at = p.Seen.Icons.Where(i => i.Name.StartsWith("setup_", StringComparison.Ordinal)).ElementAt(n).Area;
        p.Tap(new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2));
    }

    /// <summary>Asked for by Igor: also who has progress from an older version is asked, once, and loses nothing.</summary>
    [Theory, InlineData(720, 1280), InlineData(2340, 1080)]
    [Trait("Group", "menus")]
    public void APhoneIsAskedOnceAndOneTouchTakesWhatIsRecommended(int width, int height)
    {
        string? saved = null;
        window.Play(width, height, p =>
        {
            p.Frames(2);
            Assert.Equal(Scene.Setup, p.Seen.Scene);
            ScreenTests.Fits(p);
            p.Tap("Usar o recomendado");
            Assert.Equal(Scene.Title, p.Seen.Scene);
            Assert.Equal((ControlsChoice.OneHand, CameraChoice.Above), Of(Read(p, false)));
            Assert.Equal((ControlsChoice.Stick, CameraChoice.Behind), Of(Read(p, true)));
            Profile kept = Profile.Parse(p.Save.Text);
            Assert.Equal(77, kept.Gold);
            Assert.Equal(["cabos:1"], kept.Cleared);
            saved = p.Save.Text;
        }, Progress, touch: true);
        window.Play(width, height, p =>
        {
            p.Frames(2);
            Assert.Equal(Scene.Title, p.Seen.Scene);
        }, saved, touch: true);
    }

    [Fact]
    [Trait("Group", "menus")]
    public void AComputerIsNotAsked() => window.Play(1920, 1080, p =>
    {
        p.Frames(2);
        Assert.Equal(Scene.Title, p.Seen.Scene);
    });

    /// <summary>Every page fits on every phone, a touch on a picture answers, and each way of holding keeps its own answers.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void TheQuestionsAreAnsweredByPictures(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        ScreenTests.Fits(p);
        p.Tap("Quero escolher");
        ScreenTests.Fits(p);
        Assert.Equal(2, p.Seen.Icons.Count);
        Pick(p, 1); // the stick
        ScreenTests.Fits(p);
        Pick(p, 1); // from behind
        ScreenTests.Fits(p);
        p.Tap("Voltar");
        p.Tap("Voltar");
        Pick(p, 1);
        Pick(p, 1);
        Assert.Equal(GameWindow.Started, p.Save.Text); // nothing is kept until the end
        Pick(p, 0); // on its side, from above: the last question
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Assert.Equal((ControlsChoice.Stick, CameraChoice.Behind), Of(Read(p, false)));
        Assert.Equal((ControlsChoice.Stick, CameraChoice.Above), Of(Read(p, true)));
    }, touch: true);

    /// <summary>Asked for by Igor: one thumb is only seen from above, so its camera is not asked.</summary>
    [Theory, InlineData(720, 1280), InlineData(2340, 1080)]
    [Trait("Group", "menus")]
    public void OneHandHasNoCameraQuestion(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        p.Tap("Quero escolher");
        Pick(p, 0); // one hand
        p.Tap("Voltar");
        Assert.Equal(2, p.Seen.Icons.Count);
        Pick(p, 0);
        Pick(p, 1); // on its side, from behind
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Assert.Equal((ControlsChoice.OneHand, CameraChoice.Above), Of(Read(p, false)));
        Assert.Equal((ControlsChoice.Stick, CameraChoice.Behind), Of(Read(p, true)));
    }, touch: true);

    [Theory, InlineData(720, 1280), InlineData(2340, 1080)]
    [Trait("Group", "menus")]
    public void EachPageHasTheRecommendedAnswer(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        p.Tap("Quero escolher");
        for (int i = 0; i < 2; i++) { Assert.Equal(Scene.Setup, p.Seen.Scene); p.Tap("Recomendado"); }
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Assert.Equal((ControlsChoice.OneHand, CameraChoice.Above), Of(Read(p, false)));
        Assert.Equal((ControlsChoice.Stick, CameraChoice.Behind), Of(Read(p, true)));
        // The same questions are in the options, and leaving them changes nothing.
        string before = p.Save.Text!;
        p.App.Open("Controls");
        p.Frames(2);
        ScreenTests.Fits(p);
        p.Tap("Escolher com imagens");
        ScreenTests.Fits(p);
        p.Tap("Voltar");
        Assert.Equal(Scene.Controls, p.Seen.Scene);
        Assert.Equal(before, p.Save.Text);
    }, touch: true);
}
