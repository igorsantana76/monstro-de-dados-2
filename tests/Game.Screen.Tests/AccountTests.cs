using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>The account on the screen (decision 160): what a run brought, what comes next, and what is still shut.</summary>
[Collection("window")]
public sealed class AccountTests(GameWindow window)
{
    private const string New = """{"version":2,"accountVersion":1,"setupSeen":9,"gold":6,"goldEarned":6}"""; // an account whose level still came from its Ouro: 6 of 10

    private static bool Says(Player p, string text) => p.Seen.Text.Any(t => t.Text.Contains(text, StringComparison.Ordinal));

    private static void Lose(Player p)
    {
        p.Tap("II");
        p.Tap("Sair");
        p.Frames(1);
        Assert.Equal(Scene.Result, p.Seen.Scene);
    }

    /// <summary>Two levels at once: the bar stops at each one for its card, and the result then tells both.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void ARunFillsTheBarAndShowsWhatItOpened(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        p.App.Run!.Player.Kills = 1500; // two missions, and their XP
        p.App.Run.Player.Level = 30;
        Lose(p);
        ScreenTests.Fits(p);
        Assert.True(Says(p, "XP") && Says(p, "Ouro ganho"));
        var cards = new List<string>();
        for (int i = 0; i < 1500 && (cards.Count == 0 || i % 300 != 299); i++)
        {
            p.Frames(1);
            if (p.Seen.Text.FirstOrDefault(t => t.Text.StartsWith("CONTA NÍVEL", StringComparison.Ordinal)).Text is not { } title) continue;
            cards.Add(title);
            ScreenTests.Fits(p);
            p.Tap("Continuar");
            p.Frames(1);
            ScreenTests.Fits(p);
        }
        Assert.NotEmpty(cards);
        Assert.Equal(Enumerable.Range(2, cards.Count).Select(n => $"CONTA NÍVEL {n}"), cards);
        Assert.Equal(cards.Count + 1, p.App.Saved.AccountLevel(p.App.Run!.Content));
        Assert.Equal(Scene.Result, p.Seen.Scene);
        ScreenTests.Fits(p);
        p.Tap("Menu");
        Assert.Equal(Scene.Title, p.Seen.Scene);
    }, New);

    /// <summary>Who is in a hurry still sees the cards, and then plays the same run again.</summary>
    [Fact]
    [Trait("Group", "menus")]
    public void PlayingAgainWaitsForTheCards() => window.Play(1080, 2340, p =>
    {
        p.App.AutoStart(0, autopilot: false, difficulty: 0);
        p.Frames(3);
        p.App.Run!.Player.Kills = 1500;
        Simulation first = p.App.Run;
        Lose(p);
        for (int i = 0; i < 20 && p.Seen.Scene == Scene.Result; i++) p.Tap(p.Seen.Touch.Any(t => t.Label == "Jogar de novo") ? "Jogar de novo" : "Continuar");
        Assert.Equal(Scene.Play, p.Seen.Scene);
        Assert.NotSame(first, p.App.Run);
        Assert.Equal((first.Monster.Id, first.MapIndex, first.DifficultyIndex), (p.App.Run!.Monster.Id, p.App.Run.MapIndex, p.App.Run.DifficultyIndex));
    }, New);

    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void TheWholeWayIsOnItsScreen(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        p.Tap("Conta");
        Assert.Equal(Scene.Account, p.Seen.Scene);
        int rewards = Account.Rewards(Content.Load(Path.Combine(AppContext.BaseDirectory, "content"))).Count;
        foreach (Rectangle at in p.Seen.Touch.Where(t => t.Label == "").Select(t => t.Area).ToArray())
        {
            p.Tap(new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2));
            ScreenTests.Fits(p);
        }
        Assert.Equal(rewards, p.Seen.Touch.Count(t => t.Label == ""));
        p.Tap("Voltar");
        Assert.Equal(Scene.Title, p.Seen.Scene);
        ScreenTests.Fits(p);
    }, New);

    /// <summary>Asked for by Igor: four places for each kind, a cross on those that are shut, and a touch tells how to open them.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void ThePauseTellsHowToOpenAPlace(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.App.Open("Pause");
        p.Frames(2);
        ScreenTests.Fits(p);
        foreach ((string under, string told) in new[] { ("Conta 2", "nível 2"), ("Conta 3", "nível 3"), ("Loja", "loja por") })
        {
            p.Tap(p.Seen.Text.First(t => t.Text == under).At + new Vector2(3, -6));
            p.Frames(1);
            Assert.Contains(told, string.Join(' ', p.Seen.Text.Select(t => t.Text)));
            ScreenTests.Fits(p);
        }
        // Everything of the foot ends at the same two edges.
        Rectangle Of(string label) => p.Seen.Touch.First(t => t.Label == label).Area;
        Rectangle quit = Of("Sair"), resume = Of("Continuar"), options = Of("Opções");
        Assert.Equal((quit.Y, quit.Height), (resume.Y, resume.Height));
        Assert.Equal(p.View.Width - quit.X, resume.X + resume.Width);
        if (p.View.Wide) Assert.Equal(quit.Y, options.Y); else Assert.Equal(quit.X, options.X);
    }, New);

    /// <summary>Asked for by Igor: only a phone has the button that turns the screen.</summary>
    [Theory, InlineData(1080, 2340, true), InlineData(2340, 1080, true), InlineData(1920, 950, false)]
    [Trait("Group", "menus")]
    public void APhoneTurnsFromThePause(int width, int height, bool touch) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.App.Open("Pause");
        p.Frames(2);
        Rectangle[] squares = [.. p.Seen.Touch.Where(t => t.Label == "" && t.Area.Width == 30).Select(t => t.Area)];
        Assert.Equal(touch ? 2 : 1, squares.Length);
        if (!touch) return;
        p.Tap(new Vector2(squares[0].X + 15, squares[0].Y + 8));
        Assert.Equal(height > width, p.Platform.Turned);
        Assert.Equal(Scene.Pause, p.Seen.Scene);
    }, New, touch: touch);

    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void AShutMonsterTellsItsLevel(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Select");
        p.Frames(2);
        Assert.True(Says(p, "Nv 4") && Says(p, "Nv 7"));
        Rectangle first = p.Seen.Touch.First(t => t.Label == "").Area;
        p.Tap(new Vector2(first.X + 5, first.Y + 5));
        ScreenTests.Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Mapa", StringComparison.Ordinal));
        p.Tap("Ver a conta");
        Assert.Equal(Scene.Account, p.Seen.Scene);
        p.Tap("Voltar");
        Assert.Equal(Scene.Select, p.Seen.Scene);
    }, New);

    /// <summary>An account from before the levels has everything, and is not told that it is on the first.</summary>
    [Theory, MemberData(nameof(ScreenTests.BothWays), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void AnOldAccountHasEverything(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        Assert.True(Says(p, "Tudo liberado"));
        ScreenTests.Fits(p);
        p.Tap("Conta");
        Assert.True(Says(p, "26 de 26"));
        ScreenTests.Fits(p);
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        Lose(p);
        Assert.True(Says(p, "Tudo liberado"));
        ScreenTests.Fits(p);
    }, """{"version":2,"setupSeen":9,"gold":6}""");
}
