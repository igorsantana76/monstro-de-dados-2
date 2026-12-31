using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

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

    /// <summary>Slides a thumb and leaves it on the glass.</summary>
    private static void Slide(Player p, Vector2 by, int frames = 6)
    {
        Vector2 from = Glass(p);
        p.Finger(0, from);
        for (int i = 1; i <= frames; i++) { p.Finger(1, from + by * i / frames); p.Frames(); }
    }

    private static void Lift(Player p)
    {
        p.Finger(2, Glass(p));
        p.Frames(2);
    }

    /// <summary>How far the hero goes while a thumb slides and stays, and that lifting it stops the hero.</summary>
    private static Vector2 SlideAndLift(Player p, Vector2 by, int frames = 6)
    {
        Slide(p, by, frames);
        Vector2 went = Walked(p);
        Lift(p);
        Assert.Equal(Vector2.Zero, Walked(p));
        return went;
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
        p.Turn(2340, 1080); // the thumb that stayed belongs to the old layout
        Assert.True(p.App.ChaseShown);
        Assert.Equal(Vector2.Zero, Walked(p));
        Lift(p);
        Slide(p, new Vector2(-60, 0));
        Lift(p);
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
        // As a phone on its side, even with a tall window: the stick on the left, fixed as was saved.
        Slide(p, new Vector2(0, -20));
        Assert.Equal(Vector2.Zero, Walked(p));
        Lift(p);
        Vector2 stick = new(46, p.View.Height - 50);
        p.Finger(0, stick);
        p.Finger(1, stick + new Vector2(0, -20));
        Assert.True(Walked(p) != Vector2.Zero);
        p.Finger(2, stick);
        p.Frames(2);
        Assert.Equal(Vector2.Zero, Walked(p));
    }, """{"version":2,"wideStick":1,"upright":{"controls":1},"sideways":{"controls":1}}""");

    /// <summary>One hand and the camera behind, saved for both ways up: upright they survive a turn of the phone.</summary>
    [Fact]
    public void ChoicesSurviveATurn() => Phone(1080, 2340, p =>
    {
        foreach ((int w, int h) in new[] { (1080, 2340), (2340, 1080), (1080, 2340) })
        {
            p.Turn(w, h);
            // Upright it is one hand; on its side the stick.
            Assert.True(p.App.ChaseShown);
            // On its side the saved one hand does not count: a slide in the middle of the glass does nothing.
            float went = SlideAndLift(p, new Vector2(10, 0)).Length();
            Assert.True(w < h ? went > 5 : went == 0, $"{w}x{h}: {went}");
        }
    }, """{"version":2,"wideStick":1,"upright":{"controls":1,"camera":1},"sideways":{"controls":1,"camera":1}}""");

    [Theory, InlineData(360, 640), InlineData(1080, 2340)]
    public void FromAboveTheHeroGoesWhereTheThumbWent(int width, int height) => Phone(width, height, p =>
    {
        Assert.Equal(Vector2.Zero, Walked(p)); // waits for the first touch
        // Half a turn takes some of the first steps: the body has weight.
        foreach (Vector2 way in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            Vector2 went = SlideAndLift(p, way * 25);
            Assert.True(Vector2.Dot(went, way) > 0.95f * went.Length() && went.Length() > 3, $"{way}: {went}");
        }
        // One slide may turn back without lifting.
        Vector2 at = Glass(p);
        p.Finger(0, at);
        for (int i = 0; i < 10; i++) { p.Finger(1, at + new Vector2(4 * i, 0)); p.Frames(); }
        for (int i = 9; i > 1; i--) { p.Finger(1, at + new Vector2(4 * i, 0)); p.Frames(); }
        p.Frames(6); // time for the body to come round
        Assert.True(Walked(p).X < -5);
        p.Finger(2, at);
        p.Frames();
    }, """{"version":2,"upright":{"controls":1,"camera":2},"sideways":{"controls":1,"camera":2}}""");

    /// <summary>Asked for by Igor: the hero walks only while the finger is on the screen.</summary>
    [Theory, InlineData(1080, 2340, 1), InlineData(1080, 2340, 2), InlineData(360, 640, 1)]
    public void TheHeroWalksOnlyWhileTheThumbIsDown(int width, int height, int camera) => Phone(width, height, p =>
    {
        p.App.PutHero("512,530");
        Vector2 way = SlideAndLift(p, new Vector2(0, -20));
        Assert.True(way.Y < -5);
        p.Frames(60);
        Assert.Equal(Vector2.Zero, Walked(p));
        // A thumb that only stays goes on in the last direction; a tap does not move the hero.
        p.Finger(0, Glass(p));
        p.Frames(12);
        Assert.True(Walked(p).Y < -5);
        Lift(p);
        p.Frames(30);
        Vector2 before = p.App.Hero!.Value;
        p.Tap(Glass(p));
        p.Frames(30);
        Assert.Equal(before, p.App.Hero!.Value);
    }, new Profile { Upright = Choice(1, camera), Sideways = Choice(1, camera) }.Serialize());

    [Theory, InlineData(1080, 2340, 1), InlineData(1080, 2340, 2), InlineData(360, 640, 1)]
    public void TwoTapsRoll(int width, int height, int camera) => Phone(width, height, p =>
    {
        p.App.PutHero("512,530"); // room to roll
        float speed = 1.8f * SlideAndLift(p, new Vector2(0, -20)).Length();
        p.App.PutHero("512,530");
        p.Frames(30);
        Vector2 before = p.App.Hero!.Value;
        p.Tap(Glass(p));
        p.Finger(0, Glass(p)); // the second one stays: the hero rolls and goes on
        p.Frames(18);
        Assert.True(before.Y - p.App.Hero!.Value.Y > speed * 1.8f, $"{before} {p.App.Hero} {speed}");
        p.Frames(12);
        Assert.True(Walked(p).Y < -5);
        Lift(p);
        Assert.Equal(Vector2.Zero, Walked(p));
    }, new Profile { Upright = Choice(1, camera), Sideways = Choice(1, camera) }.Serialize());

    /// <summary>Holding a button is not a thumb on the ground, and after the pause the hero waits for a new touch.</summary>
    [Fact]
    public void ButtonsDoNotMoveTheHero() => Phone(1080, 2340, p =>
    {
        (Rectangle area, _) = p.Seen.Touch.First(t => t.Label == "II");
        Vector2 pause = new(area.X + area.Width / 2, area.Y + area.Height / 2);
        p.Finger(0, pause);
        p.Frames(12);
        Assert.Equal(Vector2.Zero, Walked(p, 30));
        p.Finger(2, pause);
        p.Frames(2);
        Assert.Equal(Scene.Play, p.Seen.Scene); // held too long to be a tap
        p.Tap("II");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        p.Tap("Continuar");
        p.Frames(5);
        Assert.Equal(Vector2.Zero, Walked(p));
        Assert.True(SlideAndLift(p, new Vector2(20, 0)).X > 5);
    });

    /// <summary>The taps that hurry the draw before the cards do not roll or move the hero.</summary>
    [Theory, InlineData(1080, 2340, 1), InlineData(360, 640, 2)]
    public void ATapOnTheDrawDoesNotMoveTheHero(int width, int height, int camera) => Phone(width, height, p =>
    {
        SlideAndLift(p, new Vector2(0, -20));
        p.App.Deal("chest");
        p.Frames(30);
        Assert.True(p.App.Revealing);
        p.Tap(Glass(p));
        p.Frames(20);
        Assert.False(p.App.Revealing);
        p.Tap(Glass(p)); // too soon for the cards
        p.Frames(30);
        Rectangle card = p.Seen.Touch.First(t => t.Label == "" && t.Area.Height >= 30).Area;
        p.Tap(new Vector2(card.X + card.Width / 2, card.Y + card.Height / 2));
        p.Frames(5);
        Assert.Equal(Vector2.Zero, Walked(p));
        Assert.True(SlideAndLift(p, new Vector2(0, -20)).Length() > 5);
    }, new Profile { Upright = Choice(1, camera), Sideways = Choice(1, camera) }.Serialize());

    private static Vector2 Middle(Rectangle r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    /// <summary>Asked for by Igor: with one hand no button is on the glass, and the clock pauses.</summary>
    [Theory, InlineData(1080, 2340), InlineData(360, 640)]
    public void OneHandHasNoButtons(int width, int height) => Phone(width, height, p =>
    {
        (Rectangle clock, _) = p.Seen.Touch.First(t => t.Label == "II");
        Assert.InRange(Middle(clock).X, p.View.Width * 0.4f, p.View.Width * 0.6f);
        Assert.Equal(["II", "*"], p.Seen.Touch.Select(t => t.Label)); // and the faint gear
        GamepadLayout pad = p.Seen.Gamepad!.Value;
        Assert.True(p.View.Width - pad.Roll.X < 20 && p.View.Height - pad.Roll.Y < 20, $"{pad.Roll}");
        Assert.Equal(pad.Roll.X, pad.Ult.X);
        p.Tap("II");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        ScreenTests.Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Câmera"));
    });

    /// <summary>Asked for by Igor: on its side, a fixed stick is on the left, and the right side turns the camera.</summary>
    [Fact]
    public void OnItsSideTheFixedStickIsOnTheLeft() => Phone(2340, 1080, p =>
    {
        p.App.PutHero("512,530");
        float w = p.View.Width, h = p.View.Height;
        Vector2 stick = new(58, h - 56);
        // A thumb far from the stick, on either side, does not walk.
        foreach (Vector2 far in new[] { new Vector2(w * 0.4f, h * 0.4f), new Vector2(w * 0.7f, h * 0.4f) })
        {
            p.Finger(0, far);
            p.Finger(1, far + new Vector2(0, -20));
            Assert.Equal(Vector2.Zero, Walked(p));
            p.Finger(2, far);
            p.Frames(2);
        }
        p.Finger(0, stick);
        p.Finger(1, stick + new Vector2(0, -20));
        Vector2 ahead = Walked(p);
        Assert.True(ahead.Length() > 5);
        p.Finger(2, stick);
        p.Frames(2);
        // A drag on the right turns the camera, so "ahead" is another way after it.
        Vector2 look = new(w * 0.7f, h * 0.4f);
        p.Finger(0, look);
        for (int i = 1; i <= 10; i++) { p.Finger(1, look + new Vector2(8 * i, 0)); p.Frames(); }
        p.Finger(2, look);
        p.App.PutHero("512,530");
        p.Frames(2);
        p.Finger(0, stick);
        p.Finger(1, stick + new Vector2(0, -20));
        Vector2 turned = Walked(p);
        Assert.True(Vector2.Dot(Vector2.Normalize(ahead), Vector2.Normalize(turned)) < 0.9f, $"{ahead} {turned}");
        p.Finger(2, stick);
    }, """{"version":2,"stickSide":2,"wideStick":1,"sideways":{"controls":1,"camera":1,"stickSide":2}}""");

    /// <summary>Asked for by Igor: on its side the stick is dynamic, on the left half only.</summary>
    [Fact]
    public void OnItsSideTheStickIsDynamic() => Phone(2340, 1080, p =>
    {
        p.App.PutHero("512,530");
        Vector2 left = new(p.View.Width * 0.3f, p.View.Height * 0.5f), right = new(p.View.Width * 0.7f, p.View.Height * 0.4f);
        foreach ((Vector2 at, bool walks) in new[] { (right, false), (left, true) })
        {
            p.Finger(0, at);
            p.Finger(1, at + new Vector2(0, -20));
            Assert.Equal(walks, Walked(p).Length() > 5);
            p.Finger(2, at);
            p.Frames(2);
        }
    }, """{"version":2,"wideFloating":true,"sideways":{"camera":2}}""");

    /// <summary>Asked for by Igor: upright, one hand also plays behind the hero. The way of the thumb is the way on the screen, whatever the camera.</summary>
    [Theory, InlineData(0), InlineData(90), InlineData(200)]
    public void OneHandHasTheThirdPersonToo(int yaw) => Phone(1080, 2340, p =>
    {
        Assert.True(p.App.ChaseShown);
        Assert.Equal(["II", "*"], p.Seen.Touch.Select(t => t.Label));
        p.App.PutHero("512,530");
        p.App.LookFromBehind(yaw);
        Vector2 went = Vector2.Normalize(SlideAndLift(p, new Vector2(0, -20)));
        float turn = yaw * MathF.PI / 180;
        Assert.True(Vector2.Dot(went, new Vector2(-MathF.Sin(turn), -MathF.Cos(turn))) > 0.97f, $"{went}");
    }, """{"version":2,"upright":{"controls":1,"camera":1}}""");

    /// <summary>Asked for by Igor, for fun: through the eyes of the hero. The first questions never offer it.</summary>
    [Theory, InlineData(1080, 2340), InlineData(2340, 1080)]
    public void TheFirstPersonIsOnlyInTheOptions(int width, int height)
    {
        Phone(width, height, p =>
        {
            Assert.True(p.App.ChaseShown);
            ScreenTests.Fits(p);
            p.App.Open("Setup");
            p.Frames(2);
            Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("1a pessoa"));
            p.Tap("Quero escolher");
            for (int i = 0; i < 3 && p.Seen.Scene == Scene.Setup; i++)
            {
                Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("1a pessoa"));
                p.Tap("Recomendado");
            }
        }, """{"version":2,"upright":{"controls":2,"camera":1,"firstPerson":true},"sideways":{"camera":1,"firstPerson":true}}""");
    }

    /// <summary>Asked for by Igor: the first person is only sideways and only in the test build. Elsewhere, one saved is the third person.</summary>
    [Theory, InlineData(1080, 2340, false), InlineData(2340, 1080, true), InlineData(2340, 1080, false)]
    public void TheFirstPersonIsOnlySidewaysInTheTestBuild(int width, int height, bool qa) => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        p.Platform.Release = !qa && width > height;
        p.Frames(1);
        p.App.Open("Controls");
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == (qa ? "Câmera: 1a pessoa (teste)" : "Câmera: 3a pessoa"));
        p.Tap("Câmera");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Câmera: de cima");
        p.Tap("Câmera");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Câmera: 3a pessoa");
        p.Tap("Câmera");
        Assert.Contains(p.Seen.Touch, t => t.Label == (qa ? "Câmera: 1a pessoa (teste)" : "Câmera: de cima"));
    }, """{"version":2,"upright":{"controls":2,"camera":1,"firstPerson":true},"sideways":{"camera":1,"firstPerson":true}}""");

    /// <summary>Asked for by Igor: each shape of the screen has its own field of view and zoom, between a least and a most.</summary>
    [Theory, InlineData(1080, 2340, "em pé", 0), InlineData(1280, 720, "16:9", 1), InlineData(3440, 1440, "21:9", 2)]
    public void EachShapeHasItsFieldOfViewAndZoom(int width, int height, string shape, int index) => window.Play(width, height, p =>
    {
        Graphics g = p.App.Content.Graphics;
        p.App.Open("Lens");
        p.Frames(2);
        ScreenTests.Fits(p);
        // Beside the name of the shape are its two buttons.
        void Press(string name, string sign, int times)
        {
            Vector2 row = p.Seen.Text.Where(t => t.Text.StartsWith($"{name} {shape}:")).Select(t => t.At).Single();
            Vector2 at = Middle(p.Seen.Touch.Where(t => t.Label == sign && MathF.Abs(Middle(t.Area).Y - row.Y) < 14 && (sign == "+" ? t.Area.X > row.X : t.Area.X < row.X))
                .MinBy(t => MathF.Abs(t.Area.X - row.X)).Area);
            for (int i = 0; i < times; i++) p.Tap(at);
        }
        Press("FOV", "+", 1);
        int once = Profile.Parse(p.Save.Text).Fov[index];
        Assert.True(once % g.FovStep == 0 && once > 70, $"{once}");
        Press("FOV", "+", 20);
        Press("Zoom", "-", 20);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal((g.FovMax, g.ZoomMin), (kept.Fov[index], kept.Zoom[index]));
        Assert.Equal(1, kept.Fov.Count(f => f != 0));
        p.Tap("Restaurar padrão");
        Assert.All(Profile.Parse(p.Save.Text).Fov, f => Assert.Equal(0, f));
    });

    /// <summary>Asked for by Igor: upright, the stick goes with the view from behind too.</summary>
    [Fact]
    public void UprightTheStickHasTheThirdPerson() => Phone(1080, 2340, p =>
    {
        Assert.True(p.App.ChaseShown);
    }, """{"version":2,"upright":{"controls":2,"camera":1}}""");

    /// <summary>Asked for by Igor: a phone on its side starts with the dynamic stick, from above and from behind.</summary>
    [Theory, InlineData(1, "", true), InlineData(2, "", true), InlineData(2, ",\"wideStick\":1", false), InlineData(1, ",\"wideStick\":1", false), InlineData(1, ",\"wideFloating\":true", true)]
    public void OnItsSideTheStickStartsDynamic(int camera, string more, bool free) =>
        Phone(2340, 1080, p => Assert.Equal(free, p.Seen.Gamepad!.Value.Floating), $$"""{"version":2,"sideways":{"camera":{{camera}}}{{more}}}""");

    /// <summary>Asked for by Igor: the gear stops the run and opens the options, where the view changes: from above, behind and through the eyes. One hand stays as it was.</summary>
    [Theory, InlineData(1080, 2340), InlineData(360, 640), InlineData(2340, 1080)]
    public void TheGearPausesAndChangesTheView(int width, int height) => Phone(width, height, p =>
    {
        string Row(string name) => p.Seen.Touch.Single(t => t.Label.StartsWith(name)).Label;
        bool wide = p.View.Wide;
        p.Tap("*");
        Assert.Equal(Scene.Options, p.Seen.Scene);
        ScreenTests.Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Apagar") || t.Label.StartsWith("Salvar") || t.Label.StartsWith("Outros"));
        uint run = p.App.Checksum;
        p.Frames(60);
        Assert.Equal(run, p.App.Checksum);
        Assert.Equal(wide ? "Câmera: 3a pessoa" : "Câmera: de cima", Row("Câmera"));
        p.Tap("Câmera");
        Assert.Equal(wide ? "Câmera: 1a pessoa (teste)" : "Câmera: 3a pessoa", Row("Câmera"));
        if (wide) { p.Tap("Câmera"); Assert.Equal("Câmera: de cima", Row("Câmera")); }
        else Assert.Equal("Controles: Uma mão", Row("Controles"));
        p.Tap("Jogabilidade");
        ScreenTests.Fits(p);
        p.Tap("Voltar");
        foreach (string page in (string[])["Vídeo", "Avançado", "Câmera"]) { p.Tap(page); ScreenTests.Fits(p); }
        p.Tap("Voltar");
        p.Tap("Voltar");
        p.Tap("Voltar");
        Assert.Equal(Scene.Options, p.Seen.Scene);
        p.Tap("Continuar");
        p.Frames(2);
        Assert.Equal((Scene.Play, !wide), (p.Seen.Scene, p.App.ChaseShown));
        Assert.Equal(wide, p.Seen.Gamepad!.Value.Floating);
        p.Tap("*");
        p.Tap("Voltar");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        ScreenTests.Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Objetivo"));
    });

    /// <summary>The way through the options: every choice is kept, and on its side only the camera is offered.</summary>
    [Theory, InlineData(1080, 2340), InlineData(2340, 1080)]
    public void TheOptionsAreKept(int width, int height) => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        p.App.Open("Options");
        p.Frames(2);
        p.Tap("Jogabilidade");
        Assert.Equal(Scene.Controls, p.Seen.Scene);
        // It opens on the way the phone is held now, and the other is one touch away.
        if (p.View.Wide)
        {
            Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Controles"));
            p.Tap("Direcional: Dinâmico");
            Assert.Equal(StickChoice.Fixed, Profile.Parse(p.Save.Text).WideStick);
            p.Tap("Câmera");
            Assert.Equal((CameraChoice.Behind, true), (Profile.Parse(p.Save.Text).Sideways.Camera, Profile.Parse(p.Save.Text).Sideways.FirstPerson));
            p.Tap("Câmera");
            Assert.Equal((CameraChoice.Above, false), (Profile.Parse(p.Save.Text).Sideways.Camera, Profile.Parse(p.Save.Text).Sideways.FirstPerson));
            p.Tap("Vertical");
        }
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Direcional"));
        foreach (string button in (string[])["Rolar", "Ult", "Controles", "Câmera", "Direcional:"]) p.Tap(button);
        Profile kept = Profile.Parse(p.Save.Text);
        Assert.Equal(ControlsChoice.Stick, kept.Upright.Controls);
        Assert.True(kept.NoWallRoll && kept.NoAutoUlt && kept.FixedStick);
        Assert.Equal(ControlsChoice.Automatic, kept.Sideways.Controls);
        p.Tap("Voltar");
        Assert.Equal(Scene.Options, p.Seen.Scene);
    });

}
