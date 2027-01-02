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

    /// <summary>From the first moment only two small icons side by side in the corner, and the finger has its buttons back at the first touch.</summary>
    [Theory]
    [InlineData(1334, 750, false)]
    [InlineData(1334, 750, true)]
    [InlineData(1080, 2340, false)]
    [InlineData(1080, 2340, true)]
    public void TheScreenIsCleanWithoutAFinger(int width, int height, bool pad) => window.Play(width, height, p =>
    {
        if (pad) { Hold(p); p.Frames(); }
        Run(p);
        if (pad) Press(p, 10); else Type(p, KeyboardKey.W, 2);
        p.Frames(2);
        Controls c = p.App.Content.Controls;
        var small = Corner(p);
        Assert.Equal(2, small.Length);
        Assert.Equal(small[0].Area.Y, small[1].Area.Y);
        Assert.Equal(c.CornerIconSize + c.CornerIconGap, MathF.Abs(small[0].Area.X - small[1].Area.X));
        Assert.All(small, i => Assert.True(i.Area.X + i.Area.Width <= p.View.Width && i.Area.Y + i.Area.Height + 6 <= p.View.Height));
        Assert.DoesNotContain(p.Seen.Text, t => t.Text is "W" or "Q" or "R" or "RB" or "LB");
        p.Tap(new Vector2(p.View.Width / 2f, p.View.Height / 2f));
        p.Frames(2);
        Assert.Equal(Device.Touch, p.App.Using);
        Assert.Empty(Corner(p));
        if (pad) Press(p, 10); else Type(p, KeyboardKey.W, 2);
        p.Frames(2);
        Assert.Equal(2, Corner(p).Length);
    }, touch: true, save: ByHand);

    private static (Rectangle Area, string Name)[] Corner(Player p) =>
        [.. p.Seen.Icons.Where(i => (i.Name == "roll" || i.Name.StartsWith("ult_", StringComparison.Ordinal)) && i.Area.Width == p.App.Content.Controls.CornerIconSize)];

    /// <summary>Every set of choices opens on the one in the middle, or on the first of the two in the middle.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void TheMiddleOneIsLitWhenChoicesOpen(int width, int height) => window.Play(width, height, p =>
    {
        Run(p);
        Hold(p); p.Frames();
        Press(p, 10);
        Simulation sim = p.App.Run!;
        for (int count = 1; count <= 4; count++)
            foreach (bool chest in new[] { false, true })
            {
                Card[] cards = [.. Enumerable.Range(0, count).Select(i => new Card(CardKind.Module, $"c{i}", "t", 0, p.App.Content.Modules[i].Id))];
                sim.Decision = new Decision("x", cards, LevelUp: !chest, Chest: chest);
                for (int i = 0; i < 900 && !p.Seen.Text.Any(t => t.Text == "c0"); i++) p.Frames();
                p.Frames(3);
                Assert.NotNull(p.App.LitPlace);
                Rectangle lit = p.App.LitPlace!.Value;
                var middle = p.Seen.Text.First(t => t.Text == $"c{(count - 1) / 2}").At;
                Assert.True(lit.X <= middle.X && lit.Y <= middle.Y && lit.X + lit.Width >= middle.X && lit.Y + lit.Height >= middle.Y, $"{count} {chest}: {lit} {middle}");
                sim.Decision = null;
                p.Frames(2);
            }
        p.App.Open("Title");
        p.Frames(30);
        p.Tap("Loja");
        Press(p, 10);
        p.Frames(2);
        ShopDef[] shop = p.App.Content.Shop;
        var name = p.Seen.Text.First(t => t.Text == shop[(shop.Length - 1) / 2].Name).At;
        Rectangle at = p.App.LitPlace!.Value;
        Assert.True(at.X <= name.X && at.Y <= name.Y && at.Y + at.Height >= name.Y);
    }, touch: true, save: ByHand);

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
    }, touch: touch, save: ByHand);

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

    private static void Pads(Player p, params (int Id, uint Buttons, Vector2 Left, string Stable)[] pads)
    {
        p.Platform.Pads.Clear();
        foreach (var pad in pads)
            p.Platform.Pads.Add(new PadState(pad.Id, PadKind.Xbox, pad.Buttons, pad.Left, default, pad.Stable));
    }

    private static void HoldStart(Player p, int id, params int[] keep)
    {
        var all = keep.Select(k => (Id: k, Buttons: 0u, Left: Vector2.Zero, Stable: "")).Append((id, 1u << 9, Vector2.Zero, "")).ToArray();
        Pads(p, all);
        p.Frames(45);
        Pads(p, [.. keep.Select(k => (k, 0u, Vector2.Zero, "")), (id, 0u, Vector2.Zero, "")]);
        p.Frames(3);
    }

    private static void PressPad(Player p, int id, int button = 0, params int[] keep)
    {
        var rest = keep.Select(k => (k, 0u, Vector2.Zero, "")).ToArray();
        Pads(p, [.. rest, (id, 0u, Vector2.Zero, "")]); p.Frames(2);
        Pads(p, [.. rest, (id, 1u << button, Vector2.Zero, "")]);
        p.Frames();
        Pads(p, [.. rest, (id, 0u, Vector2.Zero, "")]);
        p.Frames(2);
    }

    private static void EnterLocalRoom(Player p)
    {
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Jogar no mesmo aparelho");
        p.Frames(5);
        Assert.Equal(Scene.Room, p.Seen.Scene);
    }

    /// <summary>Everybody confirms the character and the build on their own card, and the run starts.</summary>
    private static void StartLocal(Player p, params int[] only)
    {
        int[] ids = only.Length > 0 ? only : [.. p.Platform.Pads.Select(x => x.Id)];
        foreach (int id in ids)
            for (int i = 0; i < 2 && !p.Seen.Touch.Any(t => t.Label == "Jogar"); i++)
            {
                PadKind kind = p.Platform.Pads.First(x => x.Id == id).Kind;
                void Set(uint buttons) { for (int k = 0; k < p.Platform.Pads.Count; k++) if (p.Platform.Pads[k].Id == id) p.Platform.Pads[k] = p.Platform.Pads[k] with { Buttons = buttons }; }
                Set(0); p.Frames(2); Set(1u << PadState.Accept(kind)); p.Frames(); Set(0); p.Frames(2);
            }
        p.Tap("Jogar");
    }

    private static void TapIcon(Player p, string name)
    {
        Rectangle at = p.Seen.Icons.First(t => t.Name == name).Area;
        p.Tap(new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2));
    }

    private static void OpenTwoDecisions(Player p)
    {
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        string module = p.App.Content.Modules[0].Id;
        sim.Players[0].Decision = new Decision("Primeiro", [new Card(CardKind.Module, "AAA", "t", 0, module)], LevelUp: true);
        sim.Players[1].Decision = new Decision("Segundo", [new Card(CardKind.Module, "BBB", "t", 0, module)], LevelUp: true);
        for (int i = 0; i < 600 && !(p.App.CardsShownFor(0) && p.App.CardsShownFor(1)); i++) p.Frames();
        Assert.True(p.App.CardsShownFor(0));
        Assert.True(p.App.CardsShownFor(1));
    }

    /// <summary>Two people on the same device see both compact panels at once; each controller answers only its own seat.</summary>
    [Fact]
    public void EachLocalSeatAnswersItsOwnCardsWithItsOwnController() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        Pads(p, (5, 1u << 0, default, "")); p.Frames();
        Pads(p, (5, 0, default, "")); p.Frames(2); // pad 5 takes over seat 1
        HoldStart(p, 6, 5);                        // pad 6 joins as seat 2
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        OpenTwoDecisions(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "AAA");
        Assert.Contains(p.Seen.Text, t => t.Text == "BBB");
        p.Frames(30);
        PressPad(p, 5, 0, 6);
        for (int i = 0; i < 30 && sim.Players[0].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[0].Decision);
        Assert.NotNull(sim.Players[1].Decision);
        PressPad(p, 6, 0, 5);
        for (int i = 0; i < 30 && sim.Players[1].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[1].Decision);
    }, save: ByHand);

    [Fact]
    public void ControlsForOneLocalSeatNeverAnswerAnotherSeatsCards() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6); // seat 2 belongs to pad 6; seat 1 stays with keyboard/touch
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        OpenTwoDecisions(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "AAA");
        Assert.Contains(p.Seen.Text, t => t.Text == "BBB");
        p.Frames(30);
        // Pad 6 owns seat 2: its press answers seat 2 only, not seat 1.
        PressPad(p, 6, 0);
        for (int i = 0; i < 30 && sim.Players[1].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[1].Decision);
        Assert.NotNull(sim.Players[0].Decision);
        // An unassigned third controller answers nobody.
        PressPad(p, 7, 0, 6);
        p.Frames(2);
        Assert.NotNull(sim.Players[0].Decision);
        // Keyboard alone confirms seat 1.
        Type(p, KeyboardKey.Enter);
        for (int i = 0; i < 30 && sim.Players[0].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[0].Decision);
    }, save: ByHand);

    [Fact]
    public void SwappedControllersOnlyAnswerTheirOwnLocalSeat() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        Pads(p, (5, 1u << 0, default, "")); p.Frames();
        Pads(p, (5, 0, default, "")); p.Frames(2); // pad 5 takes over seat 1
        HoldStart(p, 6, 5);                        // pad 6 joins as seat 2
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        OpenTwoDecisions(p);
        p.Frames(30);
        PressPad(p, 6, 0, 5);
        for (int i = 0; i < 30 && sim.Players[1].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[1].Decision);
        Assert.NotNull(sim.Players[0].Decision);
        PressPad(p, 5, 0, 6);
        for (int i = 0; i < 30 && sim.Players[0].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[0].Decision);
    }, save: ByHand);

    [Fact]
    public void MouseClicksDoNotCreateAPhantomPlayerAndExtraJoinIsExplicit() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        // Clicking through the menus and then pressing a controller button stays one player (pad takes seat 1).
        PressPad(p, 3, 0);
        p.Frames(2);
        Assert.Equal(1, Seats(p));
        // The same controller shown twice by the system, with the same button down, is not another person.
        Pads(p, (3, 0, default, ""), (4, 0, default, "")); p.Frames(2);
        Pads(p, (3, 1, default, ""), (4, 1, default, "")); p.Frames(2);
        Pads(p, (3, 0, default, ""), (4, 0, default, "")); p.Frames(2);
        Assert.Equal(1, Seats(p));
        // Holding Start joins as another player, and the same press does not navigate anything.
        HoldStart(p, 4, 3);
        Assert.Equal(2, Seats(p));
        StartLocal(p);
        p.Frames(5);
        Assert.Equal(2, p.App.Run!.Players.Length);
    }, save: ByHand);

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(750, 1334)]
    public void AButtonOnTheSecondControllerJoins(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Conecte os controles"));
        PressPad(p, 3, 0, 4); // player 1
        Assert.Equal(1, Seats(p));
        PressPad(p, 4, 0, 3);
        Assert.Equal(2, Seats(p));
        PressPad(p, 4, 0, 3); // who is already in does not join again
        PressPad(p, 3, 3, 4);
        Assert.Equal(2, Seats(p));
        Assert.Equal(Scene.Room, p.Seen.Scene);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        sim.Immortal = true;
        Vector2 one = sim.Players[0].Position, two = sim.Players[1].Position;
        Pads(p, (3, 0, default, ""), (4, 0, new Vector2(1, 0), "")); p.Frames(20);
        Assert.True(Vector2.Distance(two, sim.Players[1].Position) > 1);
        Assert.True(Vector2.Distance(one, sim.Players[0].Position) < 1);
    }, save: ByHand);

    [Fact]
    public void WhoOpensTheRoomWithAControllerIsPlayerOneAndTheOtherJoinsWithItsFirstButton() => window.Play(1334, 750, p =>
    {
        PressPad(p, 3, 13, 4);
        p.App.Open("Online");
        p.Frames(2);
        for (int i = 0; i < 8 && p.Seen.Scene != Scene.Room; i++)
        {
            if (p.App.LitPlace is { } lit && p.Seen.Touch.Any(t => t.Label == "Jogar no mesmo aparelho" && Math.Abs(t.Area.Y - lit.Y) < 8)) PressPad(p, 3, 0, 4);
            else PressPad(p, 3, 13, 4);
        }
        Assert.Equal(Scene.Room, p.Seen.Scene);
        PressPad(p, 4, 0, 3);
        Assert.Equal(2, Seats(p));
    }, save: ByHand);

    [Fact]
    public void ALocalSeatCanBeRemovedInTheMiddleAndTheOthersKeepTheirController() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 4);
        HoldStart(p, 5, 4);
        Assert.Equal(3, Seats(p));
        var remove = p.Seen.Touch.Where(t => t.Label == "x").OrderBy(t => t.Area.Y).ThenBy(t => t.Area.X).ToList();
        Assert.Equal(2, remove.Count);
        Rectangle middle = remove[0].Area;
        p.Tap(new Vector2(middle.X + middle.Width / 2, middle.Y + middle.Height / 2));
        p.Frames(2);
        Assert.Equal(2, Seats(p));
        StartLocal(p, 5);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        Assert.Equal("Jogador3", sim.Players[1].Name);
        sim.Immortal = true;
        Vector2 start = sim.Players[1].Position;
        Pads(p, (5, 0, new Vector2(1, 0), "")); p.Frames(20);
        Pads(p); p.Frames(2);
        Assert.True(Vector2.Distance(start, sim.Players[1].Position) > 1, "pad 5 still drives its player after the seat before it was removed");
    }, save: ByHand);

    [Fact]
    public void ALostControllerSeatIsReclaimedByANewIdWithoutPressingAnythingElse() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 5);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(2, sim.Players.Length);
        sim.Immortal = true;
        p.Frames(5);
        Pads(p); p.Frames(10);
        Assert.True(sim.Players[1].Away, "losing the pad gives the seat to the autopilot");
        // Reconnect with a new id while pressing A: it takes the lost seat back and does not roll or cast.
        Pads(p, (9, 1u << 0, default, "")); p.Frames();
        Pads(p, (9, 0, default, "")); p.Frames(4);
        Assert.False(sim.Players[1].Away);
        Assert.Equal(2, sim.Players.Length);
        Assert.Equal(0, sim.Players[1].RollTime);
        Assert.Equal(0, sim.Players[1].RollCooldown);
        Assert.Equal(0, sim.Players[1].UltCooldown);
        // An unowned pad while nobody is lost adds no seat.
        Pads(p, (9, 0, default, ""), (10, 1u << 0, default, "")); p.Frames();
        Pads(p, (9, 0, default, ""), (10, 0, default, "")); p.Frames(3);
        Assert.Equal(2, sim.Players.Length);
    }, save: ByHand);

    [Fact]
    public void TwoLostPadsTakeTheirSeatsInVisibleOrderAndPreferStableIdentity() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        Pads(p, (5, 1u << 9, default, "A")); p.Frames(45);
        Pads(p, (5, 0, default, "A"), (6, 1u << 9, default, "B")); p.Frames(45);
        Pads(p, (5, 0, default, "A"), (6, 0, default, "B")); p.Frames(2);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal(3, sim.Players.Length);
        sim.Immortal = true;
        p.Frames(5);
        Pads(p); p.Frames(10);
        Assert.True(sim.Players[1].Away && sim.Players[2].Away);
        // The pad with stable id B reclaims its own seat 3 first, even with a new numeric id.
        Pads(p, (9, 1u << 0, default, "B")); p.Frames(); Pads(p, (9, 0, default, "B")); p.Frames(4);
        Assert.True(sim.Players[1].Away);
        Assert.False(sim.Players[2].Away);
        Pads(p, (9, 0, default, "B"), (10, 1u << 0, default, "A")); p.Frames();
        Pads(p, (9, 0, default, "B"), (10, 0, default, "A")); p.Frames(4);
        Assert.False(sim.Players[1].Away);
        Assert.False(sim.Players[2].Away);
        Assert.Equal(3, sim.Players.Length);
    }, save: ByHand);

    [Fact]
    public void EachLocalSeatPicksItsOwnCharacterAndNameWithItsOwnController()
    {
        string? saved = null, chosen = null;
        window.PlayTogether(1334, 750, "", (p, _) =>
        {
            EnterOnlineRoom(p);
            HoldStart(p, 6);
            var edits = p.Seen.Touch.Where(t => t.Label == "...").OrderBy(t => t.Area.Y).ThenBy(t => t.Area.X).ToList();
            Assert.Equal(2, edits.Count);
            Rectangle second = edits[1].Area;
            p.Tap(new Vector2(second.X + second.Width / 2, second.Y + second.Height / 2));
            p.Frames(2);
            Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 2");
            var monsterNames = p.App.Content.Monsters.Select(m => m.Name).ToHashSet();
            string before = p.Seen.Text.First(t => monsterNames.Contains(t.Text)).Text;
            // Only pad 6 owns this editor: its D-pad moves to > and A changes the character.
            PressPad(p, 6, 15);
            PressPad(p, 6, 0);
            string after = p.Seen.Text.First(t => monsterNames.Contains(t.Text)).Text;
            Assert.NotEqual(before, after);
            chosen = after;
            // Down moves the focus to the build and then to the name button, A opens the on-screen keyboard.
            PressPad(p, 6, 13);
            PressPad(p, 6, 13);
            PressPad(p, 6, 0);
            p.Frames(2);
            Assert.Contains(p.Seen.Touch, t => t.Label == "Pronto");
            // Pad 7 (unassigned) and a touch on a letter cannot type into seat 2's keyboard.
            string Typed() => p.Seen.Text.Select(t => t.Text).First(t => t.StartsWith("Jogador2", StringComparison.Ordinal)).TrimEnd('_', ' ');
            Assert.Equal("Jogador2", Typed());
            PressPad(p, 7, 0, 6);
            Assert.Equal("Jogador2", Typed());
            var letter = p.Seen.Touch.First(t => t.Label == "1").Area;
            p.Tap(new Vector2(letter.X + letter.Width / 2, letter.Y + letter.Height / 2));
            Assert.Equal("Jogador2", Typed());
            // The owner adds a letter and confirms with Start.
            PressPad(p, 6, 0);
            p.Frames(2);
            Assert.NotEqual("Jogador2", Typed());
            PressPad(p, 6, 9);
            p.Frames(2);
            // The new name and character are visible there; back button (B) returns to the room.
            Assert.Contains(p.Seen.Text, t => t.Text.Contains("Jogador2") && t.Text != "Seu nome: Jogador2");
            Assert.Contains(p.Seen.Text, t => t.Text == chosen);
            PressPad(p, 6, 1);
            p.Frames(2);
            Assert.Equal(2, Seats(p));
            StartLocal(p);
            p.Frames(5);
            Simulation sim = p.App.Run!;
            Assert.Equal(chosen, sim.Players[1].Monster.Name);
            Assert.NotEqual("Jogador2", sim.Players[1].Name);
            saved = p.Save.Text!;
        }, ByHand);
        // A later room reloads the remembered extra seat.
        window.Play(1334, 750, q =>
        {
            EnterLocalRoom(q);
            HoldStart(q, 6);
            StartLocal(q);
            q.Frames(5);
            Assert.Equal(chosen, q.App.Run!.Players[1].Monster.Name);
            Assert.NotEqual("Jogador2", q.App.Run!.Players[1].Name);
        }, saved);
    }

    [Fact]
    public void CompactPanelsShowIconTitleRarityPriceFullDescriptionAndTools() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        string module = p.App.Content.Modules[0].Id;
        sim.Players[0].Bits = 20;
        string longText = "Uma descricao bem comprida para conferir que o painel mostra tudo";
        string otherText = "Outra descricao exclusiva da segunda carta";
        sim.Players[0].Decision = new Decision("Escolha", [
            new Card(CardKind.Module, "Primeira", longText, 1, module) { Price = 5 },
            new Card(CardKind.Module, "Segunda", otherText, 2, module),
        ], LevelUp: true);
        sim.Players[1].Decision = new Decision("Outra", [
            new Card(CardKind.Module, "Terceira", "Descricao do jogador dois", 0, module),
            new Card(CardKind.Module, "Quarta", "Segunda opcao do jogador dois", 0, module),
        ], LevelUp: true);
        for (int i = 0; i < 600 && !(p.App.CardsShownFor(0) && p.App.CardsShownFor(1)); i++) p.Frames();
        Assert.True(p.App.CardsShownFor(0));
        Assert.True(p.App.CardsShownFor(1));
        string All() => string.Join(" ", p.Seen.Text.Select(t => t.Text));
        string text = All();
        Assert.Contains("Primeira", text);
        Assert.Contains("Segunda", text);
        Assert.Contains("Terceira", text);
        Assert.Contains(p.App.Content.Text("r1"), text);
        Assert.Contains(p.App.Content.Text("r2"), text);
        Assert.Contains("¢5", text);
        Assert.Contains("Uma descricao bem comprida para conferir que o painel mostra tudo", text);
        Assert.DoesNotContain("Outra descricao exclusiva da segunda carta", text);
        Assert.Contains($"module_{module}", p.Seen.Icons.Select(i => i.Name));
        var labels = p.Seen.Touch.Select(t => t.Label).ToList();
        Assert.Contains(labels, l => l.StartsWith("Recarregar", StringComparison.Ordinal));
        Assert.Contains("Pular", labels);
        Assert.Contains("Excluir", labels);
        Assert.Contains(p.Seen.Text, t => t.Text.EndsWith("s", StringComparison.Ordinal) && int.TryParse(t.Text[..^1], out _));
        // Moving pad 6's focus to its second option changes seat 2's description; seat 1 is untouched.
        Assert.Contains("Descricao do jogador dois", text);
        Assert.Contains("Uma descricao bem comprida", text);
        p.Frames(30);
        PressPad(p, 6, 13);
        p.Frames(2);
        text = All();
        Assert.Contains("Segunda opcao do jogador dois", text);
        Assert.DoesNotContain("Descricao do jogador dois", text);
        Assert.Contains("Uma descricao bem comprida", text);
        // Skipping seat 1 with the pointer answers only seat 1; seat 2 keeps its panel.
        p.Tap("Pular");
        for (int i = 0; i < 30 && sim.Players[0].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[0].Decision);
        Assert.NotNull(sim.Players[1].Decision);
    }, save: ByHand);

    [Fact]
    public void OneSeatsRevealDoesNotHoldAnotherSeatsCards() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        string module = p.App.Content.Modules[0].Id;
        sim.Players[0].Decision = new Decision("Primeira", [new Card(CardKind.PowerUp, "A", "t", 3, "brasito")], LevelUp: true);
        for (int i = 0; i < 600 && !p.App.CardsShownFor(0); i++) p.Frames();
        Assert.True(p.App.CardsShownFor(0));
        Assert.False(p.App.CardsShownFor(1));
        sim.Players[1].Decision = new Decision("Segunda", [new Card(CardKind.PowerUp, "B", "t", 3, "brasito")], LevelUp: true);
        p.Frames(2);
        Assert.False(p.App.CardsShownFor(1), "the second seat's draw is still running");
        Assert.True(p.App.CardsShownFor(0), "the first seat's panel stays while the other draws");
        for (int i = 0; i < 600 && !p.App.CardsShownFor(1); i++) p.Frames();
        Assert.True(p.App.CardsShownFor(1));
        Assert.True(p.App.CardsShownFor(0));
    }, save: ByHand);

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void CompactPanelsFitForTwoAndForAFullRoom(int width, int height)
    {
        foreach (int seats in new[] { 2, width > height ? 8 : 4 }) // standing up, four at most (asked for by Igor)
            window.Play(width, height, p =>
            {
                EnterLocalRoom(p);
                for (int id = 2; id < seats + 1; id++) HoldStart(p, id - 1, [.. Enumerable.Range(1, id - 2)]);
                p.App.LookFromAbove(); // test the shared compact panels; split view is tested separately
                p.Frames(3);
                StartLocal(p);
                p.Frames(5);
                Simulation sim = p.App.Run!;
                Assert.Equal(seats, sim.Players.Length);
                sim.Immortal = true;
                string module = p.App.Content.Modules[0].Id;
                for (int i = 0; i < seats; i++)
                    sim.Players[i].Decision = new Decision($"D{i}", [
                        new Card(CardKind.Module, $"A{i}", "Texto de teste", 1, module) { Price = 5 },
                        new Card(CardKind.Module, $"B{i}", "Outra descricao", 2, module),
                    ], LevelUp: true);
                bool AllShown() { for (int i = 0; i < seats; i++) if (!p.App.CardsShownFor(i)) return false; return true; }
                for (int i = 0; i < 900 && !AllShown(); i++) p.Frames();
                Assert.True(AllShown());
                ScreenTests.Fits(p);
            }, save: ByHand);
    }

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void TwoLocalSeatsInThirdPersonDrawSplitViewsAndSwitchBackThroughACommand(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.True(sim.IsSplit(sim.Screens[sim.Local]));
        Assert.True(p.App.SplitFrames > 0);
        // Both panels stay inside the split views and each controller answers its own.
        OpenTwoDecisions(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "AAA");
        Assert.Contains(p.Seen.Text, t => t.Text == "BBB");
        ScreenTests.Fits(p);
        p.Frames(30);
        PressPad(p, 6, 0);
        for (int i = 0; i < 30 && sim.Players[1].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[1].Decision);
        Assert.NotNull(sim.Players[0].Decision);
        // Switching to the shared camera sends the ordered split command.
        int before = p.App.SplitFrames;
        p.App.LookFromAbove();
        p.Frames(10);
        Assert.False(sim.IsSplit(sim.Screens[sim.Local]));
        p.Frames(5);
        Assert.Equal(before, p.App.SplitFrames);
    }, save: ByHand);

    /// <summary>In these windows the pixels of a half are smaller than those of the whole, and the letters were painted again twice in each frame: 5 FPS on any PC.</summary>
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1080, 1920)]
    public void TheSplitScreenPaintsTheLettersOnlyOnce(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        StartLocal(p);
        p.Frames(10);
        Assert.True(p.App.SplitFrames > 0);
        int before = GameApp.LetterPaintings, frames = p.App.SplitFrames;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        p.Frames(20);
        Assert.True(p.App.SplitFrames >= frames + 20);
        Assert.Equal(before, GameApp.LetterPaintings);
    }, save: ByHand);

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

    /// <summary>Some systems send each press of the controller again as a key, or as a mouse, a little later. The lit place stays (told by Igor).</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void WhatRepeatsTheControllerDoesNotTakeItsPlace(int width, int height) => window.Play(width, height, p =>
    {
        foreach (string scene in new[] { "Title", "Options", "MapSelect" })
        {
            p.App.Open(scene);
            Press(p, 10);
            foreach ((int button, KeyboardKey key) in new[] { (13, KeyboardKey.Down), (13, KeyboardKey.Down), (12, KeyboardKey.Up), (15, KeyboardKey.Right) })
            {
                Hold(p, 1u << button); p.Frames(2);
                p.Platform.Keys.Add((int)key); p.Frames(4);
                Hold(p); p.Frames();
                Rectangle? lit = p.App.LitPlace;
                p.Frames(3);
                p.Platform.Keys.Clear();
                p.App.MouseMoved(5, 0);
                p.Frames(10);
                Assert.Equal(Device.Pad, p.App.Using);
                Assert.NotEmpty(p.App.FocusedPlaces);
                Assert.Equal(lit, p.App.LitPlace);
            }
            // Who really takes the keyboard or the mouse has them.
            p.Frames(40);
            Type(p, KeyboardKey.Down);
            Assert.Equal(Device.Keys, p.App.Using);
            Press(p, 10);
            Type(p, KeyboardKey.W);
            Assert.Equal(Device.Keys, p.App.Using);
            Press(p, 10);
            p.Frames(40);
            p.App.MouseMoved(5, 0); p.Frames();
            Assert.Equal(Device.Keys, p.App.Using);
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
        Press(p, 14); // lying down, the name is in the column on the left
        for (int i = 0; i < 3; i++) Press(p, 12);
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
        }, touch: true, save: ByHand);
        window.Play(2340, 1080, p =>
        {
            p.Frames(2);
            p.Tap("Jogar");
            Assert.Empty(p.Platform.Buzzes);
        }, touch: true, save: """{"version":2,"accountVersion":3,"comic":"brasito","panels":{"brasito":1},"setupSeen":9,"phoneVibration":3}""");
    }

    private static List<string> Felt(Player p) { var all = new List<string>(); p.App.Vibrator.Played = all.Add; return all; }

    private static Structure Beside(Player p, StructureKind kind)
    {
        Simulation sim = p.App.Run!;
        Structure s = sim.Map.Structures.First(s => s.Kind == kind);
        sim.Player.Position = sim.Player.Previous = s.Position + new Vector2(0, 14);
        return s;
    }

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void ATowerIsFeltWhileItCharges(int width, int height) => window.Play(width, height, p =>
    {
        Hold(p); p.Frames();
        Run(p);
        Press(p, 10);
        Structure tower = Beside(p, StructureKind.Statue);
        var felt = Felt(p);
        p.Platform.Rumbles.Clear();
        p.Frames(60);
        float early = p.App.Vibrator.Under;
        Assert.InRange(early, 0.1f, 0.3f);
        p.Frames(60);
        Assert.True(p.App.Vibrator.Under > early);
        Assert.Contains(p.Platform.Rumbles, r => r.Heavy > 0.1f);
        // Away from it, it stops at once; back, it goes on from where the charge is.
        float charge = tower.Charge;
        p.App.Run!.Player.Position += new Vector2(0, 200);
        p.Frames(3);
        Assert.Equal(0, p.App.Vibrator.Under);
        Assert.Equal(0, p.Platform.Rumbles[^1].Heavy);
        Assert.DoesNotContain("done", felt);
        Beside(p, StructureKind.Statue);
        p.Frames(3);
        Assert.True(p.App.Vibrator.Under >= 0.1f + 0.15f * tower.Charge / 5, $"{p.App.Vibrator.Under} {charge}");
        // A pause stops it.
        Press(p, 9);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        Assert.Equal(0, p.App.Vibrator.Under);
        Assert.Equal(0, p.Platform.Rumbles[^1].Heavy);
        p.Frames(30);
        Press(p, 9);
        for (int i = 0; i < 600 && p.App.Run!.Decision is null; i++) p.Frames();
        Assert.Equal("done", felt[^1]);
        p.Frames(30);
        Assert.Equal(0, p.App.Vibrator.Under);
        Assert.Contains(p.Platform.Rumbles, r => MathF.Abs(r.Heavy - 0.4f) < 0.01f);
        Assert.Equal(0, p.Platform.Rumbles.FindLast(r => MathF.Abs(r.Heavy - 0.4f) > 0.01f).Heavy);
    });

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 4)]
    [InlineData(false, 3)]
    public void TheBossIsFeltComingFallingAndFighting(bool quiet, int level) => window.Play(1334, 750, p =>
    {
        Hold(p); p.Frames();
        Run(p);
        Press(p, 10);
        Simulation sim = p.App.Run!;
        var speaker = (TestSpeaker)p.Platform.Speaker!;
        p.App.StartAudio();
        Beats beats = p.App.Content.Beats[0];
        var felt = Felt(p);
        p.Platform.Rumbles.Clear();
        Core.Systems.SpawnSystem.CallBoss(sim, sim.Player.Position + new Vector2(90, 0));
        Entrance e = sim.Entrance!;
        if (e.Bosses.Count == 1) e.Bosses.Add(e.Bosses[0] with { Land = e.Bosses[0].Land + 1 });
        float most = 0, first = 0;
        while (e.Landed == 0) { p.Frames(); if (e.Age > 0.2f && first == 0) first = p.App.Vibrator.Under; most = MathF.Max(most, p.App.Vibrator.Under); }
        if (level == 3) { Assert.Equal(0, most); }
        else
        {
            Assert.InRange(first, 0.35f, 0.6f);
            Assert.InRange(most, 0.7f, 0.8f);
        }
        while (e.Waiting) p.Frames();
        p.Frames(40);
        Assert.Equal(level == 3 ? 0 : 2, felt.Count(f => f == "fall"));
        Assert.Equal(level == 3 ? 0 : 2, p.Platform.Rumbles.Count(r => r is { Heavy: 1, Light: 1 }));
        Assert.DoesNotContain("beat", felt);
        // Two whole bars with the drum, from the place where the sound is.
        p.Frames(60);
        felt.Clear();
        double at = beats.Parts[1].Bar * 240 / beats.Bpm - 0.01;
        for (int i = 0; i < 2 * 240 / beats.Bpm * 60; i++) { speaker.Position = at + i / 60.0; p.Frames(); }
        int expected = 2 * beats.Parts[1].Pattern.Count(c => c != '.');
        if (quiet || level == 3) Assert.DoesNotContain("beat", felt);
        else if (!felt.Contains("beat")) Assert.Fail($"tunes {string.Join(",", speaker.Tunes)} decision {sim.Decision?.Title} bosses {sim.Bosses.Count(b => sim.World.IsAlive(b))} entrance {sim.Entrance?.Waiting} felt {string.Join(",", felt)} {p.App.MusicWanted} {p.Seen.Scene} {sim.Outcome}");
        else Assert.InRange(felt.Count(f => f == "beat"), expected - 2, expected);
        // No music, no beat.
        felt.Clear();
        speaker.Position = -1;
        p.Frames(120);
        Assert.DoesNotContain("beat", felt);
    }, save: $$"""{"version":2,"accountVersion":3,"comic":"brasito","panels":{"brasito":1},"setupSeen":9,"noBossRhythm":{{(quiet ? "true" : "false")}},"padVibration":{{(level == 3 ? 3 : 0)}}}""");

    /// <summary>A phone in a browser only chooses the time: the pulses get longer and closer together.</summary>
    [Fact]
    public void APhoneFeelsTheTowerAsPulses() => window.Play(1080, 2340, p =>
    {
        Run(p);
        p.Tap(new Vector2(p.View.Width / 2f, p.View.Height / 2f));
        Beside(p, StructureKind.Statue);
        p.Platform.Buzzes.Clear();
        for (int i = 0; i < 600 && p.App.Run!.Decision is null; i++) p.Frames();
        var ramp = p.Platform.Buzzes.Where(b => b.Count == 1 && b[0].Milliseconds is > 0 and < 100).ToList();
        Assert.True(ramp.Count > 10, $"{ramp.Count}");
        Assert.True(ramp[^1][0].Milliseconds >= ramp[0][0].Milliseconds);
    }, touch: true, save: ByHand);

    [Fact]
    public void AStrongerVibrationIsNeverCutAndTheOneBehindComesBack()
    {
        Content content = Content.Load(Path.Combine(AppContext.BaseDirectory, "content"));
        var platform = new TestPlatform();
        var vibrator = new Vibrator();
        double now = 1;
        void Pass(double seconds, bool behind = true)
        {
            for (int i = 0; i < seconds * 60; i++, now += 1 / 60.0)
            {
                vibrator.Behind(behind ? content.Vibration("tower") : null, 1, 1, 0, 0.02f);
                vibrator.Update(now, platform);
            }
        }
        Pass(0.5);
        Assert.Equal(0.3f, platform.Rumbles[^1].Heavy, 3);
        vibrator.Play(content.Vibration("fall"), 1, now, platform, 0, 0.02f);
        foreach (string id in VibrationDef.Used.Where(u => u != "fall")) vibrator.Play(content.Vibration(id), 1, now, platform, 0, 0.02f);
        Pass(0.5);
        Assert.Equal((0, 1f, 1f), platform.Rumbles[^1]);
        Pass(0.3);
        Assert.Equal(0.3f, platform.Rumbles[^1].Heavy, 3);
        Pass(0.1, false);
        Assert.Equal((0, 0f, 0f), platform.Rumbles[^1]);
        // Everything has its place in the order, and the strengths that Igor asked for.
        float Most(string id) => MathF.Max(content.Vibration(id).Heavy.Max(), content.Vibration(id).Light.Max());
        Assert.Equal([0.2f, 0.4f, 0.6f, 1f], new[] { "beat", "done", "miniboss", "fall" }.Select(Most));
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

    /// <summary>Asked for by Igor: on a Nintendo controller A, on the right, accepts, and B, below, goes back. On the others it is the one below that accepts.</summary>
    [Theory, InlineData(PadKind.Nintendo, 1), InlineData(PadKind.Xbox, 0), InlineData(PadKind.PlayStation, 0)]
    [Trait("Group", "menus")]
    public void AAcceptsAndBGoesBackOnANintendoController(PadKind kind, int accept) => window.Play(1280, 720, p =>
    {
        p.App.Open("Options");
        p.Frames(2);
        Press(p, 13, kind); // lights a button
        Press(p, 1 - accept, kind);
        Assert.NotEqual(Scene.Options, p.Seen.Scene); // gone back
        p.App.Open("Options");
        p.Frames(2);
        Press(p, 13, kind);
        string before = p.Save.Text ?? "";
        Press(p, accept, kind);
        Assert.True(p.Seen.Scene != Scene.Title && (p.Seen.Scene != Scene.Options || p.Save.Text != before), "the lit button was pressed");
    });

    // ---- Review of coop-8 (decision 132) -------------------------------------------------------------------------

    // Who plays with cards chosen by hand, in every place of the device.
    private const string Hands = """ "coopBuild":"manual","extraSeats":[{"build":"manual"},{"build":"manual"},{"build":"manual"},{"build":"manual"},{"build":"manual"},{"build":"manual"},{"build":"manual"}]""";
    private const string ByHand = """{"version":2,"accountVersion":3,"comic":"brasito","panels":{"brasito":1,"voltik":1},"setupSeen":9,""" + Hands + "}";
    private const string Friend = """{"version":2,"setupSeen":9,"name":"Ana",""" + Hands + "}";
    /// <summary>How many places of the room of this device are taken.</summary>
    private static int Seats(Player p) => p.App.SeatsTaken;

    /// <summary>A room for the internet, where the places of this device still have a page each.</summary>
    private static void EnterOnlineRoom(Player p)
    {
        p.App.Open("Online"); p.Frames(2);
        p.Tap("Criar sala"); p.Frames(20);
        Assert.Equal(Scene.Room, p.Seen.Scene);
    }

    private static Decision TwoCards(Player p)
    {
        string module = p.App.Content.Modules[0].Id;
        return new Decision("Escolha", [new Card(CardKind.Module, "AAA", "t", 0, module), new Card(CardKind.Module, "BBB", "t", 0, module)], LevelUp: true);
    }

    private static void ShowCards(Player p, int local)
    {
        for (int i = 0; i < 900 && !p.App.CardsShownFor(local); i++) p.Frames();
        Assert.True(p.App.CardsShownFor(local));
        p.Frames(40);
    }

    [Fact]
    public void AloneTheControllerPicksACard() => window.Play(1334, 750, p =>
    {
        Run(p);
        Hold(p); p.Frames(2);
        Press(p, 0);
        Simulation sim = p.App.Run!;
        sim.Decision = TwoCards(p);
        ShowCards(p, 0);
        Assert.Equal(Device.Pad, p.App.Using);
        Press(p, 0);
        p.Frames(3);
        Assert.Null(sim.Decision);
    }, save: Friend);

    /// <summary>One person per device, online: the keyboard and the controller are of the same person, whichever was used first.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlineOnePersonUsesTheKeyboardAndTheController(bool padFirst) => window.PlayTogether(1920, 1080, "", (host, guest) =>
    {
        void Both(int frames) { for (int i = 0; i < frames; i++) { host.Frames(); guest.Frames(); } }
        host.App.Open("Online"); guest.App.Open("Online"); Both(2);
        host.Tap("Criar sala"); guest.Platform.Typed = "ABCDE"; guest.Tap("Entrar"); Both(30);
        host.Tap("Aceitar"); Both(60);
        if (padFirst) { Hold(host, 1); Both(1); Hold(host); Both(3); }
        guest.Tap("Pronto"); Both(10); host.Tap("Jogar"); Both(40);
        host.App.LookFromAbove(); Both(3);
        Simulation sim = host.App.Run!;
        sim.Immortal = true;
        Vector2 at = sim.Players[0].Position;
        if (padFirst) host.Platform.Keys.Add((int)KeyboardKey.D);
        else { Hold(host); Both(3); Hold(host, left: new Vector2(1, 0)); }
        Both(40);
        Assert.True(Vector2.Distance(at, sim.Players[0].Position) > 5);
        // Losing the controller does not take the hero from who is still there with a keyboard.
        host.Platform.Pads.Clear(); Both(30);
        Assert.False(sim.Players[0].Away);
    }, """{"version":2,"name":"Ana","gold":5000}""");

    [Fact]
    public void AControllerThatTookPlayerOneStillJoinsAsPlayerTwo() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        PressPad(p, 6, 0); // the first press of player 2, which browsers ask for
        HoldStart(p, 6);
        Assert.Equal(2, Seats(p));
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        p.App.LookFromAbove(); p.Frames(5);
        Vector2[] at = [.. sim.Players.Select(x => x.Position)];
        p.Platform.Keys.Add((int)KeyboardKey.D);
        p.Frames(20);
        Assert.True(Vector2.Distance(at[0], sim.Players[0].Position) > 3, "the keyboard is player 1 again");
        Assert.True(Vector2.Distance(at[1], sim.Players[1].Position) < 1);
    }, save: Friend);

    [Fact]
    public void ThePeopleOfAnotherDayKeepTheirNames()
    {
        window.Play(1334, 750, p =>
        {
            EnterLocalRoom(p);
            HoldStart(p, 6);
            HoldStart(p, 7, 6);
            StartLocal(p);
            p.Frames(5);
            Assert.Equal(["Zeca", "Duda"], p.App.Run!.Players.Skip(1).Select(x => x.Name));
        }, save: """{"version":2,"setupSeen":9,"extraSeats":[{"name":"Zeca","monster":""},{"name":"Duda","monster":""}]}""");
    }

    /// <summary>What a finger or the mouse touches in a half is what is drawn there.</summary>
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void InASplitScreenTheTapFallsWhereItIsDrawn(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        Assert.True(sim.IsSplit(0));
        sim.Players[0].Decision = TwoCards(p);
        ShowCards(p, 0);
        // The card as seen in the first half, in physical pixels.
        Vector2 seen = p.Seen.Text.First(t => t.Text == "BBB").At + new Vector2(2, 2);
        Vector2 other = width > height ? new(p.View.Width / 2f, 0) : new(0, p.View.Height / 2f);
        p.Tap(seen + other); // the same place of the other half
        p.Frames(5);
        Assert.NotNull(sim.Players[0].Decision);
        p.Tap(seen);
        for (int i = 0; i < 20 && sim.Players[0].Decision is not null; i++) p.Frames();
        Assert.Null(sim.Players[0].Decision);
        Assert.Contains(p.Seen.Touch, t => t.Label == "II");
        Rectangle pause = p.Seen.Touch.First(t => t.Label == "II").Area;
        p.Tap(new Vector2(pause.X + pause.Width / 2, pause.Y + pause.Height / 2));
        p.Frames(3);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
    }, save: Friend);

    /// <summary>The player of the glass has the stick and the buttons in their own half, also while the other chooses or uses the controller.</summary>
    [Theory]
    [InlineData(2340, 1080)]
    [InlineData(1080, 2340)]
    public void InASplitScreenTheTouchPlayerHasTheButtonsInTheirHalf(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        p.App.LookFromBehind(0);
        p.Frames(3);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        Assert.True(sim.IsSplit(0));
        PressPad(p, 6, 13);
        ScreenTests.Fits(p);
        sim.Players[1].Decision = TwoCards(p);
        p.Frames(3);
        GamepadLayout pad = Assert.NotNull(p.Seen.Gamepad);
        Assert.Contains(p.Seen.Icons, i => i.Name == "roll");
        Rectangle roll = p.Seen.Icons.First(i => i.Name == "roll").Area;
        Assert.True(width > height ? roll.X < p.View.Width / 2f : roll.Y < p.View.Height / 2f, "in the first half");
        var at = new Vector2(roll.X + roll.Width / 2, roll.Y + roll.Height / 2) * p.View.Scale + new Vector2(p.View.OffsetX, p.View.OffsetY);
        p.App.Pointer(0, at.X, at.Y, 0, 0); p.Frames(4); p.App.Pointer(2, at.X, at.Y, 0, 0); p.Frames(2);
        Assert.True(sim.Players[0].RollCooldown > 0);
        Assert.Equal(0, sim.Players[1].RollCooldown);
    }, save: Friend, touch: true);

    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void WhoIsNotChoosingKeepsPlayingWithTheirButtons(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        p.App.LookFromAbove();
        p.Frames(3);
        StartLocal(p);
        p.Frames(5);
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        sim.Players[1].Decision = TwoCards(p);
        ShowCards(p, 1);
        ScreenTests.Fits(p);
        Assert.NotNull(p.Seen.Gamepad);
        Assert.Contains(p.Seen.Icons, i => i.Name == "roll");
        Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 1");
    }, save: Friend, touch: true);

    [Fact]
    public void ARequestOverTheRoomTakesTheTapFirst() => window.PlayTogether(1334, 750, "", (host, guest) =>
    {
        void Both(int frames) { for (int i = 0; i < frames; i++) { host.Frames(); guest.Frames(); } }
        host.App.Open("Online"); guest.App.Open("Online"); Both(2);
        host.Tap("Criar sala"); guest.Platform.Typed = "ABCDE"; guest.Tap("Entrar"); Both(30);
        host.Tap("Aceitar"); Both(30);
        Assert.Contains(guest.Seen.Touch, t => t.Label == "Pronto");
    }, """{"version":2,"name":"Ana","gold":5000}""");

    [Fact]
    public void NobodyIsTrappedInTheEditorOfAnotherPlayer() => window.PlayTogether(1334, 750, "", (p, _) =>
    {
        EnterOnlineRoom(p);
        HoldStart(p, 6);
        void Edit()
        {
            Rectangle second = p.Seen.Touch.Where(t => t.Label == "...").OrderBy(t => t.Area.Y).ThenBy(t => t.Area.X).Last().Area;
            p.Tap(new Vector2(second.X + second.Width / 2, second.Y + second.Height / 2));
            p.Frames(2);
            Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 2");
        }
        Edit();
        p.Tap("Voltar"); p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "...");
        Edit();
        Pads(p); p.Frames(3); // its controller goes away
        Assert.Contains(p.Seen.Touch, t => t.Label == "...");
    }, Friend);

    /// <summary>A screen standing up has room for four, one lying down for eight; who comes after that stays out.</summary>
    [Theory]
    [InlineData(1920, 1080, 8)]
    [InlineData(1080, 2340, 4)]
    public void TheRoomOfTheDeviceHasEightPlacesLyingDownAndFourStandingUp(int width, int height, int most) => window.Play(width, height, p =>
    {
        PadLook[] looks = [PadLook.Xbox, PadLook.DualShock, PadLook.JoyConLeft, PadLook.JoyConRight, PadLook.Pro, PadLook.DualSense, PadLook.JoyCons, PadLook.Handheld, PadLook.Other];
        void All(int press) { p.Platform.Pads.Clear(); for (int k = 0; k < looks.Length; k++) p.Platform.Pads.Add(new PadState(k + 1, k is >= 2 and <= 7 && k != 5 ? PadKind.Nintendo : PadKind.Xbox, k == press ? 1u : 0, default, default, Look: looks[k])); p.Frames(2); }
        EnterLocalRoom(p);
        All(-1);
        ScreenTests.Fits(p);
        // Below is the button that goes back on a Nintendo controller: who is not in yet only comes in with it.
        for (int i = 0; i < looks.Length; i++)
        {
            All(i); All(-1);
            Assert.Equal(Scene.Room, p.Seen.Scene);
            Assert.Equal(Math.Min(i + 1, most), Seats(p));
        }
        ScreenTests.Fits(p);
        for (int i = 0; i < most; i++) Assert.Contains(p.Seen.Text, t => t.Text == $"Jogador {i + 1}");
        StartLocal(p); p.Frames(5);
        Assert.Equal(most, p.App.Run!.Players.Length);
    }, save: ByHand);

    /// <summary>With the controller each one chooses on their own card: the shoulders change, the button below confirms, first the character and then the build.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void EachControllerChoosesTheCharacterAndTheBuildOnItsOwnCard(int width, int height) => window.Play(width, height, p =>
    {
        bool Reads(string text) => p.Seen.Text.Any(t => t.Text == text);
        EnterLocalRoom(p);
        PressPad(p, 5, 0, 6); PressPad(p, 6, 0, 5); // both come in
        Assert.Equal(2, Seats(p));
        Assert.Equal(2, p.Seen.Text.Count(t => t.Text == "RB")); // the legend, one in each card
        Assert.Equal(2, p.Seen.Text.Count(t => t.Text == "Escolher"));
        ScreenTests.Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label == "Jogar");
        PressPad(p, 6, 5, 5); // the next character, only of player 2
        Assert.True(Reads("Brasito") && Reads("Voltik"));
        PressPad(p, 6, 0, 5);
        Assert.True(Reads("Pronto") && Reads("Velocidade")); // the one suggested for the character
        PressPad(p, 6, 5, 5);
        Assert.True(Reads("Aleatório"));
        PressPad(p, 6, 0, 5);
        Assert.True(Reads("OK: Aleatório"));
        PressPad(p, 6, 1, 5); // going back is not ready any more, and once more is the character again
        Assert.True(Reads("Pronto"));
        PressPad(p, 6, 0, 5);
        PressPad(p, 5, 0, 6); PressPad(p, 5, 0, 6);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Jogar");
        ScreenTests.Fits(p);
        p.Tap("Jogar"); p.Frames(5);
        Assert.Equal([("brasito", "damage"), ("voltik", "random")], p.App.Run!.Players.Select(x => (x.Monster.Id, x.Build!.Id)));
    }, save: """{"version":2,"setupSeen":9,"name":"Ana"}""");

    /// <summary>Going back before choosing leaves: the others their place, and player 1 the room.</summary>
    [Fact]
    public void GoingBackBeforeChoosingLeavesThePlace() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        PressPad(p, 5, 0, 6); PressPad(p, 6, 0, 5);
        PressPad(p, 6, 1, 5);
        Assert.Equal(1, Seats(p));
        PressPad(p, 5, 1, 6);
        Assert.Equal(Scene.Online, p.Seen.Scene);
    }, save: ByHand);

    /// <summary>A custom build with friends: one weapon after the other on the own card, by pictures, while the others go on with theirs.</summary>
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2340, 1080)]
    [InlineData(1080, 2340)]
    [InlineData(640, 400)]
    public void TheWeaponsOfACustomBuildAreChosenOnTheOwnCard(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        PressPad(p, 5, 0, 6); PressPad(p, 6, 0, 5);
        PressPad(p, 6, 0, 5); // the character
        PressPad(p, 6, 4, 5); PressPad(p, 6, 4, 5); // from the first automatic one back by the one by hand to the last, the custom
        Assert.Contains(p.Seen.Text, t => t.Text == "Personalizada");
        PressPad(p, 6, 0, 5);
        ScreenTests.Fits(p);
        Assert.DoesNotContain(p.Seen.Text, t => t.Text == "Personalizada");
        PressPad(p, 5, 5, 6); // player 1 goes on choosing the character at the same time
        Assert.Contains(p.Seen.Text, t => t.Text == "Voltik");
        PressPad(p, 5, 0, 6); PressPad(p, 5, 0, 6);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label == "Jogar"); // not while somebody is still choosing
        PressPad(p, 6, 5, 5); // another one for the first place
        for (int i = 0; i < 12; i++)
        {
            Assert.Contains(p.Seen.Text, t => t.Text == (i < 6 ? $"Arma {i + 1}/6" : $"Melhoria {i - 5}/6"));
            if (i is 0 or 6) ScreenTests.Fits(p);
            // Its name on the card, and what it does below.
            Assert.Contains(p.Seen.Text, t => i < 6 ? p.App.Content.Powers.Any(w => w.Name == t.Text) : p.App.Content.Protocols.Any(w => w.Name == t.Text));
            Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Jogador 2, ", StringComparison.Ordinal));
            PressPad(p, 6, 0, 5);
        }
        ScreenTests.Fits(p);
        p.Tap("Jogar"); p.Frames(5);
        PlayerState second = p.App.Run!.Players[1];
        Assert.Equal(Builds.Custom, second.Build!.Id);
        Assert.Equal((6, 6), (second.Weapons.Length, second.Improvements.Length));
        Assert.Equal(p.App.Content.Powers.Where(w => w.Id != second.Monster.Power).ElementAt(1).Id, second.Weapons[0]);
    }, save: """{"version":2,"setupSeen":9,"name":"Ana"}""");

    /// <summary>Who plays with the keyboard or the touch chooses on the card too, and the host says how many weapons everybody may have.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void WithoutAControllerTheCardHasItsOwnButtons(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6);
        PressPad(p, 6, 0); PressPad(p, 6, 0);
        // The card has the character between its buttons and the build, which opens the page with all of them and comes back.
        p.Tap(p.Seen.Touch.Where(t => t.Label == "Dano").MinBy(t => t.Area.Y).Label); p.Frames(2);
        ScreenTests.Fits(p);
        foreach (string name in new[] { "Convencional", "Dano", "Velocidade", "Tanque", "Personalizada" }) Assert.Contains(p.Seen.Touch, t => t.Label == name);
        p.Tap("Tanque"); p.Frames(2);
        Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 2"); // the room again
        ScreenTests.Fits(p);
        p.Tap("Tanque"); p.Frames(2);
        p.Tap("Personalizada"); p.Frames(2);
        ScreenTests.Fits(p);
        string[] weapons = [.. p.App.Content.Powers.Select(w => w.Id).Where(id => id != p.App.Content.Monsters[0].Power).Take(6)], improvements = [.. p.App.Content.Protocols.Where(w => w.Stat != "random").Select(w => w.Id).Take(6)];
        foreach (string id in weapons) TapIcon(p, "power_" + id);
        p.Tap("Faltam 6"); p.Frames(2); // goes to what is missing
        ScreenTests.Fits(p);
        foreach (string id in improvements) TapIcon(p, "protocol_" + id);
        p.Tap("Usar build"); p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Personalizada");
        Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 2");
        ScreenTests.Fits(p);
        StartLocal(p); p.Frames(5);
        Simulation sim = p.App.Run!;
        Assert.Equal([Builds.Custom, "damage"], sim.Players.Select(x => x.Build!.Id));
        Assert.Equal(weapons, sim.Players[0].Weapons);
        Assert.Equal(improvements, sim.Players[0].Improvements);
        sim.Use(1);
        Assert.Equal((4, 4), (sim.PowerSlots, sim.ProtocolSlots));
        sim.Use(sim.Local);
        // A level is taken at once: no panel, and a word over the hero of who it was.
        sim.Immortal = true;
        sim.Players[1].PendingLevels = 1;
        for (int i = 0; i < 120 && sim.Players[1].Picks.Count == 0; i++) p.Frames();
        AutoPick pick = Assert.Single(sim.Players[1].Picks);
        p.Frames(2);
        Assert.Null(sim.Players[1].Decision);
        Assert.Contains(p.Seen.Text, t => t.Text == $"Nv {pick.Level} {pick.Card.Title}");
    }, save: """{"version":2,"setupSeen":9,"name":"Ana"}""");

    /// <summary>An unfinished custom build of an older save holds the room until it is finished or changed.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void AnUnfinishedBuildHoldsTheRoomAndEverythingIsOpenInIt(int width, int height) => window.Play(width, height, p =>
    {
        EnterLocalRoom(p);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Desafio"); // nothing was beaten yet
        HoldStart(p, 6);
        PressPad(p, 6, 0); PressPad(p, 6, 0);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Falta a build");
        p.Tap("Personalizada 2/12"); p.Frames(2);
        p.Tap("Convencional"); p.Frames(2);
        ScreenTests.Fits(p);
        StartLocal(p); p.Frames(5);
        Assert.Null(p.App.Run!.Players[0].Build);
        Assert.Empty(p.App.Run.Players[0].Banned);
    }, save: """{"version":2,"setupSeen":9,"name":"Ana","coopBuild":"custom","coopWeapons":"saw,mines"}""");

    /// <summary>The mouse passing over a weapon or an improvement tells its name and what it does, without choosing it.</summary>
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void PassingOverAPartOfTheBuildTellsWhatItIs(int width, int height) => window.Play(width, height, p =>
    {
        void Pass(string icon)
        {
            Rectangle at = p.Seen.Icons.First(t => t.Name == icon).Area;
            Vector2 to = p.Physical(new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2));
            p.App.Pointer(3, to.X, to.Y, 0, mouse: true); p.Frames(2);
        }
        bool Told(string words) => string.Join(' ', p.Seen.Text.Select(t => t.Text)).Contains(words, StringComparison.Ordinal);
        EnterLocalRoom(p);
        p.Tap("Dano"); p.Tap("Personalizada"); p.Frames(2);
        PowerDef saw = p.App.Content.Powers.First(w => w.Id == "saw");
        Assert.False(Told(saw.Name));
        Pass("power_saw");
        Assert.True(Told(saw.Name) && Told(saw.Text.Split(' ')[0]));
        Assert.Contains(p.Seen.Touch, t => t.Label == "Faltam 12"); // nothing was chosen
        ScreenTests.Fits(p);
        p.Tap(p.Seen.Touch.First(t => t.Label.StartsWith("Melhorias", StringComparison.Ordinal)).Label); p.Frames(2);
        ProtocolDef repair = p.App.Content.Protocols.First(w => w.Id == "repair");
        TapIcon(p, "protocol_repair"); p.Frames(2); // and a touch tells it too
        Assert.True(Told(repair.Name));
        ScreenTests.Fits(p);
    }, save: """{"version":2,"setupSeen":9,"name":"Ana"}""");

    /// <summary>Alone, a build takes the cards only on a map with two of its difficulties beaten.</summary>
    [Theory]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    public void AloneTheBuildOpensAfterTwoDifficultiesOfTheMap(int width, int height)
    {
        void Try(string cleared, bool open) => window.Play(width, height, p =>
        {
            p.App.Open("MapSelect"); p.Frames(2);
            ScreenTests.Fits(p);
            p.Tap(open ? "Build: Convencional" : p.Seen.Touch.First(t => t.Label.StartsWith("Build", StringComparison.Ordinal) && t.Label.Contains("2 ")).Label);
            Assert.Equal(open, p.Seen.Touch.Any(t => t.Label == "Automática"));
            if (open) { ScreenTests.Fits(p); p.Tap("Automática"); p.Frames(2); }
            if (open) { p.Tap("Velocidade"); p.Frames(2); ScreenTests.Fits(p); }
            p.Tap("Jogar"); p.Frames(5);
            Assert.Equal(open ? "agility" : null, p.App.Run!.Player.Build?.Id);
        }, save: $$"""{"version":2,"setupSeen":9,"name":"Ana","cleared":{{cleared}}}""");
        Try("""["cabos:1"]""", false);
        Try("""["cabos:1","cabos:2"]""", true);
    }

    /// <summary>Alone a person puts builds together: weapons, improvements and attributes, with a name that is suggested and may be written.</summary>
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1334, 750)]
    [InlineData(1080, 2340)]
    [InlineData(360, 640)]
    [InlineData(640, 400)]
    public void ABuildIsPutTogetherAndKept(int width, int height) => window.Play(width, height, p =>
    {
        bool Tab(string name) { Rectangle at = p.Seen.Touch.First(t => t.Label.StartsWith(name, StringComparison.Ordinal) && !t.Label.Contains(':')).Area; p.Tap(new Vector2(at.X + 5, at.Y + 5)); p.Frames(2); return true; }
        p.App.Open("MapSelect"); p.Frames(2);
        p.Tap("Build: Convencional"); p.Tap("Automática"); p.Frames(2);
        p.Tap("Personalizada"); p.Frames(2);
        ScreenTests.Fits(p);
        TapIcon(p, "power_saw"); TapIcon(p, "power_mines");
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("Minas de", StringComparison.Ordinal));
        Tab("Melhorias"); ScreenTests.Fits(p); TapIcon(p, "protocol_repair");
        Tab("Status"); ScreenTests.Fits(p); TapIcon(p, "stat_crit");
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label is "Nome: Serra + Crítico" or "Serra + Crítico");
        p.Tap("Salvar build"); p.Frames(2);
        ScreenTests.Fits(p);
        p.Tap("Build: Serra + Crítico"); p.Frames(2); // it went back to the map, with the build in use
        ScreenTests.Fits(p);
        SavedBuild kept = Assert.Single(Profile.Parse(p.Save.Text).MyBuilds);
        Assert.Equal(("Serra + Crítico", false, "saw,mines", "repair", "crit"), (kept.Name, kept.Named, kept.Weapons, kept.Improvements, kept.Focus));
        // A name of the person stays, whatever is chosen after it.
        p.Tap("Mudar"); p.Frames(2);
        ScreenTests.Fits(p);
        p.Platform.Typed = "Mata chefe";
        p.Tap(p.Seen.Touch.First(t => t.Label.EndsWith("Serra + Crítico", StringComparison.Ordinal)).Label); p.Frames(2);
        TapIcon(p, "power_saw");
        p.Tap("Salvar build"); p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Build: Mata chefe");
        p.Tap("Jogar"); p.Frames(5);
        PlayerState me = p.App.Run!.Player;
        Assert.Equal(Builds.Custom, me.Build!.Id);
        Assert.Equal(["mines"], me.Weapons);
        Assert.Equal(["repair"], me.Improvements);
        Assert.Equal(p.App.Content.Builds.Custom.Focus, me.Build.Stats["crit"]);
    }, save: """{"version":2,"setupSeen":9,"name":"Ana","goldEarned":10,"cleared":["cabos:1","cabos:2"]}""");

    /// <summary>Who presses Start stops the run of everybody, and anybody lets it go on.</summary>
    [Fact]
    public void ThePauseOfOneStopsTheRunOfEverybody() => window.PlayTogether(1334, 750, "", (host, guest) =>
    {
        void Both(int frames) { for (int i = 0; i < frames; i++) { host.Frames(); guest.Frames(); } }
        host.App.Open("Online"); guest.App.Open("Online"); Both(2);
        host.Tap("Criar sala"); guest.Platform.Typed = "ABCDE"; guest.Tap("Entrar"); Both(30);
        host.Tap("Aceitar"); Both(60);
        guest.Tap("Pronto"); Both(10); host.Tap("Jogar"); Both(60);
        host.App.Run!.Immortal = guest.App.Run!.Immortal = true;
        Hold(guest); Both(2); Hold(guest, 1u << 9); Both(1); Hold(guest); Both(30);
        Assert.Equal((Scene.Pause, Scene.Pause), (host.Seen.Scene, guest.Seen.Scene));
        Assert.Contains(host.Seen.Text, t => t.Text == "PAUSADO POR Bia");
        ScreenTests.Fits(host);
        float at = host.App.Run!.TotalTime;
        Both(40);
        Assert.Equal(at, host.App.Run!.TotalTime);
        // The options opened over the pause keep it.
        guest.Tap("Opções"); Both(20);
        Assert.Equal(at, host.App.Run!.TotalTime);
        host.Tap("Continuar"); Both(40);
        Assert.Equal((Scene.Play, Scene.Play), (host.Seen.Scene, guest.Seen.Scene));
        Assert.True(host.App.Run!.TotalTime > at);
        Assert.True(guest.App.Run!.TotalTime > at);
    }, """{"version":2,"name":"Ana","gold":5000}""");

    /// <summary>On the same device the pause says which player asked for it, by the number that the room gave.</summary>
    [Fact]
    [Trait("Group", "menus")]
    public void ThePauseOnOneDeviceSaysWhichPlayerAsked() => window.Play(1334, 750, p =>
    {
        EnterLocalRoom(p);
        HoldStart(p, 6); // seat 2; seat 1 stays with the keyboard
        StartLocal(p); p.Frames(5);
        p.App.Run!.Immortal = true;
        Pads(p, (6, 1u << 9, default, "")); p.Frames(); Pads(p, (6, 0, default, "")); p.Frames(20);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        Assert.Contains(p.Seen.Text, t => t.Text == "PAUSADO POR Jogador 2");
        float at = p.App.Run!.TotalTime; p.Frames(20);
        Assert.Equal(at, p.App.Run!.TotalTime);
        p.Tap("Continuar"); p.Frames(30);
        Assert.True(p.App.Run!.TotalTime > at);
    });

    /// <summary>The shoulder buttons walk the row on top, and nothing marks how to accept or go back.</summary>
    [Fact]
    [Trait("Group", "menus")]
    public void TheShoulderButtonsWalkTheRowOnTop() => window.Play(1334, 750, p =>
    {
        p.App.Open("MapSelect"); p.Frames(2);
        p.Tap("Build: Convencional"); p.Tap("Automática"); p.Frames(2);
        void Press(int button) { Hold(p); p.Frames(2); Hold(p, 1u << button); p.Frames(1); Hold(p); p.Frames(2); }
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Bate mais forte", StringComparison.Ordinal));
        Press(5);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Aguenta mais", StringComparison.Ordinal));
        Press(4);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Bate mais forte", StringComparison.Ordinal));
        Assert.Contains(p.Seen.Text, t => t.Text == "RB");
        Assert.DoesNotContain(p.Seen.Text, t => t.Text is "A" or "B");
    }, save: """{"version":2,"setupSeen":9,"name":"Ana","cleared":["cabos:1","cabos:2"]}""");

    [Fact]
    [Trait("Group", "menus")]
    public void AControllerSaysWhichModelItIs()
    {
        (string Name, PadLook Look)[] all =
        [
            ("Xbox 360 Controller (XInput STANDARD GAMEPAD)", PadLook.Xbox), ("Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 09cc)", PadLook.DualShock),
            ("DualSense Wireless Controller (STANDARD GAMEPAD Vendor: 054c Product: 0ce6)", PadLook.DualSense), ("Pro Controller (STANDARD GAMEPAD Vendor: 057e Product: 2009)", PadLook.Pro),
            ("Joy-Con (L) (Vendor: 057e Product: 2006)", PadLook.JoyConLeft), ("Joy-Con (R) (Vendor: 057e Product: 2007)", PadLook.JoyConRight), ("Joy-Con L+R (STANDARD GAMEPAD Vendor: 057e Product: 200e)", PadLook.JoyCons),
            ("nintendo Handheld Joy-Con controller", PadLook.Handheld), ("nintendo Dual Joy-Con controller", PadLook.JoyCons), ("nintendo Single Joy-Con left controller", PadLook.JoyConLeft),
            ("nintendo Single Joy-Con right controller", PadLook.JoyConRight), ("nintendo Nintendo Switch Pro Controller", PadLook.Pro), ("USB Gamepad (Vendor: 0079 Product: 0011)", PadLook.Other),
        ];
        Assert.All(all, one => Assert.Equal(one.Look, PadState.LookOf(one.Name)));
    }

    /// <summary>The console tells a Joy-Con alone as if it stood up; in the hands it lies down with the rail above.</summary>
    [Theory]
    [Trait("Group", "menus")]
    [InlineData(PadLook.JoyConLeft)]
    [InlineData(PadLook.JoyConRight)]
    public void AJoyConAloneTurnsWithTheHand(PadLook look)
    {
        bool left = look == PadLook.JoyConLeft;
        PadState Told(uint buttons, Vector2 stick) => new PadState(1, PadKind.Nintendo, buttons, left ? stick : default, left ? default : stick, Look: look).LyingDown();
        // Towards the rail is up: to the right of the left one, to the left of the right one.
        Vector2 rail = new(left ? 1 : -1, 0);
        Assert.Equal(new Vector2(0, -1), Told(0, rail).Left);
        // The top of the left one is on the left of the hand, and that of the right one on the right.
        Assert.Equal(new Vector2(left ? -1 : 1, 0), Told(0, new Vector2(0, -1)).Left);
        // The same with the four buttons: towards the rail is the one above, and the top one follows the stick.
        Assert.True(Told(1u << (left ? 15 : 2), default).Down(3));
        Assert.True(Told(1u << (left ? 12 : 3), default).Down(left ? 2 : 1));
        Assert.True(Told(1u << (left ? 8 : 9), default).Down(9));
    }
}
