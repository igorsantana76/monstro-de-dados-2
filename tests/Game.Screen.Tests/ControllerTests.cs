using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Playing with the keyboard, the mouse and controllers.</summary>
[Collection("window")]
public sealed class ControllerTests(GameWindow window)
{
    private static void Hold(Player p, uint buttons = 0, Vector2 left = default, Vector2 right = default, PadKind kind = PadKind.Xbox)
    {
        p.Platform.Pads.Clear();
        p.Platform.Pads.Add(new PadState(3, kind, buttons, left, right));
    }

    private static void Press(Player p, int button, PadKind kind = PadKind.Xbox)
    {
        Hold(p, kind: kind); p.Frames();
        Hold(p, 1u << button, kind: kind); p.Frames();
        Hold(p, kind: kind); p.Frames(2);
    }

    private static void Type(Player p, KeyboardKey key, int frames = 1)
    {
        p.Platform.Keys.Add((int)key); p.Frames(frames);
        p.Platform.Keys.Remove((int)key); p.Frames(1);
    }

    private static void Run(Player p) { p.App.AutoStart(0, autopilot: false); p.App.Run!.Immortal = true; p.Frames(3); }

    [Fact]
    public void SpaceRollsWhenTappedAndCastsWhenHeld() => window.Play(1334, 750, p =>
    {
        Run(p);
        PlayerState hero = p.App.Run!.Player;
        p.Platform.Keys.Add((int)KeyboardKey.D);
        p.Platform.Keys.Add((int)KeyboardKey.Space);
        p.Frames(6);
        Assert.True(hero.RollTime <= 0, "rolled before the key was let go");
        p.Platform.Keys.Remove((int)KeyboardKey.Space);
        p.Frames(2);
        Assert.True(hero.RollTime > 0);
        hero.UltRank = 1;
        hero.UltCooldown = hero.RollCooldown = 0;
        p.Frames(60);
        p.Platform.Keys.Add((int)KeyboardKey.Space);
        p.Frames(20);
        Assert.True(hero.UltCooldown > 0, "holding did not cast");
        p.Platform.Keys.Clear();
        p.Frames(2);
        Assert.True(hero.RollTime <= 0, "letting go after the ult rolled too");
    });

    [Fact]
    public void QAndRAndTheMouseHaveTheirPowers() => window.Play(1334, 750, p =>
    {
        Run(p);
        p.App.LookFromAbove();
        p.Frames();
        PlayerState hero = p.App.Run!.Player;
        hero.UltRank = 1;
        void Rested() { hero.UltCooldown = hero.RollCooldown = hero.RollTime = 0; p.Frames(150); hero.UltCooldown = hero.RollCooldown = 0; }
        Rested(); Type(p, KeyboardKey.Q); Assert.True(hero.RollTime > 0);
        Rested(); Type(p, KeyboardKey.R); Assert.True(hero.UltCooldown > 0);
        Vector2 floor = new(p.View.OffsetX + p.View.Width * p.View.Scale / 2f, p.View.OffsetY + p.View.Height * p.View.Scale / 2f);
        Rested(); p.App.MouseButton(1, true, floor.X, floor.Y); p.Frames(); p.App.MouseButton(1, false, floor.X, floor.Y); Assert.True(hero.RollTime > 0);
        Rested(); p.App.MouseButton(0, true, floor.X, floor.Y); p.Frames(); p.App.MouseButton(0, false, floor.X, floor.Y); Assert.True(hero.UltCooldown > 0);
        Rested(); Type(p, KeyboardKey.E); Assert.True(hero.UltCooldown <= 0 && hero.RollTime <= 0, "E is free now");
        // On a button of the panel, a click is only for it.
        Rested();
        var pause = p.Seen.Touch.First(t => t.Label == "II").Area;
        Vector2 at = new Vector2(pause.X + 5, pause.Y + 5) * p.View.Scale + new Vector2(p.View.OffsetX, p.View.OffsetY);
        p.App.MouseButton(0, true, at.X, at.Y); p.Frames();
        Assert.True(hero.UltCooldown <= 0);
    });

