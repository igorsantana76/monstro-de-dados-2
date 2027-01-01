using System.Numerics;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>The comics on the screen (decision 162): who starts, what a run brought, what comes next, what is still shut, and what is put on.</summary>
[Collection("window")]
public sealed class ComicTests(GameWindow window)
{
    private const string New = """{"version":2,"accountVersion":3,"setupSeen":9,"comic":"brasito","panels":{"brasito":1}}""";
    private const string Middle = """{"version":2,"accountVersion":3,"setupSeen":9,"gold":51,"comic":"brasito","panels":{"brasito":3,"nevi":1},"comicXp":{"brasito":138,"zunzo":140}}""";
    private static readonly Content Data = Content.Load(Path.Combine(AppContext.BaseDirectory, "content"));

    private static bool Says(Player p, string text) => p.Seen.Text.Any(t => t.Text.Contains(text, StringComparison.Ordinal));

    private static void Lose(Player p)
    {
        p.Tap("II");
        p.Tap("Sair");
        p.Frames(1);
        Assert.Equal(Scene.Result, p.Seen.Scene);
    }

    /// <summary>The first thing that the game asks: who starts. It can wait, for who brings a save, but nothing is played before it.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void TheFirstHeroIsChosen(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(3);
        Assert.Equal(Scene.Begin, p.Seen.Scene);
        ScreenTests.Fits(p);
        p.Tap("Voltar");
        p.Frames(1);
        Assert.Equal(Scene.Title, p.Seen.Scene);
        ScreenTests.Fits(p);
        p.Tap("Jogar");
        p.Frames(1);
        Assert.Equal(Scene.Begin, p.Seen.Scene);
        foreach (MonsterDef m in Data.Monsters)
        {
            p.Tap(m.Name);
            p.Frames(1);
            ScreenTests.Fits(p);
        }
        p.Tap("Nevi");
        p.Frames(1);
        p.Tap("Começar com Nevi");
        p.Frames(1);
        Assert.Equal(Scene.Title, p.Seen.Scene);
        Assert.Equal(("nevi", 1), (p.App.Saved.Comic, p.App.Saved.TotalPanels));
        p.Tap("Jogar");
        p.Frames(1);
        Assert.Equal(Scene.Select, p.Seen.Scene);
    }, """{"version":2,"accountVersion":3,"setupSeen":9}""");

    /// <summary>The bar stops at nothing: every panel that the run opens is shown in it, and a hero that is opened can play at once.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void ARunFillsTheBarAndShowsWhatItOpened(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        p.App.Run!.Player.Kills = 40000;
        Lose(p);
        ScreenTests.Fits(p);
        Assert.True(Says(p, "XP") && Says(p, "Ouro ganho"));
        for (int i = 0; i < 300; i++) { p.Frames(1); if (i % 50 == 0) ScreenTests.Fits(p); }
        Assert.Equal(1, p.App.Saved.PanelsOf("voltik"));
        Assert.True(Says(p, "Novo personagem!"));
        ScreenTests.Fits(p);
        p.Tap("Trocar revista");
        p.Frames(1);
        Assert.Equal(Scene.Comics, p.Seen.Scene);
        p.Tap("Voltar");
        p.Frames(1);
        Assert.Equal(Scene.Result, p.Seen.Scene);
        p.Tap("Jogar com Voltik");
        p.Frames(1);
        Assert.Equal(Scene.Select, p.Seen.Scene);
        Assert.True(Says(p, "Voltik"));
    }, """{"version":2,"accountVersion":3,"setupSeen":9,"comic":"voltik","panels":{"brasito":2}}""");

    /// <summary>Who is in a hurry still sees what was opened, and then plays the same run again.</summary>
    [Fact]
    [Trait("Group", "menus")]
    public void PlayingAgainWaitsForTheBar() => window.Play(1080, 2340, p =>
    {
        p.App.AutoStart(0, autopilot: false, difficulty: 0);
        p.Frames(3);
        p.App.Run!.Player.Kills = 40000;
        Simulation first = p.App.Run;
        Lose(p);
        p.Tap("Jogar de novo");
        Assert.Equal(Scene.Result, p.Seen.Scene);
        p.Frames(1);
        Assert.True(Says(p, "Quadro 2 aberto!"));
        p.Tap("Jogar de novo");
        Assert.Equal(Scene.Play, p.Seen.Scene);
        Assert.NotSame(first, p.App.Run);
        Assert.Equal((first.Monster.Id, first.MapIndex, first.DifficultyIndex), (p.App.Run!.Monster.Id, p.App.Run.MapIndex, p.App.Run.DifficultyIndex));
    }, New);

    /// <summary>A comic that gets whole asks for the next one on the same screen.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void AWholeComicAsksForTheNext(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        p.App.Run!.Player.Kills = 40000;
        Lose(p);
        p.Frames(200);
        ScreenTests.Fits(p);
        Assert.True(Says(p, "O próximo XP vai para"));
        p.Tap("Glub");
        p.Frames(1);
        ScreenTests.Fits(p);
        Assert.Equal("glub", p.App.Saved.Comic);
        Assert.False(Says(p, "O próximo XP vai para"));
    }, """{"version":2,"accountVersion":3,"setupSeen":9,"comic":"brasito","panels":{"brasito":5}}""");

    /// <summary>The shelf, each comic in each state, and the change of the one that gets the XP.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void TheXpGoesToAnotherComic(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        p.Tap("Revistas");
        p.Frames(1);
        Assert.Equal(Scene.Comics, p.Seen.Scene);
        ScreenTests.Fits(p);
        foreach (MonsterDef m in Data.Monsters)
        {
            p.Tap(m.Name);
            p.Frames(1);
            Assert.Equal(Scene.Comic, p.Seen.Scene);
            ScreenTests.Fits(p);
            p.Tap("Voltar");
            p.Frames(1);
        }
        p.Tap("Voltik");
        p.Frames(1);
        Assert.True(Says(p, "138"));
        p.Tap("Ganhar XP aqui");
        p.Frames(1);
        ScreenTests.Fits(p);
        Assert.Equal("voltik", p.App.Saved.Comic);
        Assert.Equal(138, p.App.Saved.ComicXp["brasito"]);
    }, Middle);

    /// <summary>Every tab, and everything in it touched once.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void TheCollectionShowsEverything(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        p.Tap("Coleção");
        p.Frames(1);
        foreach ((string tab, int things) in new[] { ("Heróis", Data.Monsters.Length), ("Pets", 6), ("Armas", Data.Powers.Length), ("Melhorias", Data.Protocols.Length), ("Itens", Data.Modules.Length) })
        {
            p.Tap(tab);
            p.Frames(1);
            Rectangle[] cells = [.. p.Seen.Touch.Where(t => t.Label == "").Select(t => t.Area)];
            Assert.Equal(things, cells.Length);
            foreach (Rectangle at in cells)
            {
                p.Tap(new Vector2(at.X + at.Width / 2, at.Y + at.Height / 2));
                p.Frames(1);
                ScreenTests.Fits(p);
            }
        }
        p.Tap("Visuais");
        foreach (MonsterDef m in Data.Monsters) { p.Tap(m.Name); p.Frames(1); ScreenTests.Fits(p); }
        p.Tap("Voltar");
        p.Frames(1);
        Assert.Equal(Scene.Title, p.Seen.Scene);
    }, Middle);

    /// <summary>A look is put on and taken off, a shut one is not, and a whole look takes the place of a colour. All of it reaches the run.</summary>
    [Theory, MemberData(nameof(ScreenTests.BothWays), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void LooksArePutOn(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Collection:looks");
        p.Frames(2);
        p.Tap("Brasa azul");
        p.Tap("Chapéu de couro");
        p.Tap("Fogo azul");
        p.Frames(1);
        Assert.Equal(new Outfit("brasito_blue", "brasito_leather", "brasito_bluefire"), p.App.Saved.Wears(Data, "brasito"));
        p.Tap("Cangaceiro");
        p.Frames(1);
        ScreenTests.Fits(p);
        p.Tap("Pets");
        p.Frames(1);
        p.Tap("Usar");
        p.Frames(1);
        Assert.Equal(("", "brasito_cangaceiro", "lizard"), (p.App.Saved.Wears(Data, "brasito").Color, p.App.Saved.Wears(Data, "brasito").Look, p.App.Saved.Wears(Data, "brasito").Pet));
        // A pet goes with everybody.
        Assert.Equal("lizard", p.App.Saved.Wears(Data, "nevi").Pet);
        p.App.AutoStart(0, autopilot: false);
        p.Frames(30);
        Assert.Equal(("brasito_cangaceiro", "lizard"), (p.App.Run!.Player.Outfit.Look, p.App.Run.Player.Outfit.Pet));
    }, """{"version":2,"accountVersion":3,"setupSeen":9,"comic":"nevi","panels":{"brasito":6,"nevi":1}}""");

    /// <summary>Asked for by Igor: four places for each kind, a cross on those that are shut, and a touch tells how to open them.</summary>
    [Theory, MemberData(nameof(ScreenTests.Sizes), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void ThePauseTellsHowToOpenAPlace(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.App.Open("Pause");
        p.Frames(2);
        ScreenTests.Fits(p);
        foreach ((string under, string told) in new[] { ("3 quadros", "falta 2"), ("6 quadros", "falta 5"), ("Loja", "loja por") })
        {
            Assert.True(p.Seen.Text.Any(t => t.Text == under), under + " in " + string.Join(" | ", p.Seen.Text.Select(t => t.Text)));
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
    public void AShutMonsterLeadsToItsComic(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Select");
        p.Frames(2);
        Rectangle last = p.Seen.Touch.Where(t => t.Label == "").Last().Area;
        p.Tap(new Vector2(last.X + 5, last.Y + 5));
        p.Frames(1);
        ScreenTests.Fits(p);
        Assert.True(Says(p, "Marombyte"));
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Mapa", StringComparison.Ordinal));
        p.Tap("Ver a revista");
        p.Frames(1);
        Assert.Equal(Scene.Comic, p.Seen.Scene);
        p.Tap("Voltar");
        p.Frames(1);
        Assert.Equal(Scene.Select, p.Seen.Scene);
    }, New);

    /// <summary>An account from before the unlocks has all of the game, and its looks are still to be won.</summary>
    [Theory, MemberData(nameof(ScreenTests.BothWays), MemberType = typeof(ScreenTests))]
    [Trait("Group", "menus")]
    public void AnOldAccountHasEverything(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames(2);
        ScreenTests.Fits(p);
        Assert.True(Data.Monsters.All(m => p.App.Saved.MonsterOpen(Data, m)) && Data.Powers.All(w => p.App.Saved.WeaponUnlocked(Data, w.Id)));
        p.Tap("Revistas");
        p.Frames(1);
        Assert.True(Says(p, "6 de 6 abertas"));
        ScreenTests.Fits(p);
        p.App.AutoStart(0, autopilot: false);
        p.Frames(3);
        Lose(p);
        ScreenTests.Fits(p);
    }, """{"version":2,"setupSeen":9,"gold":6}""");
}
