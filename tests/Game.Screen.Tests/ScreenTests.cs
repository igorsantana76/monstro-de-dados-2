using System.Numerics;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Every screen on phones and PCs, upright and on their side.</summary>
[Collection("window")]
public sealed class ScreenTests(GameWindow window)
{
    // Physical pixels: what a phone or a browser window really has.
    private static readonly (int Width, int Height)[] Tall = [(720, 1280), (1080, 2340), (1536, 2048)];
    private static readonly (int Width, int Height)[] Wide = [(1334, 750), (2340, 1080), (3440, 1440)];
    private const string Friend = """{"version":2,"name":"Ana","gold":5000}""";

    public static TheoryData<int, int> Sizes() => Data(Tall.Concat(Wide));
    public static TheoryData<int, int> OneOfEach() => Data([(720, 1280), (1080, 2340), (2340, 1080), (1920, 950)]);

    public static TheoryData<int, int> BothWays() => Data([(360, 640), (640, 400)]);
    public static TheoryData<int, int, bool> BothWaysAndViews() => new() { { 360, 640, false }, { 640, 400, false }, { 360, 640, true }, { 640, 400, true } };

    private static TheoryData<int, int> Data(IEnumerable<(int, int)> sizes)
    {
        var data = new TheoryData<int, int>();
        foreach ((int w, int h) in sizes) data.Add(w, h);
        return data;
    }

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void EveryMenuFits(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames();
        Assert.Equal(Wide.Contains((width, height)), p.View.Wide);
        foreach (Scene scene in (Scene[])[Scene.Title, Scene.Select, Scene.MapSelect, Scene.Shop, Scene.Begin, Scene.Comics, Scene.Comic, Scene.Collection, Scene.Missions, Scene.Options, Scene.Controls, Scene.Setup, Scene.Save, Scene.Graphics, Scene.Advanced, Scene.Lens, Scene.Online, Scene.Tune, Scene.Sets, Scene.Others])
        {
            p.App.Open(scene.ToString());
            p.Frames(2);
            Fits(p);
        }
    }, Friend);

    /// <summary>A PC and the Switch: smaller letters and lower buttons than on a phone (asked for by Igor).</summary>
    [Theory, InlineData(1280, 720), InlineData(1920, 1080), InlineData(2560, 1080), InlineData(1000, 1200)]
    [Trait("Group", "menus")]
    public void EveryMenuFitsWithoutTouch(int width, int height) => window.Play(width, height, p =>
    {
        p.Platform.Compact = true;
        p.Frames();
        foreach (Scene scene in (Scene[])[Scene.Title, Scene.Select, Scene.MapSelect, Scene.Shop, Scene.Begin, Scene.Comics, Scene.Comic, Scene.Collection, Scene.Missions, Scene.Options, Scene.Controls, Scene.Setup, Scene.Save, Scene.Graphics, Scene.Advanced, Scene.Lens, Scene.Online, Scene.Tune, Scene.Sets, Scene.Others])
        {
            p.App.Open(scene.ToString());
            p.Frames(2);
            Fits(p);
        }
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Jogar no mesmo aparelho");
        p.Frames(5);
        Assert.Equal(Scene.Room, p.Seen.Scene);
        Fits(p);
    }, Friend);

    /// <summary>Each font of Opções > Outros has its own widths.</summary>
    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "menus")]
    public void EveryFontFits(int width, int height)
    {
        foreach (Core.LetterFont font in Enum.GetValues<Core.LetterFont>())
            window.Play(width, height, p =>
            {
                foreach (Scene scene in (Scene[])[Scene.Title, Scene.Select, Scene.MapSelect, Scene.Shop, Scene.Begin, Scene.Comics, Scene.Comic, Scene.Collection, Scene.Missions, Scene.Options, Scene.Controls, Scene.Setup, Scene.Save, Scene.Graphics, Scene.Advanced, Scene.Lens, Scene.Online, Scene.Tune, Scene.Sets, Scene.Others])
                {
                    p.App.Open(scene.ToString());
                    p.Frames(2);
                    Fits(p);
                }
            }, $$"""{"version":2,"font":{{(int)font}}}""");
    }

    [Fact]
    [Trait("Group", "menus")]
    public void TheFontIsChosenInOthersAndKept() => window.Play(360, 800, p =>
    {
        p.App.Open("Others");
        p.Frames(2);
        foreach (string name in (string[])["Audiowide", "Audiowide pixel", "Oxanium", "Russo One", "Tektur", "Lilita One", "Audiowide"])
        {
            Assert.Contains(p.Seen.Touch, t => t.Label == $"Fonte: {name}");
            p.Tap($"Fonte: {name}");
            p.Frames(2);
        }
        Assert.Contains("\"font\":1", p.Save.Text);
    });

    /// <summary>See docs/START_SCREEN.md: a new monster or map must work here too.</summary>
    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "menus")]
    public void TheFirstScreenShowsEveryMonsterInEveryWorld(int width, int height)
    {
        Core.Content content = Core.Content.Load("content");
        for (int map = 0; map < content.Maps.Length; map++)
            for (int monster = 0; monster < content.Monsters.Length; monster++)
            {
                string cleared = string.Join(',', content.Maps.Take(map).SelectMany(m => Enumerable.Range(1, content.Difficulties.Length).Select(d => $"\"{m.Id}:{d}\"")));
                window.Play(width, height, p =>
                {
                    p.Frames(2);
                    Assert.Equal(monster, p.App.Star);
                    Fits(p);
                }, $$"""{"version":2,"nextStar":{{monster}},"cleared":[{{cleared}}]}""");
            }
    }

    [Fact]
    [Trait("Group", "menus")]
    public void TheFirstScreenShowsAnotherMonsterEachTime() => window.Play(360, 640, p =>
    {
        var seen = new List<int>();
        for (int i = 0; i < 7; i++)
        {
            p.App.Open("Title");
            p.Frames(3);
            seen.Add(p.App.Star);
            p.App.Open("Options");
            p.Frames(2);
        }
        Assert.Equal([5, 0, 1, 2, 3, 4, 5], seen);
        Assert.Contains("\"nextStar\":0", p.Save.Text);
    }, """{"version":2,"lastMonster":1,"nextStar":5}""");

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheRunFits(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        Fits(p);
        ControlsAreFree(p);
        p.Tap("II");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        Fits(p);
        p.Tap("Sair");
        Assert.Equal(Scene.Result, p.Seen.Scene);
        Fits(p);
    }, Friend);

    /// <summary>Asked for by Igor: the game everybody plays offers no seed to choose, and the options of a run show the one in use.</summary>
    [Theory, MemberData(nameof(BothWays))]
    public void TheSeedIsOnlyChosenWhileTesting(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("MapSelect");
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label.StartsWith("Seed", StringComparison.Ordinal));
        p.Platform.Release = true;
        p.Frames(2);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Seed", StringComparison.Ordinal));
        Fits(p);
        var seeds = new List<ulong>();
        for (int i = 0; i < 2; i++)
        {
            p.App.Open("Title");
            StartRun(p);
            seeds.Add(p.App.Run!.Seed);
            p.Tap("*");
            Assert.Equal(Scene.Options, p.Seen.Scene);
            Assert.Contains(p.Seen.Text, t => t.Text == $"Seed {seeds[i]}");
            Assert.Contains(p.Seen.Touch, t => t.Label == "Jogabilidade");
            Assert.Contains(p.Seen.Touch, t => t.Label == "Vídeo");
            Fits(p);
        }
        Assert.NotEqual(seeds[0], seeds[1]);
    });

    /// <summary>Marombyte has a coin beside the special.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheCoinFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(5, autopilot: false);
        p.Frames(3);
        Fits(p);
        ControlsAreFree(p);
    });

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void TheRoomFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Criar sala");
        p.Frames(5);
        Fits(p);
    }, Friend);

    /// <summary>The local room in both shapes, with one seat and with all eight seats filled by controllers.</summary>
    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "menus")]
    public void TheLocalRoomFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Jogar no mesmo aparelho");
        p.Frames(5);
        Assert.Equal(Scene.Room, p.Seen.Scene);
        Fits(p);
        void Pads(uint start)
        {
            p.Platform.Pads.Clear();
            for (int i = 0; i < 8; i++) p.Platform.Pads.Add(new PadState(20 + i, PadKind.Xbox, (start >> i & 1) != 0 ? 1u << 9 : 0u, default, default));
        }
        Pads(0); p.Frames(2);
        // Each further controller joins only by holding Start; seat 1 stays with keyboard/touch.
        for (int i = 0; i < 7; i++)
        {
            Pads(1u << i); p.Frames(45);
            Pads(0); p.Frames(2);
        }
        Assert.DoesNotContain(p.Seen.Text, t => t.Text == "Vaga livre");
        Fits(p);
    }, Friend);

    /// <summary>The per-seat character/name/ready editor fits both shapes.</summary>
    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "menus")]
    public void TheSeatEditorFits(int width, int height) => window.PlayTogether(width, height, "", (p, _) =>
    {
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Criar sala");
        p.Frames(20);
        var edit = p.Seen.Touch.First(t => t.Label == "...").Area;
        p.Tap(new Vector2(edit.X + edit.Width / 2, edit.Y + edit.Height / 2));
        p.Frames(2);
        Fits(p);
        p.Tap("Esperar");
        Assert.Contains(p.Seen.Touch, t => t.Label == "Pronto");
        Fits(p);
    }, Friend);

    /// <summary>The pause late in a run, with all that the hero carries, and the choice of a map with everything open.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void IconsFit(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.App.FastForward(300);
        p.App.Open("Pause");
        p.Frames(2);
        Fits(p);
        Assert.Contains(p.Seen.Icons, i => i.Name.StartsWith("power_", StringComparison.Ordinal));
        Assert.Contains(p.Seen.Icons, i => i.Name.StartsWith("protocol_", StringComparison.Ordinal));
        // A touch on an icon says what it is.
        string About() => p.Seen.Icons[0].Name;
        string about = About();
        Rectangle second = p.Seen.Icons[2].Area;
        p.Tap(new Vector2(second.X + 5, second.Y + 5));
        Assert.NotEqual(about, About());
        Fits(p);
        p.App.Open("MapSelect");
        p.Frames(2);
        p.Tap("Desafio");
        Fits(p);
        Assert.Contains(p.Seen.Icons, i => i.Name.StartsWith("objective_", StringComparison.Ordinal));
    }, """{"version":2,"accountVersion":1,"cleared":["cabos:1"]}""");

    /// <summary>Asked for by Igor: the pause tells apart each kind of thing, and shows the slots still empty.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void ThePauseShowsEachKindAndTheSlots(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.App.Open("Pause");
        p.Frames(2);
        Fits(p);
        string[] words = [.. p.Seen.Text.Select(t => t.Text)];
        foreach ((string title, string count) in new[] { ("Poderes", "1 de 4"), ("Melhorias", "0 de 4"), ("Itens", "Nada ainda"), ("Status", "Nada ainda") })
            Assert.Equal(count, words[Array.IndexOf(words, title) + 1]);

        // With everything there is, what does not fit is on further pages, all of it can be reached, and each text is there to its last word.
        Core.Simulation sim = p.App.Run!;
        sim.Player.Modules.AddRange(sim.Content.Modules);
        sim.Player.Modules.AddRange(sim.Content.Modules);
        foreach (Core.DealDef deal in sim.Content.Deals) sim.Player.Deals.Add(deal.Id);
        foreach (string stat in sim.Content.Statues.Select(u => u.Stat).Append("difficulty"))
        {
            sim.Player.Gained.Add(stat, -1);
            if (stat is "luck" or "difficulty") sim.Bonus.Add(stat, -9); // these two are told whole, with what the items gave
        }
        sim.RecomputeStats();
        var told = new HashSet<string>();
        var gained = new HashSet<string>();
        for (int page = 0; page < 8; page++)
        {
            foreach (string name in p.Seen.Icons.Select(i => i.Name).Distinct().ToArray())
            {
                if (!told.Add(name) || p.Seen.Icons.FindLastIndex(i => i.Name == name) is not (> 0 and var at)) continue;
                Rectangle icon = p.Seen.Icons[at].Area;
                p.Tap(new Vector2(icon.X + 5, icon.Y + 5));
                p.Frames(1);
                Fits(p);
                string all = string.Join(' ', p.Seen.Text.Select(t => t.Text)), text = sim.Content.Modules.FirstOrDefault(m => "module_" + m.Id == name)?.Text ?? sim.Content.Deals.FirstOrDefault(d => "deal_" + d.Id == name)?.Text ?? "";
                Assert.Contains(text.Replace('\n', ' '), all);
            }
            gained.UnionWith(p.Seen.Text.Select(t => t.Text).Where(t => t.StartsWith('-') && !sim.Content.Modules.Any(m => m.Text.StartsWith(t, StringComparison.Ordinal))));
            // The last cell of the modules and the list of attributes turn their pages.
            foreach (string mark in p.Seen.Text.Select(t => t.Text).Where(t => t.EndsWith(" >", StringComparison.Ordinal) || t.Length == 3 && t[1] == '/').ToArray())
                if (p.Seen.Text.LastOrDefault(t => t.Text == mark) is { Text: not null } next) p.Tap(next.At + new Vector2(2, 3));
            p.Frames(2);
        }
        Assert.All(sim.Content.Modules, m => Assert.Contains("module_" + m.Id, told));
        Assert.All(sim.Content.Deals, d => Assert.Contains("deal_" + d.Id, told));
        Assert.Equal(sim.Content.Statues.Length + 1, gained.Count);
    }, """{"version":2,"accountVersion":1,"goldEarned":25,"bought":{"slot_protocol":1}}""");

    /// <summary>Asked for by Igor: luck and difficulty are two attributes, and the pause tells both whatever they came from.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void ThePauseTellsLuckAndDifficultyApart(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.App.Open("Pause");
        Core.Simulation sim = p.App.Run!;
        string[] Told()
        {
            sim.RecomputeStats();
            p.Frames(2);
            Fits(p);
            string[] words = [.. p.Seen.Text.Select(t => t.Text)];
            return [.. words.Skip(Array.IndexOf(words, "Status") + 1).Where(t => t.EndsWith("% de sorte", StringComparison.Ordinal) || t.EndsWith("% de Dificuldade", StringComparison.Ordinal)).Order()];
        }
        Assert.Empty(Told());
        // An item of luck alone.
        sim.Player.Modules.Add(sim.Content.Modules.First(m => m.Id == "lucky"));
        Assert.Equal(["+12% de sorte"], Told());
        // The Tigrinho tome raises only luck; difficulty is a separate stat and raises its own line only.
        sim.Player.Protocols.Add(sim.Content.Protocols.First(o => o.Id == "tigrinho"), 4);
        Assert.Equal(["+44% de sorte"], Told());
        // Mining goes straight to the attributes.
        sim.Bonus.Add("difficulty", 0.03f);
        Assert.Equal(["+3% de Dificuldade", "+44% de sorte"], Told());
    });

    /// <summary>Asked for by Igor: the fourth slot of each kind is sold on its own, and only after the first map is beaten on Desafio.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void TheShopSaysWhatOpensASlot(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Shop");
        p.Frames(2);
        Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("4º"));
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("$80"));
    }, Friend);

    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void CardsFitAndCanBeChosen(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.Frames(2);
        int chosen = 0;
        for (int second = 0; second < 240 && chosen < 6 && p.Seen.Scene == Scene.Play; second++)
        {
            p.App.FastForward(1, stopAtDecision: true);
            p.Frames();
            for (int i = 0; i < 130 && p.App.Revealing; i++) p.Frames(); // the draw before the cards
            if (!p.App.CardsShown) continue;
            p.Frames(30); // the cards ignore touches at first
            if (!p.App.CardsShown) continue;
            Fits(p);
            Rectangle card = p.Seen.Touch.First(t => t.Label == "" && t.Area.Height >= 30).Area;
            p.Tap(new Vector2(card.X + card.Width / 2, card.Y + card.Height / 2));
            chosen++;
        }
        Assert.InRange(chosen, 3, 6);
    }, Friend);

    /// <summary>Before the cards comes a draw of one to two seconds, longer the rarer; a touch hurries it without skipping its end, and no card is taken by that touch.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void TheDrawComesBeforeTheCards(int width, int height) => window.Play(width, height, p =>
    {
        var heard = new List<string>();
        p.App.Audio.Asked = heard.Add;
        var middle = new Vector2(p.View.Width / 2f, p.View.Height * 0.6f);
        foreach (string kind in (string[])["level", "tower", "module", "chest", "boss"])
            foreach (bool touch in (bool[])[false, true])
            {
                p.App.AutoStart(0, autopilot: false);
                p.Frames(2);
                heard.Clear();
                p.App.Deal(kind);
                int frames = 0;
                while (p.App.Revealing && frames < 200)
                {
                    p.Frames();
                    frames++;
                    Assert.All(p.Seen.Text, t => Assert.InRange(t.At.X, 0, p.View.Width - GameFont.Width(t.Text)));
                    if (touch && frames == 30) p.Tap(middle);
                }
                if (touch) Assert.InRange(frames, 34, 48); // the rest of it, six times faster
                else Assert.InRange(frames, 58, 122);
                Assert.Single(heard, s => s is "reveal" or "jackpot");
                p.Frames(2);
                Assert.True(p.App.CardsShown, kind);
                Fits(p);
                p.Tap(middle); // too soon
                Assert.True(p.App.CardsShown, kind);
                p.Frames(30);
                Rectangle card = p.Seen.Touch.First(t => t.Label == "" && t.Area.Height >= 30).Area;
                p.Tap(new Vector2(card.X + card.Width / 2, card.Y + card.Height / 2));
                p.Frames(2);
                Assert.False(p.App.CardsShown, kind);
            }
    }, Friend);

    /// <summary>The fullest chest there can be, with the longest words.</summary>
    [Theory, MemberData(nameof(Sizes)), MemberData(nameof(BothWays))]
    [Trait("Group", "run")]
    public void EveryChestFits(int width, int height) => window.Play(width, height, p =>
    {
        int most = Game.Core.Content.Load("content").Drops.ChestOptions, seen = 0;
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        for (int i = 0; i < 60; i++)
        {
            p.App.Deal(i % 6 == 0 ? "chest" : "boss", 9);
            p.Frames();
            Fits(p);
            seen = Math.Max(seen, p.Seen.Icons.Count(i => i.Name.StartsWith("module_", StringComparison.Ordinal) || i.Name.StartsWith("power_", StringComparison.Ordinal)
                || i.Name.StartsWith("protocol_", StringComparison.Ordinal) || i.Name.StartsWith("stat_", StringComparison.Ordinal)));
        }
        Assert.True(seen >= most, $"only {seen} things at once");
    });

    [Theory, MemberData(nameof(OneOfEach))]
    public void TheStickMovesTheHero(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        // Without a touch screen it is a computer: the stick is fixed on the left, whatever the shape of the window.
        int edge = p.View.Wide ? 12 : 0;
        Vector2 from = p.App.Hero!.Value, at = new(46 + edge, p.View.Height - 50 - edge / 2);
        p.Finger(0, at);
        p.Finger(1, at + new Vector2(18, 0));
        p.Frames(40);
        Assert.True(p.App.Hero!.Value.X > from.X + 10, $"{from} -> {p.App.Hero}");
        p.Finger(2, at);
        p.Frames(5);
        Vector2 rest = p.App.Hero!.Value;
        p.Frames(20);
        Assert.InRange(Vector2.Distance(rest, p.App.Hero!.Value), 0, 3);
    });

    [Fact]
    public void TurningThePhoneKeepsTheRunAndDropsTheFinger() => window.Play(1080, 2340, p =>
    {
        StartRun(p);
        Vector2 at = new(60, 250);
        p.Finger(0, at);
        p.Finger(1, at + new Vector2(18, 0));
        p.Frames(20);
        foreach ((int w, int h) in new[] { (2340, 1080), (1080, 2340), (2340, 1080) })
        {
            p.Turn(w, h);
            Assert.Equal(w > h, p.View.Wide);
            Assert.Equal(Scene.Play, p.Seen.Scene);
            Fits(p);
            Vector2 rest = p.App.Hero!.Value;
            p.Frames(20);
            Assert.InRange(Vector2.Distance(rest, p.App.Hero!.Value), 0, 3);
        }
        p.Tap("II");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
    });

    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "graphics")]
    public void TheSceneScaleCanBeChosen(int width, int height) => window.Play(width, height, p =>
    {
        foreach ((string page, string option, string[] values) in new[]
        {
            ("Advanced", "Resolução 3D", new[] { "33%", "50%", "67%", "80%", "100%", "150%", "200%" }),
            ("Graphics", "FPS máximo", ["30", "60", "120", "tela (60)", "ilimitado"]),
            ("Advanced", "Tamanho do FPS", ["pequeno", "médio", "grande"]),
            ("Advanced", "Opacidade do FPS", ["25%", "50%", "75%", "100%"]),
        })
        {
            p.App.Open(page);
            p.Frames(2);
            var seen = new HashSet<string>();
            for (int i = 0; i < values.Length; i++)
            {
                Fits(p);
                seen.Add(p.Seen.Touch.Single(t => t.Label.StartsWith(option, StringComparison.Ordinal)).Label);
                p.Tap(option);
            }
            Assert.Equal(values.Select(v => $"{option}: {v}").Order(), seen.Order());
        }
    });

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void TheFrameRateFitsInEveryCorner(int width, int height)
    {
        for (int corner = 1; corner <= 4; corner++)
            foreach (string debug in (string[])["false", "true"])
                window.Play(width, height, p =>
                {
                    StartRun(p);
                    p.Frames(40);
                    (string text, Vector2 at, _) = p.Seen.Text.Single(t => t.Text.EndsWith(" FPS", StringComparison.Ordinal));
                    Assert.Equal(corner is 1 or 3, at.X + GameFont.Width(text) * 0.75f < p.View.Width / 2f); // by its middle
                    Assert.Equal(corner <= 2, at.Y < p.View.Height / 2f);
                    Fits(p);
                    var area = new Rectangle(at.X, at.Y + 1, GameFont.Width(text) * 1.5f, 12);
                    foreach ((Rectangle button, string label) in p.Seen.Touch) Assert.False(Raylib.CheckCollisionRecs(area, button), $"corner {corner}: over \"{label}\"");
                    GamepadLayout pad = p.Seen.Gamepad!.Value;
                    Assert.False(Raylib.CheckCollisionCircleRec(pad.Roll, pad.ButtonRadius, area) || Raylib.CheckCollisionCircleRec(pad.Ult, pad.ButtonRadius, area), $"corner {corner}: over a control");
                }, $$"""{"version":2,"fpsCorner":{{corner}},"fpsSize":2,"fpsOpacity":50,"testTools":{{debug}}}""");
    }

    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "graphics")]
    public void EveryQualityDraws(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        p.App.Open("Graphics");
        p.Frames(2);
        ButtonsShow(p);
        p.Tap("Avançado");
        for (int i = 0; i < 5; i++) { p.Tap("Resolução 3D"); ButtonsShow(p); }
        p.Tap("Voltar");
        var seen = new List<string>();
        for (int i = 0; i < 6; i++)
        {
            p.Tap("Qualidade");
            Fits(p);
            seen.Add(p.Seen.Touch[0].Label);
            ButtonsShow(p);
        }
        Assert.Equal(["Ultra", "Máxima", "Baixa", "Média", "Alta", "Ultra"], seen.Select(s => s["Qualidade geral: ".Length..]));
        // Each part can be changed alone, and choosing a quality brings them all back.
        p.Tap("Qualidade");
        p.Tap("Avançado");
        foreach (string part in (string[])["Sombras", "Luzes", "Brilho", "Contorno", "Partículas", "Enfeites"])
        {
            string before = p.Seen.Touch.Single(t => t.Label.StartsWith(part, StringComparison.Ordinal)).Label;
            p.Tap(part);
            Fits(p);
            Assert.DoesNotContain(before, p.Seen.Touch.Select(t => t.Label));
        }
        p.Tap("Voltar");
        Assert.Equal(Scene.Graphics, p.Seen.Scene);
        p.Tap("Voltar");
        Assert.Equal(Scene.Options, p.Seen.Scene);
    });

    /// <summary>Asked for by Igor: the full screen can come by itself, with the first touch.</summary>
    [Fact]
    public void TheFullScreenMayComeWithTheFirstTouch()
    {
        string? saved = null;
        window.Play(1920, 1080, p =>
        {
            p.Frames(2);
            p.Tap("Jogar");
            Assert.False(p.Platform.Fullscreen);
            p.App.Open("Graphics");
            p.Frames(2);
            p.Tap("Tela cheia: só no botão");
            Assert.True(p.Platform.Fullscreen);
            saved = p.Save.Text;
        });
        window.Play(1920, 1080, p =>
        {
            p.Frames(5);
            Assert.False(p.Platform.Fullscreen);
            p.Tap("Jogar");
            Assert.True(p.Platform.Fullscreen);
        }, saved);
    }

    /// <summary>Asked for by Igor: what to do is said when choosing the map and at the start of the run.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void TheObjectiveIsClear(int width, int height) => window.Play(width, height, p =>
    {
        string Words() => string.Join(' ', p.Seen.Text.Select(t => t.Text));
        p.App.Open("MapSelect");
        p.Frames(2);
        Assert.Contains("Fique forte e derrote", Words());
        p.Tap("Jogar");
        p.Frames(30);
        Fits(p);
        Assert.Contains("Fique forte e derrote", Words());
        p.Frames(60 * 9);
        Assert.DoesNotContain("Fique forte e derrote", Words());
    }, Friend);

    /// <summary>Every option of the graphics changes the picture of the run, not only the menus.</summary>
    [Theory, MemberData(nameof(BothWaysAndViews))]
    [Trait("Group", "graphics")]
    public void EveryGraphicsOptionReachesTheRun(int width, int height, bool above)
    {
        (Color[] Pixels, int Width) Picture(string options)
        {
            (Color[], int) result = default;
            window.Play(width, height, p =>
            {
                p.App.AutoStart(0, autopilot: true);
                p.App.FastForward(60);
                p.App.Probe = new ScreenProbe { FlatOnly = false };
                p.Frames(30);
                Assert.Equal(Scene.Play, p.Seen.Scene);
                // A fresh blast always throws particles, even if the hero happened to be standing still.
                var at = p.App.Run!.Player.Position + new System.Numerics.Vector2(30, 0);
                p.App.Run.Effect(Game.Core.EffectKind.Blast, at, at, 30, 1f);
                p.Frames(4); // lets the cubes spread beside the hero, clear of its body
                result = Pixels(p.Seen.World);
            }, $$"""{"version":2,"quality":4,"topView":{{(above ? "true" : "false")}}{{options}}}""");
            return result;
        }
        (Color[] usual, int side) = Picture("");
        Assert.Equal(width, side);
        Assert.Equal(usual, Picture("").Pixels); // the same run gives the same picture
        foreach (int percent in SceneScale.Steps) Assert.InRange(Picture($",\"resolution\":{percent}").Width, width * percent / 100, width * percent / 100 + 1);
        foreach (string change in (string[])["shadows\":512", "lights\":0", "glow\":0", "outline\":0", "particles\":0", "details\":0"])
            Assert.True(!usual.SequenceEqual(Picture($",\"looks\":{{\"{change}}}").Pixels), $"{change} changes nothing in the run");
        for (int quality = 1; quality <= 5; quality++)
            if (quality != 4) Assert.True(!usual.SequenceEqual(Picture($",\"quality\":{quality}").Pixels), $"quality {quality} changes nothing in the run");
    }

    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "graphics")]
    public void GraphicsCanBeChangedDuringARun(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        StartRun(p);
        Assert.Equal(width, p.Seen.World.Width); // full resolution unless the person says otherwise
        Vector2 hero = p.App.Hero!.Value;
        p.Tap("II");
        Fits(p);
        p.Tap("Opções");
        p.Tap("Vídeo");
        p.Tap("Avançado");
        Fits(p);
        Color[] before = Pixels(p.Seen.World).Pixels;
        p.Tap("Contorno");
        Assert.NotEqual(before, Pixels(p.Seen.World).Pixels); // seen at once, behind the options
        for (int i = 0; i < 3; i++) p.Tap("Resolução 3D");
        Assert.Contains("Resolução 3D: 33%", p.Seen.Touch.Select(t => t.Label));
        p.Tap("Voltar");
        p.Tap("Voltar");
        p.Tap("Voltar");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        p.Tap("Continuar");
        p.Frames(200);
        Assert.Equal(Scene.Play, p.Seen.Scene);
        Assert.InRange(p.Seen.World.Width, width / 3 - 2, width / 3 + 2);
        Assert.Equal(hero, p.App.Hero);
    });

    private static void UntilTested(Player p)
    {
        for (int i = 0; i < 4500; i++)
        {
            p.Frames();
            if (p.Seen.Touch.Any(t => t.Label == "Voltar")) { p.Frames(2); return; }
        }
        Assert.Fail("the test of the graphics never ends");
    }

    /// <summary>One touch tries the graphics on a busy scene of its own and puts the best ones to use. Here the machine is a pretended one.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "graphics")]
    public void SuggestedGraphicsAreTestedAndApplied(int width, int height) => window.Play(width, height, p =>
    {
        string Words() => string.Join(' ', p.Seen.Text.Select(t => t.Text));
        void Try(float light, float heavy)
        {
            p.App.PretendWork = (level, percent, _) => level > 2 || percent > 75 ? heavy : light;
            p.Tap("Usar o vídeo ideal");
            Fits(p);
            Assert.Equal(["Cancelar"], p.Seen.Touch.Select(t => t.Label));
        }
        // The choices of both pages.
        string[] Chosen()
        {
            string[] simple = [.. p.Seen.Touch.Take(5).Select(t => t.Label)];
            p.Tap("Avançado");
            string[] all = [.. simple, .. p.Seen.Touch.Take(9).Select(t => t.Label)];
            p.Tap("Voltar");
            return all;
        }
        p.App.Open("Graphics");
        p.Frames(2);
        p.Tap("FPS máximo"); // from what the screen shows: unlimited
        p.Tap("FPS máximo"); // 30
        p.Tap("Avançado");
        p.Tap("Sombras"); // a part changed by hand
        p.Tap("Voltar");
        string[] mine = Chosen();
        Assert.Contains(mine, l => l.EndsWith(": 30", StringComparison.Ordinal));

        // Giving up changes nothing.
        Try(0.004f, 0.04f);
        p.Frames(60);
        p.Tap("Cancelar");
        Assert.Equal(mine, Chosen());

        Try(0.004f, 0.04f);
        UntilTested(p);
        Fits(p);
        Assert.Contains("Segura 30 FPS", Words());
        Assert.Contains("Qualidade geral: Alta", Chosen());
        Assert.Contains("Resolução 3D: 67%", Chosen());
        Assert.Contains($"Sombras: {p.App.Content.Quality[2].Shadows}", Chosen());
        Assert.Contains(Chosen(), l => l.StartsWith("FPS máximo: tela", StringComparison.Ordinal)); // the limit goes to what the device starts with

        Try(0.05f, 0.05f);
        UntilTested(p);
        Fits(p);
        Assert.Contains("Só 20 FPS", Words());
        Assert.Contains("Qualidade geral: Baixa", Chosen());
    });

    /// <summary>Tested in the middle of a run, which is given back as it was, also when the phone is turned half way.</summary>
    [Theory, MemberData(nameof(BothWays))]
    [Trait("Group", "graphics")]
    public void TheRunWaitsWhileGraphicsAreTested(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        p.App.Run!.Immortal = true; // the early game can kill a still hero before the first card
        p.App.FastForward(20, stopAtDecision: true);
        p.Tap("II");
        p.Tap("Opções");
        p.Tap("Vídeo");
        Vector2 hero = p.App.Hero!.Value;
        uint run = p.App.Checksum;
        string music = p.App.MusicWanted;
        p.App.PretendWork = (_, _, _) => 0.004f;
        p.Tap("Usar o vídeo ideal");
        p.Frames(100);
        Assert.NotEqual(run, p.App.Checksum); // another scene is playing
        Assert.Equal(music, p.App.MusicWanted);
        p.Turn(height, width);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Usar o vídeo ideal");
        Assert.Equal((run, hero), (p.App.Checksum, p.App.Hero!.Value));
        p.Turn(width, height);
        p.Tap("Usar o vídeo ideal");
        UntilTested(p);
        Assert.Contains("Qualidade geral: Máxima", p.Seen.Touch.Select(t => t.Label));
        Assert.Equal((run, hero), (p.App.Checksum, p.App.Hero!.Value));
        p.Tap("Voltar");
        p.Tap("Voltar");
        Assert.Equal(Scene.Pause, p.Seen.Scene);
        p.Tap("Continuar");
        p.Frames(5);
        Assert.Equal(Scene.Play, p.Seen.Scene);
    });

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void TheSaveGoesOutAndComesBack(int width, int height)
    {
        string kept = "";
        window.Play(width, height, p =>
        {
            p.App.Open("Save");
            p.Frames(2);
            p.Tap("Copiar como texto");
            kept = p.Platform.Text;
        }, """{"version":2,"gold":4321,"fpsCorner":2,"missions":["a"],"deviceId":5}""");
        window.Play(width, height, p =>
        {
            void Paste(string text) { p.Platform.Text = text; p.Tap("Abrir arquivo"); Fits(p); }
            p.App.Open("Save");
            p.Frames(2);
            Fits(p);
            Paste(kept[..^9]);
            Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Não é um", StringComparison.Ordinal));
            Assert.Contains("\"gold\":7", p.Save.Text);
            Paste(kept);
            p.Tap("Cancelar");
            Assert.Contains("\"gold\":7", p.Save.Text);
            Paste(kept);
            p.Tap("Carregar");
            Fits(p);
            Assert.Contains("\"gold\":4321", p.Save.Text);
            Assert.Contains("\"fpsCorner\":2", p.Save.Text);
            Assert.Contains("\"deviceId\":9", p.Save.Text); // still this device
            p.Tap("Desfazer");
            Fits(p);
            Assert.Contains("\"gold\":7", p.Save.Text);
        }, """{"version":2,"gold":7,"deviceId":9}""");
    }

    /// <summary>The speed test measures one way up, waits for the phone to be turned and ends in a text to send.</summary>
    [Fact]
    [Trait("Group", "graphics")]
    public void TheSpeedTestMeasuresBothWaysUp() => window.Play(720, 1280, p =>
    {
        p.App.Open("Advanced");
        p.Frames(2);
        p.Tap("Teste longo");
        p.Frames(100);
        Fits(p);
        for (int i = 0; i < 100 && !p.Seen.Text.Any(t => t.Text.Contains("vire", StringComparison.Ordinal)); i++) p.Frames(60);
        Assert.Equal("", p.Platform.Text);
        Fits(p);
        p.Turn(1280, 720);
        for (int i = 0; i < 100 && p.Platform.Text == ""; i++) p.Frames(60);
        Assert.Equal(2, p.Platform.Text.Split("luta, ultra 67%:").Length - 1);
        Assert.Equal(2, p.Platform.Text.Split("luta, low 50%:").Length - 1);
        Assert.Equal(2, p.Platform.Text.Split("limite 60:").Length - 1);
        Assert.Contains("tempo do jogo 1.0", p.Platform.Text);
        Assert.Contains("[vertical]", p.Platform.Text);
        Assert.Contains("[horizontal]", p.Platform.Text);
        Assert.Equal(2, p.Platform.Text.Split("sem contorno:").Length - 1);
        Assert.Equal(2, p.Platform.Text.Split("luta, sem cena 3D:").Length - 1);
        Assert.Contains("som: ", p.Platform.Text);
        Assert.DoesNotContain("ultima partida", p.Platform.Text);
        p.Frames(2);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Voltar");
        Assert.Equal(Scene.Advanced, p.Seen.Scene);
    }, touch: true);

    /// <summary>The short one never asks to turn the window. After a run, the text also tells how it went.</summary>
    [Fact]
    [Trait("Group", "graphics")]
    public void TheSpeedTestEndsWithoutTurning() => window.Play(1920, 1080, p =>
    {
        p.App.StartAudio();
        StartRun(p);
        p.Frames(120);
        p.Tap("II");
        p.Tap("Opções");
        p.Tap("Vídeo");
        uint run = p.App.Checksum;
        p.Tap("Avançado");
        p.Tap("Teste curto");
        p.Frames(1800);
        Assert.Contains("ultima partida: 2 s, 60", p.Platform.Text);
        Assert.Contains("som falhou 0 ms", p.Platform.Text);
        Assert.Contains("[horizontal]", p.Platform.Text);
        Assert.DoesNotContain("[vertical]", p.Platform.Text);
        Assert.Equal(run, p.App.Checksum);
        Assert.Contains(p.Seen.Touch, t => t.Label == "Voltar");
    });

    /// <summary>With the camera behind the hero, up on the stick is where the camera looks, also after it was turned.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    public void InThirdPersonTheStickFollowsTheCamera(int width, int height) => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        StartRun(p);
        Fits(p);
        ControlsAreFree(p);
        Assert.True(p.App.ChaseShown);
        // On its side the stick is fixed; upright it appears under the thumb.
        var left = p.View.Wide ? new Vector2(58, p.View.Height - 56) : new Vector2(p.View.Width * 0.25f, p.View.Height * 0.65f);
        var right = new Vector2(p.View.Width * 0.6f, p.View.Height * 0.4f);
        Vector2 Walk(Vector2 stick)
        {
            Vector2 from = p.App.Hero!.Value;
            p.Finger(0, left);
            p.Finger(1, left + stick * 18);
            p.Frames(12);
            p.Finger(2, left);
            p.Frames(2);
            return Vector2.Normalize(p.App.Hero!.Value - from);
        }
        Assert.True(Walk(-Vector2.UnitY).Y < -0.99f); // away from the camera, which starts as the one above
        // A quarter turn to the right, by a second finger on the right half.
        float quarter = 90 / Game.Core.Content.Load("content").Graphics.ChaseTurn;
        p.Finger(0, right, 2);
        p.Finger(1, right + new Vector2(quarter / 2, 0), 2);
        p.Finger(1, right + new Vector2(quarter, 0), 2);
        p.Frames(2);
        p.Finger(2, right, 2);
        Assert.True(Walk(-Vector2.UnitY).X > 0.95f);
        Assert.True(Walk(Vector2.UnitX).Y > 0.95f);
        // Back again with the mouse, which the camera follows a little late but all the way.
        p.App.MouseTurn(-90 / Game.Core.Content.Load("content").Graphics.ChaseMouse, 0);
        p.Frames(45);
        Assert.True(Walk(-Vector2.UnitY).Y < -0.95f);
        Assert.Equal(Scene.Play, p.Seen.Scene);
    }, """{"version":2,"upright":{"controls":2,"camera":1},"sideways":{"controls":2,"camera":1}}""");

    /// <summary>The scene of the defeat: no controls, the hero in colour and all the rest grey, until "Continuar" is touched (asked for by Igor). From both views.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void TheDefeatIsAScene(int width, int height) => window.Play(width, height, p =>
    {
        for (int view = 0; view < 2; view++)
        {
            if (view == 0) StartRun(p); else { p.Tap("Menu"); StartRun(p); p.App.LookFromAbove(); p.Frames(5); }
            p.App.Kill();
            p.Frames(10);
            Assert.Empty(p.Seen.Touch);
            p.Tap(new Vector2(p.View.Width / 2f, p.View.Height - 25));
            p.Frames(170);
            Assert.NotNull(p.App.Falling);
            Assert.Equal("Continuar", Assert.Single(p.Seen.Touch).Label);
            Assert.Null(p.Seen.Gamepad);
            p.App.ClearInput(); // looking at another tab does not stop it
            p.Frames(20);
            Assert.Equal(Scene.Play, p.Seen.Scene);
            (string phrase, string joke) = p.App.LastWords;
            Assert.Contains(p.Seen.Text, t => t.Text == phrase && t.At.X >= 0);
            var lines = p.Seen.Text.Where(t => t.Text != phrase && t.Text != "Continuar").ToList();
            Assert.Equal(joke, string.Join(' ', lines.Select(l => l.Text)));
            Assert.All(lines, l => Assert.True(l.At.X >= 0 && l.At.X + GameFont.Width(l.Text) * 0.85f < p.View.Width && l.At.Y > p.View.Height * 0.1f && l.At.Y < p.View.Height * 0.25f, $"{l}"));
            (int grey, int coloured) = Colours(p);
            Assert.True(coloured > 200 && grey > 6 * coloured, $"{grey} grey and {coloured} coloured pixels");
            // It never ends by itself, and a touch that is not on the button does nothing.
            p.Frames(300);
            p.Tap(new Vector2(p.View.Width / 2f, p.View.Height / 2f));
            Assert.NotNull(p.App.Falling);
            p.Tap("Continuar");
            Assert.Null(p.App.Falling);
            Assert.Equal(Scene.Result, p.Seen.Scene);
            p.Frames(1);
            Fits(p);
            Assert.DoesNotContain(p.Seen.Text, t => t.Text == "DADOS PERDIDOS");
            Assert.Contains(phrase, string.Join(' ', p.Seen.Text.Select(t => t.Text)));
            Assert.Contains(p.Seen.Touch, t => t.Label == "Jogar de novo"); // back since decision 160
        }
        // Colours come back.
        p.Tap("Menu");
        StartRun(p);
        p.Frames(5);
        (int left, int bright) = Colours(p);
        Assert.True(bright > left / 2);
    });

    /// <summary>Leaving with the win is offered in the scene of a beaten map and, from there on, in the pause; before it there is only leaving (asked for by Igor).</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void WhoBeatTheMapLeavesWithTheWin(int width, int height)
    {
        void Try(bool paused) => window.Play(width, height, p =>
        {
            StartRun(p);
            p.App.Open("Pause"); p.Frames(2);
            Assert.Contains(p.Seen.Touch, t => t.Label == "Sair");
            Assert.DoesNotContain(p.Seen.Touch, t => t.Label == "Vencer e sair");
            p.Tap("Continuar");
            p.App.BeatBosses();
            p.Frames(430);
            Fits(p);
            if (paused)
            {
                p.Tap("Continuar"); p.Frames(3);
                p.App.Open("Pause"); p.Frames(2);
                Fits(p);
                Assert.DoesNotContain(p.Seen.Touch, t => t.Label == "Sair");
            }
            p.Tap("Vencer e sair"); p.Frames(3);
            Assert.Equal(Scene.Result, p.Seen.Scene);
            Assert.Contains(p.Seen.Text, t => t.Text == "MAPA VENCIDO!");
            Assert.NotEmpty(p.App.Saved.Cleared);
            Fits(p);
        });
        Try(false);
        Try(true);
    }

    /// <summary>A beaten map is a scene: the boss, the hero, what it opened, and the run goes on from the button only (asked for by Igor).</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void TheVictoryIsAScene(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        p.App.BeatBosses();
        Core.Simulation sim = p.App.Run!;
        Assert.True(sim.Cheering);
        p.Frames(30);
        Assert.NotNull(p.App.Feasting);
        Assert.Empty(p.Seen.Touch);
        p.Frames(400);
        Assert.True(sim.Cheering);
        Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "MAPA VENCIDO!" || t.Text.StartsWith("Tempo", StringComparison.Ordinal));
        Assert.Contains("Liberou:", string.Join(' ', p.Seen.Text.Select(t => t.Text)));
        p.Tap(new Vector2(p.View.Width / 2f, p.View.Height / 2f));
        p.Frames(5);
        Assert.True(sim.Cheering);
        p.Tap("Continuar");
        p.Frames(3);
        Assert.False(sim.Cheering);
        Assert.Null(p.App.Feasting);
        Assert.Equal((Scene.Play, Core.Outcome.Running), (p.Seen.Scene, sim.Outcome));
        // After the run, the way to the next map is on a card, and on the first screen too.
        sim.Outcome = Core.Outcome.Won;
        p.Frames(200);
        p.Tap("Continuar");
        p.Frames(2);
        Assert.Equal(Scene.Result, p.Seen.Scene);
        Fits(p);
        Assert.Contains("para abrir", string.Join(' ', p.Seen.Text.Select(t => t.Text)));
        // The levels of the account that came with it are told first.
        for (int i = 0; i < 30 && p.Seen.Scene == Scene.Result; i++) p.Tap(p.Seen.Touch.Any(t => t.Label == "Menu") ? "Menu" : "Continuar");
        p.Frames(2);
        Fits(p);
        Rectangle card = p.Seen.Touch.Where(t => t.Label == "").MaxBy(t => t.Area.Width).Area;
        p.Tap(new Vector2(card.X + card.Width / 2, card.Y + card.Height / 2));
        p.Frames(2);
        Assert.Equal(Scene.MapSelect, p.Seen.Scene);
        p.Tap("Jogar");
        Assert.Equal((0, 1), (p.App.Run!.MapIndex, p.App.Run.DifficultyIndex));
    });

    /// <summary>In a group, one who falls waits for help as before; the scene is for the end of the run, on every phone, and then the group goes back to the room.</summary>
    [Theory, MemberData(nameof(BothWays))]
    public void AGroupSeesTheDefeatTogether(int width, int height)
    {
        string weak = string.Join('\n', Game.Core.Content.Load("content").Monsters.Select(m => $"monsters.json\t{m.Id}.maxHp\t1"));
        window.PlayTogether(width, height, weak, (host, guest) =>
        {
            void Both(int frames) { for (int i = 0; i < frames; i++) { host.Frames(); guest.Frames(); } }
            host.App.Open("Online"); guest.App.Open("Online");
            Both(2);
            host.Tap("Criar sala");
            guest.Platform.Typed = "ABCDE";
            guest.Tap("Entrar");
            Both(30);
            host.Tap("Aceitar");
            Both(20);
            guest.Tap("Pronto");
            Both(10);
            host.Tap("Jogar");
            Both(20);
            Assert.Equal((Scene.Play, Scene.Play), (host.Seen.Scene, guest.Seen.Scene));
            bool alone = false;
            for (int i = 0; i < 6000 && host.App.Falling is null; i++)
            {
                Both(1);
                alone |= host.App.Fallen == 1 && host.App.Falling is null && guest.App.Falling is null;
                foreach (Player p in (Player[])[host, guest])
                    if (p.App.CardsShown && p.Seen.Touch.Count > 0 && i % 60 == 0)
                    {
                        var card = p.Seen.Touch.LastOrDefault(t => t.Label == "" && t.Area.Width >= 60 && t.Area.Height >= 30);
                        if (card.Area.Width > 0) p.Tap(new Vector2(card.Area.X + card.Area.Width / 2, card.Area.Y + card.Area.Height / 2));
                    }
            }
            Assert.NotNull(host.App.Falling);
            Assert.True(alone, "nobody was seen down with a friend standing");
            Both(20);
            Assert.NotNull(guest.App.Falling);
            Both(330);
            host.Tap("Continuar");
            guest.Tap("Continuar");
            Assert.Equal((Scene.Result, Scene.Result), (host.Seen.Scene, guest.Seen.Scene));
            Fits(host);
            Assert.Equal(host.App.Checksum, guest.App.Checksum);
            host.Tap("Voltar");
            Both(5);
            Assert.Equal(Scene.Room, host.Seen.Scene);
        }, Friend);
    }

    private static (int Grey, int Coloured) Colours(Player p)
    {
        // The tests of the panel skip the scene, which is slow to draw without a graphics card.
        ScreenProbe before = p.Seen;
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        p.Frames(1);
        Image picture = Raylib.LoadImageFromTexture(p.Seen.World);
        p.App.Probe = before;
        int grey = 0, coloured = 0;
        for (int y = 0; y < picture.Height; y += 2)
            for (int x = 0; x < picture.Width; x += 2)
            {
                Color c = Raylib.GetImageColor(picture, x, y);
                if (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) > 40) coloured++; else grey++;
            }
        Raylib.UnloadImage(picture);
        return (grey, coloured);
    }

    /// <summary>Asked for by Igor: the stick is on the left and the buttons on the right, dynamic or fixed.</summary>
    [Theory, MemberData(nameof(Sizes))]
    public void TheStickIsAlwaysOnTheLeft(int width, int height) => window.Play(width, height, p =>
    {
        p.Platform.Touch = true;
        p.Frames(1);
        for (int kind = 0; kind < 2; kind++)
        {
            p.App.Open("Controls");
            p.Frames(2);
            // The second time with the stick the other way: fixed.
            if (kind == 1) p.Tap("Direcional: Dinâmico");
            Fits(p);
            p.App.AutoStart(5, autopilot: false); // the one with a coin beside the special
            p.Frames(5);
            Fits(p);
            ControlsAreFree(p);
            GamepadLayout pad = p.Seen.Gamepad!.Value;
            float middle = p.View.Width / 2f;
            Assert.True(pad.Stick.X < middle && pad.Roll.X > middle && pad.Ult.X > middle);
            Assert.Equal(kind == 0, pad.Floating);

            Vector2 from = p.App.Hero!.Value;
            p.Finger(0, pad.Stick);
            p.Finger(1, pad.Stick + new Vector2(0, -18));
            p.Frames(12);
            p.Finger(2, pad.Stick);
            p.Frames(2);
            Vector2 gone = p.App.Hero!.Value - from;
            Assert.True(gone.Y < -4 && MathF.Abs(gone.X) < 1, $"went {gone}");

            // The other half turns the view, so the same stick now goes another way.
            var other = new Vector2(p.View.Width - pad.Stick.X, p.View.Height * 0.5f);
            p.Finger(0, other, 2);
            p.Finger(1, other + new Vector2(45, 0), 2);
            p.Finger(1, other + new Vector2(90, 0), 2);
            p.Frames(2);
            p.Finger(2, other, 2);
            from = p.App.Hero!.Value;
            p.Finger(0, pad.Stick);
            p.Finger(1, pad.Stick + new Vector2(0, -18));
            p.Frames(12);
            p.Finger(2, pad.Stick);
            p.Frames(2);
            Assert.True(p.App.Hero!.Value.X - from.X > 3);
        }
    }, """{"version":2,"upright":{"controls":2,"camera":1},"sideways":{"controls":2,"camera":1}}""");

    /// <summary>In Ajustes, one button puts everything back to the defaults and, inside a section, only that section.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void ASectionGoesBackToTheDefaults(int width, int height) => window.Play(width, height, p =>
    {
        void Files()
        {
            p.App.Open("Tune");
            p.Frames(2);
            while (p.Seen.Touch.All(t => t.Label != "Partida")) p.Tap("Voltar");
        }
        void Change(string file, string? entry)
        {
            Files();
            Fits(p);
            p.Tap(file);
            if (entry is not null) { Fits(p); p.Tap(entry); }
            p.Tap("x2");
            Fits(p);
        }
        Change("Partida", null);
        Change("Inimigos", "Esqueleto Andarilho");
        p.Tap("Esta seção ao padrão (1)");
        p.Tap("Toque de novo");
        Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Esta seção", StringComparison.Ordinal));
        Files();
        p.Tap("Tudo ao padrão (1)");
        p.Frames(300); // changed their mind
        p.Tap("Tudo ao padrão (1)");
        p.Tap("Toque de novo");
        Fits(p);
        Assert.DoesNotContain(p.Seen.Touch, t => t.Label.StartsWith("Tudo ao", StringComparison.Ordinal));
    });

    /// <summary>Ajustes is only in Opções > Outros; its search edits what it finds, and sets of changes come and go.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "menus")]
    public void AjustesHasASearchAndSets(int width, int height) => window.Play(width, height, p =>
    {
        bool Has(string label) => p.Seen.Touch.Any(t => t.Label.StartsWith(label, StringComparison.Ordinal));
        p.Frames(2);
        Assert.False(Has("Ajustes"));
        p.Tap("Opções");
        Assert.False(Has("Debug"));
        p.Tap("Outros");
        Fits(p);
        Assert.True(Has("Debug: desligado"));
        Rectangle tune = p.Seen.Touch.Single(t => t.Label == "").Area; // its name is drawn in two lines, apart from the button
        p.Tap(new Vector2(tune.X + tune.Width / 2, tune.Y + tune.Height / 2));
        Assert.Equal(Scene.Tune, p.Seen.Scene);
        Fits(p);

        p.Platform.Typed = "ANDARílho";
        p.Tap("Buscar");
        Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Inimigos > Esqueleto", StringComparison.Ordinal));
        p.Tap("x2");
        Assert.True(Has("Desfazer"));
        Fits(p);
        p.Platform.Typed = "zzzz";
        p.Tap("ANDAR");
        Fits(p);
        p.Tap("X");
        Assert.True(Has("Partida"));

        p.Tap("Conjuntos");
        Fits(p);
        p.Platform.Typed = "Um nome comprido demais";
        p.Tap("Guardar");
        Fits(p);
        p.Tap("Padrão do jogo");
        Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Em uso:", StringComparison.Ordinal));
        p.Tap("Copiar JSON");
        string plain = p.Platform.Text;
        p.Tap("Um nome");
        p.Tap("Copiar JSON");
        Assert.NotEqual(plain, p.Platform.Text);
        p.Tap("Desfazer");
        p.Tap("Abrir JSON"); // the changes again, from the file
        p.Tap("Só mudanças");
        Assert.Contains("enemies.json", p.Platform.Text);
        p.Platform.Typed = "{}";
        p.Tap("Colar JSON");
        Fits(p);
        for (int i = 0; i < 12; i++) { p.Platform.Typed = $"Conjunto {i}"; p.Tap("Guardar"); }
        Fits(p);
        while (Has("Um nome") == false) p.Tap(">>");
        int before = p.Seen.Touch.Count(t => t.Label == "X");
        p.Tap("X");
        Assert.True(Has("Apagar?"));
        Fits(p);
        p.Tap("X");
        Assert.False(Has("Um nome"));
        Assert.True(before > 0);
        p.Tap("Voltar");
        p.Tap("Voltar");
        Assert.Equal(Scene.Others, p.Seen.Scene);
    });

    /// <summary>The test panel cycles through x1, x2, x4, x8 and x16, and skips a minute taking the first card of every level.</summary>
    [Theory, MemberData(nameof(BothWays))]
    public void TheTestPanelHasEverySpeedAndSkipsAMinute(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.Frames(3);
        p.App.Run!.Immortal = true;
        p.Tap("Teste");
        Assert.Equal(Scene.Tools, p.Seen.Scene);
        Fits(p);
        foreach (string next in (string[])["x2", "x4", "x8", "x16", "x1"])
        {
            string speed = p.Seen.Touch.Single(t => t.Label.StartsWith("Tempo ", StringComparison.Ordinal)).Label[6..];
            p.Tap($"Tempo {speed}");
            Assert.Contains(p.Seen.Touch, t => t.Label == $"Tempo {next}");
            Fits(p);
        }
        long before = p.App.Run.StepCount;
        int level = p.App.Run.Player.TotalLevel;
        p.Tap("Pular 1 min");
        Assert.Equal(Scene.Play, p.Seen.Scene);
        Assert.True(p.App.Skipping);
        for (int i = 0; i < 240 && p.App.Skipping; i++) p.Frames();
        Assert.False(p.App.Skipping);
        Assert.Equal(before + 3600, p.App.Run.StepCount);
        Assert.True(p.App.Run.Player.TotalLevel > level);
        Assert.Null(p.App.Run.Decision);
    }, """{"version":2,"testTools":true}""");

    /// <summary>The bar under the hero stands still while the hero walks, the camera turns and the screen shakes, in both views.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void TheBarUnderTheHeroStandsStill(int width, int height) => window.Play(width, height, p =>
    {
        for (int view = 0; view < 2; view++)
        {
            if (view == 0) StartRun(p); else p.App.LookFromAbove();
            p.Frames(3);
            Vector2 at = p.App.HeroBar;
            Assert.InRange(at.X, p.View.Width / 2f - 1, p.View.Width / 2f + 1);
            var left = new Vector2(p.View.Width * 0.25f, p.View.Height * 0.65f);
            p.Finger(0, left);
            p.App.Shake();
            for (int i = 0; i < 60 && p.Seen.Touch.All(t => t.Label != "Pular"); i++)
            {
                p.Finger(1, left + new Vector2(MathF.Sin(i * 0.3f), -MathF.Cos(i * 0.2f)) * 18);
                p.App.MouseTurn(MathF.Sin(i * 0.5f) * 40, 0);
                p.Frames();
                Assert.Equal(at, p.App.HeroBar);
            }
            p.Finger(2, left);
        }
    });

    /// <summary>On the hardest difficulty two bosses come at once, and minibosses may join them: all have their life at the top.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheLifeOfTheBossesIsAtTheTop(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false, 0, 2);
        p.Frames(5);
        p.App.CallBosses(2);
        p.Frames(5);
        static bool BossIcon(string name) => name.StartsWith("body_", StringComparison.Ordinal) || name.StartsWith("portrait_", StringComparison.Ordinal);
        (string Name, Rectangle Area)[] all = [.. p.Seen.Icons.Where(i => BossIcon(i.Name)).Select(i => (i.Name, i.Area))];
        Assert.Equal(4, all.Length);
        Assert.All(all, icon => Assert.StartsWith("body_", icon.Name));
        Rectangle[] faces = [.. all.Select(i => i.Area)];
        Assert.All(faces, f => Assert.True(f.Y + f.Height < p.View.Height * 0.56f));
        Fits(p);
        p.Frames(60);
        Assert.Equal(faces, p.Seen.Icons.Where(i => BossIcon(i.Name)).Select(i => i.Area));
    });

    /// <summary>The name of the boss that is coming fits on every window, with both kinds of effects, and so does the option that softens them.</summary>
    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheEntranceOfTheBossesFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Options");
        p.Frames(2);
        p.Tap("Escuro/clarões");
        Fits(p);
        ButtonsShow(p);
        Assert.True(Core.Profile.Parse(p.Save.Text).SoftEntrance);
        p.Tap("Escuro/clarões");
        Assert.False(Core.Profile.Parse(p.Save.Text).SoftEntrance);
        for (int map = 0; map < 3; map++)
        {
            p.App.AutoStart(0, autopilot: false, map, 2);
            p.Frames(3);
            p.App.BringBosses(0.5f);
            for (int i = 0; i < 6; i++)
            {
                p.App.FastForward(1.3f);
                p.Frames(2);
                Fits(p);
            }
        }
    });

    /// <summary>The camera starts slowly, never goes past the end, and does the same at any frame rate.</summary>
    [Theory, InlineData(30), InlineData(60), InlineData(144)]
    public void TheMouseTurnsTheCameraSmoothly(int rate)
    {
        const float delay = 0.1f;
        var glide = new Glide();
        glide.Add(new Vector2(90, 0));
        var steps = new List<float>();
        for (int i = 0; i < rate; i++) steps.Add(glide.Step(1f / rate, delay).X);
        Assert.All(steps, s => Assert.True(s >= -0.001f));
        Assert.InRange(steps.Sum(), 89.9f, 90.001f);
        Assert.InRange(steps.Take(rate / 10).Sum(), 45, 60); // the same place after a tenth of a second
        if (rate > 100) Assert.True(steps[0] < steps[4]);

        // Under a steady hand it stays that much behind, and no more.
        for (int i = 0; i < rate; i++) { glide.Add(new Vector2(200f / rate, 0)); glide.Step(1f / rate, delay); }
        Assert.InRange(glide.Left.X, 200 * delay * 0.6f, 200 * delay * 1.1f);

        glide.Add(new Vector2(5, 5));
        glide.Stop();
        Assert.Equal(Vector2.Zero, glide.Step(0.1f, delay));
        glide.Add(new Vector2(5, 0));
        Assert.Equal(5, glide.Step(0.01f, 0).X);
    }

    [Theory, MemberData(nameof(Sizes))]
    public void TheViewCanBeChangedDuringTheRun(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        Assert.True(p.App.ChaseShown);
        for (int i = 0; i < 2; i++)
        {
            p.Tap(new Vector2(p.View.Width - 13, 62));
            p.Frames(5);
            Assert.Equal(i == 1, p.App.ChaseShown);
            Assert.Contains($"\"camera\":{(i == 0 ? 2 : 1)}", p.Save.Text);
            Fits(p);
            ControlsAreFree(p);
        }
    }, """{"version":2,"thirdPerson":false}"""); // a save from when the view from above was the default

    /// <summary>The same seed and touches give the same run in both views: the camera is only for the eyes.</summary>
    [Theory, MemberData(nameof(BothWays))]
    public void TheViewDoesNotChangeTheRun(int width, int height)
    {
        (Vector2?, uint) Run(string save)
        {
            (Vector2?, uint) end = default;
            window.Play(width, height, p =>
            {
                p.App.AutoStart(0, autopilot: true);
                p.Frames(900);
                p.App.FastForward(30);
                end = (p.App.Hero, p.App.Checksum);
            }, save);
            return end;
        }
        Assert.Equal(Run(GameWindow.Started), Run("""{"version":2,"accountVersion":3,"comic":"brasito","panels":{"brasito":1},"topView":true}"""));
    }

    private static (Color[] Pixels, int Width) Pixels(Texture2D texture)
    {
        Image picture = Raylib.LoadImageFromTexture(texture);
        var pixels = new Color[picture.Width * picture.Height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Raylib.GetImageColor(picture, i % picture.Width, i / picture.Width);
        Raylib.UnloadImage(picture);
        return (pixels, texture.Width);
    }

    /// <summary>The 3D scene really draws, at every scale and both ways up.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    [Trait("Group", "run")]
    public void TheSceneDraws(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        StartRun(p);
        for (int i = 0; i < 4; i++)
        {
            p.Turn(height, width);
            ButtonsShow(p);
            p.Turn(width, height);
            ButtonsShow(p);
            if (i == 1) p.App.LookFromBehind(130);
            if (i == 2) p.App.LookFromAbove();
        }
        Assert.Equal(Scene.Play, p.Seen.Scene);
    });

    /// <summary>The first button really is on the picture: remaking the scene once erased the texture of every box.</summary>
    private static void ButtonsShow(Player p)
    {
        Rectangle area = p.Seen.Touch[0].Area;
        Image picture = Raylib.LoadImageFromTexture(p.Seen.Panel);
        int x = (int)(area.X + area.Width / 2) * p.View.Scale, y = (int)area.Y * p.View.Scale + 1;
        Color edge = Raylib.GetImageColor(picture, x, picture.Height - 1 - y); // stored bottom-up
        Raylib.UnloadImage(picture);
        Assert.True(edge.G > 60 && edge.A > 200, $"no edge on \"{p.Seen.Touch[0].Label}\": {edge}");
    }

    /// <summary>The whole way by touch: title, monster, map, run.</summary>
    private static void StartRun(Player p)
    {
        p.Frames(2);
        foreach (string button in (string[])["Jogar", "Mapa", "Jogar"]) p.Tap(button);
        p.Frames(2);
        Assert.Equal(Scene.Play, p.Seen.Scene);
    }

    /// <summary>Nothing outside the screen, no two buttons on the same place, no words wider than their button or over other words.</summary>
    internal static void Fits(Player p)
    {
        var wrong = new List<string>();
        var screen = new Rectangle(0, 0, p.View.Width, p.View.Height);
        var touch = p.Seen.Touch;
        if (p.Seen.Scene != Scene.FirstFit) Assert.NotEmpty(touch);
        for (int i = 0; i < touch.Count; i++)
        {
            (Rectangle a, string label) = touch[i];
            if (!Inside(a, screen)) wrong.Add($"\"{label}\" {a} leaves the screen");
            // Some words are written smaller, so that they fit.
            float times = p.Seen.Text.Where(t => t.Text == label && Raylib.CheckCollisionPointRec(t.At, a)).Select(t => MathF.Min(1, t.Times)).DefaultIfEmpty(1).Min();
            // A picture to touch says its name only here and to a reader of the screen.
            bool picture = p.Seen.Icons.Any(c => Raylib.CheckCollisionRecs(c.Item1, a)) && !p.Seen.Text.Any(t => t.Text == label && Raylib.CheckCollisionPointRec(t.At, a));
            if (!picture && GameFont.Width(label) * times > a.Width - 2) wrong.Add($"\"{label}\" is wider than its button {a}");
            for (int j = 0; j < i; j++)
                if (Raylib.CheckCollisionRecs(a, touch[j].Area)) wrong.Add($"\"{label}\" {a} covers \"{touch[j].Label}\" {touch[j].Area}");
        }
        var words = p.Seen.Text.Where(t => t.Text.Trim() != "").Select(t => (t.Text, Area: new Rectangle(t.At.X, t.At.Y + 1, GameFont.Width(t.Text) * MathF.Min(1, t.Times), 8 * MathF.Min(1, t.Times)))).ToList();
        for (int i = 0; i < words.Count; i++)
        {
            if (!Inside(words[i].Area, screen)) wrong.Add($"text \"{words[i].Text}\" {words[i].Area} leaves the screen");
            for (int j = 0; j < i; j++)
                if (Raylib.CheckCollisionRecs(words[i].Area, words[j].Area)) wrong.Add($"text \"{words[i].Text}\" covers \"{words[j].Text}\"");
        }
        foreach ((Rectangle icon, string name) in p.Seen.Icons)
        {
            if (!Inside(icon, screen)) wrong.Add($"icon {name} {icon} leaves the screen");
            // Levels are written over the icon of the special attack, on purpose.
            if (p.Seen.Scene is not Scene.Play || p.App.CardsShown && !name.StartsWith("ult_", StringComparison.Ordinal))
                foreach (var word in words) if (Raylib.CheckCollisionRecs(icon, word.Area)) wrong.Add($"icon {name} covers \"{word.Text}\"");
        }
        Assert.True(wrong.Count == 0, $"{p.Seen.Scene} at {p.View.Width}x{p.View.Height}:\n{string.Join('\n', wrong)}");
    }

    private static bool Inside(Rectangle a, Rectangle screen) =>
        a.X >= -0.6f && a.Y >= -0.6f && a.X + a.Width <= screen.Width + 0.6f && a.Y + a.Height <= screen.Height + 0.6f;

    private static void ControlsAreFree(Player p)
    {
        GamepadLayout pad = Assert.NotNull(p.Seen.Gamepad);
        foreach (Vector2 at in new[] { pad.Roll, pad.Ult })
        {
            Assert.InRange(at.X, pad.ButtonRadius, p.View.Width - pad.ButtonRadius);
            Assert.InRange(at.Y, pad.ButtonRadius, p.View.Height - pad.ButtonRadius);
            foreach ((Rectangle area, string label) in p.Seen.Touch)
                Assert.False(Raylib.CheckCollisionCircleRec(at, pad.ButtonRadius, area), $"\"{label}\" is under a control");
        }
        Assert.True(Vector2.Distance(pad.Roll, pad.Ult) >= 2 * pad.ButtonRadius);
    }
}
