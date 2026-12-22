using System.Numerics;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Every screen on phones and PCs, upright and on their side.</summary>
[Collection("window")]
public sealed class ScreenTests(GameWindow window)
{
    // Physical pixels: what a phone or a browser window really has.
    private static readonly (int Width, int Height)[] Tall = [(720, 1280), (1080, 2340), (1440, 3120), (1170, 2300), (1536, 2048)];
    private static readonly (int Width, int Height)[] Wide = [(1334, 750), (2340, 1080), (1366, 650), (1920, 950), (1920, 1080), (2560, 1300), (3440, 1440)];
    private const string Friend = """{"version":1,"name":"Ana","chips":5000}""";

    public static TheoryData<int, int> Sizes() => Data(Tall.Concat(Wide));
    public static TheoryData<int, int> OneOfEach() => Data([(720, 1280), (1080, 2340), (2340, 1080), (1920, 950)]);

    private static TheoryData<int, int> Data(IEnumerable<(int, int)> sizes)
    {
        var data = new TheoryData<int, int>();
        foreach ((int w, int h) in sizes) data.Add(w, h);
        return data;
    }

    [Theory, MemberData(nameof(Sizes))]
    public void EveryMenuFits(int width, int height) => window.Play(width, height, p =>
    {
        p.Frames();
        Assert.Equal(Wide.Contains((width, height)), p.View.Wide);
        foreach (Scene scene in (Scene[])[Scene.Title, Scene.Select, Scene.MapSelect, Scene.Shop, Scene.Missions, Scene.Options, Scene.Graphics, Scene.Online, Scene.Tune])
        {
            p.App.Open(scene.ToString());
            p.Frames(2);
            Fits(p);
        }
    }, Friend);

    [Theory, MemberData(nameof(Sizes))]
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

    [Theory, MemberData(nameof(Sizes))]
    public void TheRoomFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Online");
        p.Frames(2);
        p.Tap("Criar sala");
        p.Frames(5);
        Fits(p);
    }, Friend);

    [Theory, MemberData(nameof(OneOfEach))]
    public void CardsFitAndCanBeChosen(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p, idle: true);
        int chosen = 0;
        for (int second = 0; second < 240 && chosen < 6 && p.Seen.Scene == Scene.Play; second++)
        {
            p.App.FastForward(1, stopAtDecision: true);
            p.Frames();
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

    [Theory, MemberData(nameof(OneOfEach))]
    public void AFingerAnywhereMovesTheHero(int width, int height) => window.Play(width, height, p =>
    {
        StartRun(p);
        Vector2 from = p.App.Hero!.Value, at = new(p.View.Width * 0.3f, p.View.Height * 0.6f);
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
    public void TheSceneScaleCanBeChosen(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Open("Graphics");
        p.Frames(2);
        var seen = new HashSet<string>();
        for (int i = 0; i < 5; i++)
        {
            Fits(p);
            string label = p.Seen.Touch.Single(t => t.Label.StartsWith("Resolução 3D", StringComparison.Ordinal)).Label;
            Assert.True(seen.Add(label), $"{label} twice");
            p.Tap("Resolução 3D");
        }
        Assert.Contains("Resolução 3D: 100%", seen);
        Assert.Contains("Resolução 3D: 25%", seen);
        Assert.Contains(seen, s => s.Contains("auto"));
    });

    [Theory, MemberData(nameof(OneOfEach))]
    public void EveryQualityDraws(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        p.App.Open("Graphics");
        p.Frames(2);
        var seen = new List<string>();
        for (int i = 0; i < 6; i++)
        {
            p.Tap("Qualidade");
            Fits(p);
            seen.Add(p.Seen.Touch[0].Label);
            ButtonsShow(p);
        }
        Assert.Equal(["Baixa", "Média", "Alta", "Ultra", "Máxima"], seen.Take(5).Select(s => s["Qualidade: ".Length..]));
        Assert.StartsWith("Qualidade: auto", seen[5]);
        // Each part can be changed alone, and choosing a quality brings them all back.
        p.Tap("Qualidade");
        foreach (string part in (string[])["Sombras", "Luzes", "Brilho", "Contorno", "Partículas", "Enfeites"])
        {
            string before = p.Seen.Touch.Single(t => t.Label.StartsWith(part, StringComparison.Ordinal)).Label;
            p.Tap(part);
            Fits(p);
            Assert.DoesNotContain(before, p.Seen.Touch.Select(t => t.Label));
        }
        p.Tap("Voltar");
        Assert.Equal(Scene.Options, p.Seen.Scene);
    });

    /// <summary>The 3D scene really draws, at every scale and both ways up.</summary>
    [Theory, MemberData(nameof(OneOfEach))]
    public void TheSceneDraws(int width, int height) => window.Play(width, height, p =>
    {
        p.App.Probe = new ScreenProbe { FlatOnly = false };
        StartRun(p);
        for (int i = 0; i < 3; i++)
        {
            p.Turn(height, width);
            ButtonsShow(p);
            p.Turn(width, height);
            ButtonsShow(p);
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
    private static void StartRun(Player p, bool idle = false)
    {
        p.Frames(2);
        foreach (string button in (string[])["Jogar", "Mapa", idle ? "Idle" : "Manual", "Jogar"]) p.Tap(button);
        p.Frames(2);
        Assert.Equal(Scene.Play, p.Seen.Scene);
    }

    /// <summary>Nothing outside the screen, no two buttons on the same place, no words wider than their button or over other words.</summary>
    private static void Fits(Player p)
    {
        var wrong = new List<string>();
        var screen = new Rectangle(0, 0, p.View.Width, p.View.Height);
        var touch = p.Seen.Touch;
        Assert.NotEmpty(touch);
        for (int i = 0; i < touch.Count; i++)
        {
            (Rectangle a, string label) = touch[i];
            if (!Inside(a, screen)) wrong.Add($"\"{label}\" {a} leaves the screen");
            if (GameFont.Width(label) > a.Width - 2) wrong.Add($"\"{label}\" is wider than its button {a}");
            for (int j = 0; j < i; j++)
                if (Raylib.CheckCollisionRecs(a, touch[j].Area)) wrong.Add($"\"{label}\" {a} covers \"{touch[j].Label}\" {touch[j].Area}");
        }
        var words = p.Seen.Text.Where(t => t.Text.Trim() != "").Select(t => (t.Text, Area: new Rectangle(t.At.X, t.At.Y + 1, GameFont.Width(t.Text), 8))).ToList();
        for (int i = 0; i < words.Count; i++)
        {
            if (!Inside(words[i].Area, screen)) wrong.Add($"text \"{words[i].Text}\" {words[i].Area} leaves the screen");
            for (int j = 0; j < i; j++)
                if (Raylib.CheckCollisionRecs(words[i].Area, words[j].Area)) wrong.Add($"text \"{words[i].Text}\" covers \"{words[j].Text}\"");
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