    [Fact]
    public void TheHelpLeavesAsItIsUsedAndComesBackInTheNextRun() => window.Play(1334, 750, p =>
    {
        Run(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "W");
        Assert.Contains(p.Seen.Text, t => t.Text == "Q");
        Type(p, KeyboardKey.W, 3);
        p.Frames();
        Assert.DoesNotContain(p.Seen.Text, t => t.Text == "W");
        Assert.Contains(p.Seen.Text, t => t.Text == "Q");
        Type(p, KeyboardKey.Q);
        p.Frames(2);
        Assert.DoesNotContain(p.Seen.Text, t => t.Text == "Q");
        Assert.Contains(p.Seen.Text, t => t.Text == "R");
        Run(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "W");
    });

    [Theory]
    [InlineData(1334, 750, false)]
    [InlineData(1080, 2340, true)]
    [InlineData(2340, 1080, true)]
    public void TheControllerPlaysTheRunAndHidesThePointer(int width, int height, bool touch) => window.Play(width, height, p =>
    {
        Run(p);
        Assert.False(p.Platform.PointerHidden);
        PlayerState hero = p.App.Run!.Player;
        Vector2 from = hero.Position;
        Hold(p); p.Frames();
        Hold(p, left: new Vector2(1, 0)); p.Frames(20);
        Assert.Equal(Device.Pad, p.App.Using);
        Assert.True(p.Platform.PointerHidden);
        Assert.True(Vector2.Distance(from, hero.Position) > 5);
        Press(p, 0);
        Assert.True(hero.RollTime > 0);
        Assert.NotEmpty(p.Platform.Rumbles);
        // A worn stick at rest does not walk.
        p.Frames(60);
        from = hero.Position;
        Hold(p, left: new Vector2(0.15f, 0)); p.Frames(20);
        Assert.True(Vector2.Distance(from, hero.Position) < 1);
        p.App.MouseMoved(1, 0); p.Frames();
        Assert.True(p.Platform.PointerHidden);
        p.App.MouseMoved(9, 0); p.Frames();
        Assert.False(p.Platform.PointerHidden);
        Press(p, 9);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        p.Frames(30);
        Press(p, 9);
        Assert.Equal(Scene.Play, p.Seen.Scene);
        p.Platform.Pads.Clear(); p.Frames(2);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        Assert.False(p.Platform.PointerHidden);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Controle", StringComparison.Ordinal));
        p.Tap(new Vector2(3, 3));
        Assert.Equal(Device.Touch, p.App.Using);
    }, touch: touch, save: """{"version":1,"setupSeen":9}""");

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void TheMenusAreWalkedWithTheController(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        Press(p, 10); // any button
        Assert.NotNull(p.App.LitPlace);
        Press(p, 0);
        Assert.Equal(Scene.Select, p.Seen.Scene);
        Press(p, 1);
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Press(p, 0); Press(p, 0);
        Assert.Equal(Scene.MapSelect, p.Seen.Scene);
        Press(p, 0);
        Assert.Equal(Scene.Play, p.Seen.Scene);
        Press(p, 9);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        Press(p, 1);
        Assert.Equal(Scene.Play, p.Seen.Scene);
        p.App.Deal("level", 99);
        p.Frames(2);
        Assert.NotNull(p.App.Run!.Decision);
        p.Frames(40);
        Assert.NotNull(p.App.LitPlace);
    });

    /// <summary>On every screen, every place can be reached with the cross alone.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void EveryPlaceOfEveryMenuIsReached(int width, int height) => window.Play(width, height, p =>
    {
        foreach (string scene in new[] { "Title", "Select", "MapSelect", "Shop", "Options", "Controls", "Keys", "Graphics", "Online", "Missions", "Pause", "Result" })
        {
            if (scene is "Pause" or "Result") p.App.AutoStart(0, true);
            p.App.Open(scene);
            Press(p, 10);
            var all = p.Seen.Touch.Select(t => t.Area).Distinct().ToList();
            var seen = new HashSet<Rectangle>();
            var random = new Random(4);
            // Walks towards each place in turn, now and then to a side.
            foreach (Rectangle goal in all)
                for (int i = 0; i < 90 && p.App.LitPlace is { } lit; i++)
                {
                    seen.Add(lit);
                    if (lit.Equals(goal) || seen.Contains(goal)) break;
                    Vector2 way = new(goal.X + goal.Width / 2 - lit.X - lit.Width / 2, goal.Y + goal.Height / 2 - lit.Y - lit.Height / 2);
                    int button = i % 5 == 4 ? 12 + random.Next(4) : MathF.Abs(way.Y) > 6 && i % 3 != 2 ? way.Y > 0 ? 13 : 12 : way.X > 0 ? 15 : 14;
                    Hold(p, 1u << button); p.Frames();
                    Hold(p); p.Frames();
                }
            Assert.True(all.All(seen.Contains), $"{scene}: {string.Join(", ", p.Seen.Touch.Where(t => !seen.Contains(t.Area)).Select(t => $"{t.Label} {t.Area}"))}");
        }
    });

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void AKeyIsChosenAndTheOldOwnerChangesPlaces(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Keys");
        p.Frames();
        p.Tap("Roll0");
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("aperte"));
        Type(p, KeyboardKey.R);
        p.Frames(2);
        InputMap map = Profile.Parse(p.Save.Text).Map("Keys");
        Assert.Equal(82, map.Of(Act.Roll, false)[0]);
        Assert.Equal(81, map.Of(Act.Ult, false)[0]);
        p.Tap("Ult1");
        Type(p, KeyboardKey.Escape);
        Assert.Equal(InputMap.Mouse, Profile.Parse(p.Save.Text).Map("Keys").Of(Act.Ult, false)[1]);
        p.Tap("Voltar");
        Assert.Equal(Scene.Controls, p.Seen.Scene);
    });

    [Fact]
    public void ANameIsTypedWithTheController() => window.Play(1334, 750, p =>
    {
        p.App.Open("Online");
        Press(p, 10);
        for (int i = 0; i < 5; i++) Press(p, 12);
        Press(p, 0);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Q");
        Press(p, 0); // the first key
        Press(p, 9); // done
        Assert.Equal("1", Profile.Parse(p.Save.Text).Name);
    });

    [Fact]
    public void ThePhoneVibratesAndCanBeQuiet()
    {
        window.Play(2340, 1080, p =>
        {
            p.Frames(2);
            p.Tap("Jogar");
            Assert.NotEmpty(p.Platform.Buzzes);
        }, touch: true, save: """{"version":1,"setupSeen":9}""");
        window.Play(2340, 1080, p =>
        {
            p.Frames(2);
            p.Tap("Jogar");
            Assert.Empty(p.Platform.Buzzes);
        }, touch: true, save: """{"version":1,"setupSeen":9,"phoneVibration":3}""");
    }

    [Fact]
    public void OnlyAProgramOfItsOwnOffersToClose() => window.Play(1334, 750, p =>
    {
        p.Frames(2);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label == "Fechar");
        p.Platform.OwnProgram = true;
        p.Frames(2);
        p.Tap("Fechar");
        Assert.True(p.Platform.Closed);
    });

    [Fact]
    public void AControllerSaysWhatItIs()
    {
        Assert.Equal(PadKind.PlayStation, PadState.KindOf("DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)"));
        Assert.Equal(PadKind.Nintendo, PadState.KindOf("Pro Controller (STANDARD GAMEPAD Vendor: 057e Product: 2009)"));
        Assert.Equal(PadKind.Xbox, PadState.KindOf("Xbox 360 Controller (XInput STANDARD GAMEPAD)"));
        Assert.Equal(PadKind.Other, PadState.KindOf("USB Gamepad (Vendor: 0079 Product: 0011)"));
    }
}
