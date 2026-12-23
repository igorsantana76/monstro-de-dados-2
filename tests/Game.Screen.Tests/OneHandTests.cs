using System.Numerics;
using Game.Core;
using Game.Engine;

namespace Game.Screen.Tests;

/// <summary>The run played by one thumb, by touch, as on a phone.</summary>
[Collection("window")]
public sealed class OneHandTests(GameWindow window)
{
    private static readonly Controls Values = Content.Load("content").Controls;

    private static Hold Choice(int controls, int camera) => new() { Controls = (ControlsChoice)controls, Camera = (CameraChoice)camera };

    private void Phone(int width, int height, Action<Player> test, string save = """{"version":1}""") => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        test(p);
    }, save);

    private static void Slide(Player p, Vector2 by, int frames = 6)
    {
        Vector2 from = new(p.View.Width * 0.5f, p.View.Height * 0.55f);
        p.Finger(0, from);
        for (int i = 1; i <= frames; i++) { p.Finger(1, from + by * i / frames); p.Frames(); }
        p.Finger(2, from + by);
        p.Frames();
    }

    private static Vector2 Walked(Player p, int frames = 10)
    {
        Vector2 from = p.App.Hero!.Value;
        p.Frames(frames);
        return p.App.Hero!.Value - from;
    }

    private static Vector2 Glass(Player p) => new(p.View.Width * 0.5f, p.View.Height * 0.55f);

    /// <summary>Asked for by Igor: upright, one hand and the camera above; on its side, the stick and the camera behind.</summary>
    [Fact]
    public void EachWayUpHasItsDefaults() => Phone(1080, 2340, p =>
    {
        Assert.False(p.App.ChaseShown);
        Slide(p, new Vector2(20, 0));
        Assert.True(Walked(p).X > 5);
        p.Turn(2340, 1080);
        Assert.True(p.App.ChaseShown);
        Assert.Equal(Vector2.Zero, Walked(p));
        Slide(p, new Vector2(-60, 0));
        Assert.Equal(Vector2.Zero, Walked(p)); // a joystick lets go
        p.Turn(1080, 2340);
        Assert.False(p.App.ChaseShown);
        Assert.Equal(Vector2.Zero, Walked(p));
    });

    [Fact]
    public void AComputerKeepsItsOwn() => window.Play(1080, 1920, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        Assert.True(p.App.ChaseShown);
        Slide(p, new Vector2(0, -20));
        Assert.Equal(Vector2.Zero, Walked(p));
    });

    /// <summary>One hand and the camera behind, chosen for both ways up, survive a turn of the phone.</summary>
    [Fact]
    public void ChoicesSurviveATurn() => Phone(2340, 1080, p =>
    {
        foreach ((int w, int h) in new[] { (2340, 1080), (1080, 2340), (2340, 1080) })
        {
            p.Turn(w, h);
            Assert.True(p.App.ChaseShown);
            Slide(p, new Vector2(10, 0));
            p.Tap(Glass(p));
            p.Frames(30);
            if (Walked(p) == Vector2.Zero) p.Tap(Glass(p));
            Assert.True(Walked(p).Length() > 5);
        }
    }, """{"version":1,"upright":{"controls":1,"camera":1},"sideways":{"controls":1,"camera":1}}""");

    [Theory, InlineData(360, 640), InlineData(1080, 2340), InlineData(2340, 1080)]
    public void FromAboveTheHeroGoesWhereTheThumbWent(int width, int height) => Phone(width, height, p =>
    {
        Assert.Equal(Vector2.Zero, Walked(p)); // waits for the first touch
        foreach (Vector2 way in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            Slide(p, way * 25);
            Vector2 went = Walked(p);
            Assert.True(Vector2.Dot(went, way) > 0.95f * went.Length() && went.Length() > 5, $"{way}: {went}");
        }
        // One slide may turn back without lifting.
        Vector2 at = Glass(p);
        p.Finger(0, at);
        for (int i = 0; i < 10; i++) { p.Finger(1, at + new Vector2(4 * i, 0)); p.Frames(); }
        for (int i = 9; i > 1; i--) { p.Finger(1, at + new Vector2(4 * i, 0)); p.Frames(); }
        Assert.True(Walked(p).X < -5);
        p.Finger(2, at);
        p.Frames();
    }, """{"version":1,"upright":{"controls":1,"camera":2},"sideways":{"controls":1,"camera":2}}""");

    [Theory, InlineData(1080, 2340, 1), InlineData(1080, 2340, 2), InlineData(2340, 1080, 1), InlineData(2340, 1080, 2)]
    public void OneTapStopsAndTwoRoll(int width, int height, int camera) => Phone(width, height, p =>
    {
        Slide(p, new Vector2(0, -20));
        float speed = Walked(p, 18).Length();
        Assert.True(speed > 10);
        p.Tap(Glass(p));
        p.Frames(30);
        Assert.Equal(Vector2.Zero, Walked(p));
        p.Tap(Glass(p));
        p.Frames(30);
        Assert.True(Walked(p).Length() > 5);
        p.App.PutHero("512,530"); // room to roll
        Vector2 before = p.App.Hero!.Value;
        p.Tap(Glass(p));
        p.Tap(Glass(p));
        p.Frames(18);
        Assert.True(Vector2.Distance(before, p.App.Hero!.Value) > speed * 2, $"{before} {p.App.Hero} {speed}");
        Assert.True(Walked(p).Length() > 5); // still running, as before the two taps
    }, new Profile { Upright = Choice(1, camera), Sideways = Choice(1, camera) }.Serialize());

    [Theory, InlineData(1080, 2340), InlineData(2340, 1080)]
    public void FromBehindSlidingTurnsAndAQuickSlideDownTurnsAround(int width, int height) => Phone(width, height, p =>
    {
        Slide(p, new Vector2(0, -12)); // the first slide starts the hero, away from the camera
        Assert.True(Walked(p).Y < -5);
        Slide(p, new Vector2(90 / Values.TurnPerPixel, 0), 20);
        Vector2 went = Walked(p);
        Assert.True(went.X > 0.95f * went.Length(), $"{went}");
        Slide(p, new Vector2(0, 40), 4);
        went = Walked(p);
        Assert.True(went.X < -0.95f * went.Length(), $"{went}");
        Slide(p, new Vector2(0, 40), 60); // slowly, it means nothing
        went = Walked(p);
        Assert.True(went.X < -0.95f * went.Length(), $"{went}");
    }, """{"version":1,"upright":{"controls":1,"camera":1},"sideways":{"controls":1,"camera":1}}""");

    [Fact]
    public void ButtonsDoNotStopTheHero() => Phone(1080, 2340, p =>
    {
        Slide(p, new Vector2(20, 0));
        p.Tap("II");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        p.Tap("Continuar");
        p.Frames(5);
        Assert.True(Walked(p).X > 5);
    });

    /// <summary>The tap that hurries the draw before the cards does not stop the hero.</summary>
    [Theory, InlineData(1080, 2340, 1), InlineData(2340, 1080, 2)]
    public void ATapOnTheDrawDoesNotStopTheHero(int width, int height, int camera) => Phone(width, height, p =>
    {
        Slide(p, new Vector2(0, -20));
        p.App.Deal("chest");
        p.Frames(30);
        Assert.True(p.App.Revealing);
        p.Tap(Glass(p));
        p.Frames(20);
        Assert.False(p.App.Revealing);
        p.Tap(Glass(p)); // too soon for the cards
        p.Frames(30);
        p.Tap("Pegar tudo");
        p.Frames(5);
        Assert.True(Walked(p).Length() > 5);
    }, new Profile { Upright = Choice(1, camera), Sideways = Choice(1, camera) }.Serialize());

    /// <summary>The way through the options: every choice is kept.</summary>
    [Theory, InlineData(1080, 2340), InlineData(2340, 1080)]
    public void TheOptionsAreKept(int width, int height) => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        p.App.Open("Options");
        p.Frames(2);
        p.Tap("Controles");
        Assert.Equal(Scene.Controls, p.Seen.Scene);
        // It opens on the way the phone is held now, and the other is one touch away.
        foreach (string button in (string[])["Controles", "Câmera", "Direcional à", "Rolar", "Ult"]) p.Tap(button);
        Profile kept = Profile.Parse(p.Save.Text);
        (Hold now, Hold other) = p.View.Wide ? (kept.Sideways, kept.Upright) : (kept.Upright, kept.Sideways);
        Assert.Equal(p.View.Wide ? (ControlsChoice.OneHand, CameraChoice.Above, 2) : (ControlsChoice.Stick, CameraChoice.Behind, 2), (now.Controls, now.Camera, now.StickSide));
        Assert.Equal((ControlsChoice.Automatic, CameraChoice.Automatic, 0), (other.Controls, other.Camera, other.StickSide));
        Assert.True(kept.NoWallRoll && kept.NoAutoUlt);
        p.Tap(p.View.Wide ? "Vertical" : "Horizontal");
        p.Tap("Câmera");
        kept = Profile.Parse(p.Save.Text);
        Assert.NotEqual(CameraChoice.Automatic, (p.View.Wide ? kept.Upright : kept.Sideways).Camera);
        p.Tap("Voltar");
        Assert.Equal(Scene.Options, p.Seen.Scene);
    });

}
