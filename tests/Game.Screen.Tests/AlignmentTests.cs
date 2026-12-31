using System.Numerics;
using Game.Engine;
using Raylib_cs;

namespace Game.Screen.Tests;

/// <summary>Words and signs stand in the exact middle of their buttons: measured on the pixels of the real screen (asked for by Igor).</summary>
[Collection("window")]
public class AlignmentTests(GameWindow window)
{
    private const string Known = """{"version":2,"name":"Ana","setupSeen":9,"gold":5000}""";

    [Theory]
    [InlineData(1920, 1080, true)]
    [InlineData(1280, 720, true)]
    [InlineData(1170, 2532, false)]
    [Trait("Group", "menus")]
    public void WhatIsWrittenIsInTheMiddleOfItsButton(int width, int height, bool compact) => window.Play(width, height, p =>
    {
        p.Platform.Compact = compact;
        Raylib.SetWindowSize(width, height);
        int seen = 0;
        foreach (string scene in (string[])["Options", "Lens", "Missions", "Online", "Local"])
        {
            p.App.Open(scene == "Local" ? "Online" : scene);
            p.Frames(3);
            if (scene == "Local") { p.Tap("Jogar no mesmo aparelho"); p.Frames(5); }
            seen += Check(p, scene, width);
        }
        Assert.True(seen > 12, $"only {seen} buttons were measured");
    }, save: Known, touch: !compact);

    private static int Check(Player p, string scene, int width)
    {
        Image screen = Raylib.LoadImageFromScreen();
        float scale = (float)width / p.View.Width;
        int seen = 0;
        try
        {
            foreach ((Rectangle area, string label) in p.Seen.Touch)
            {
                // Rows of a table have their name at one side. Letters that go above a capital or below the line only count sideways.
                if (label == "" || label.Contains(": ") || !p.Seen.Text.Any(t => t.Text == label)) continue;
                bool sign = label.All(c => !char.IsLetterOrDigit(c)), square = sign || label.All(c => char.IsAsciiLetterUpper(c) && c != 'Q');
                int left = (int)MathF.Round((area.X + 2) * scale), right = (int)MathF.Round((area.X + area.Width - 2) * scale);
                int top = (int)MathF.Round((area.Y + 2) * scale), bottom = (int)MathF.Round((area.Y + area.Height - 2) * scale);
                (int x0, int x1, int y0, int y1) = (int.MaxValue, -1, int.MaxValue, -1);
                for (int y = top; y < bottom; y++)
                    for (int x = left; x < right; x++)
                    {
                        Color c = Raylib.GetImageColor(screen, x, y);
                        if (c.G > 125) (x0, x1, y0, y1) = (Math.Min(x0, x), Math.Max(x1, x), Math.Min(y0, y), Math.Max(y1, y));
                    }
                if (x1 < 0) continue;
                seen++;
                int side = Math.Abs(x0 - left - (right - 1 - x1)), above = Math.Abs(y0 - top - (bottom - 1 - y1));
                // One pixel of the letters at each end, and what cannot be halved.
                Assert.True(side <= 3, $"{scene}: \"{label}\" has {x0 - left} pixels at the left and {right - 1 - x1} at the right");
                if (square) Assert.True(above <= 3, $"{scene}: \"{label}\" has {y0 - top} pixels above and {bottom - 1 - y1} below");
            }
        }
        finally { Raylib.UnloadImage(screen); }
        return seen;
    }

    /// <summary>The Switch: the lights of each controller tell the number of its player.</summary>
    [Fact]
    [Trait("Group", "menus")]
    public void TheLightsOfEachControllerFollowThePlayers() => window.Play(1280, 720, p =>
    {
        p.Platform.Lights = p.Platform.Compact = true;
        void Pads(params (int Id, uint Buttons)[] now)
        {
            p.Platform.Pads.Clear();
            foreach ((int id, uint buttons) in now) p.Platform.Pads.Add(new PadState(id, PadKind.Nintendo, buttons, default, default, Look: id == 0 ? PadLook.Pro : PadLook.JoyCons));
            p.Frames(2);
        }
        p.App.Open("Online"); p.Frames(2);
        p.Tap("Jogar no mesmo aparelho"); p.Frames(3);
        Pads((0, 0), (2, 0));
        Pads((0, 0), (2, 1u << 1)); // the third controller of the console is the first to press: player 1
        Assert.Empty(p.Platform.Swaps);
        Pads((0, 0), (2, 0));
        Assert.Equal([(2, 0)], p.Platform.Swaps);
        // The console takes a moment, in which a controller may be missing.
        Pads((0, 0)); Pads();
        Pads((0, 0), (2, 0));
        p.Frames(30);
        Pads((0, 0), (2, 1u << 1));
        Pads((0, 0), (2, 0));
        p.Frames(30);
        Assert.Equal([(2, 0), (2, 1)], p.Platform.Swaps);
        Pads((0, 0), (1, 0));
        p.Frames(30);
        Assert.Contains(p.Seen.Text, t => t.Text == "Jogador 2");
        Assert.Equal(2, p.Platform.Swaps.Count);
        ScreenTests.Fits(p);
    }, save: Known);
}
