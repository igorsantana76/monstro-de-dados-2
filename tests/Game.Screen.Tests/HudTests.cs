using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Game.Engine;
using Raylib_cs;
using Xunit;

namespace Game.Screen.Tests;

/// <summary>The compact HUD: player life and chips at the top-left, the strongest boss in one bar and the others in small ones.</summary>
[Collection("window")]
public sealed class HudTests(GameWindow window)
{
    private static bool IsBossIcon(string name) =>
        name.StartsWith("body_", StringComparison.Ordinal) || name.StartsWith("portrait_", StringComparison.Ordinal);

    private static float Wide((string Text, System.Numerics.Vector2 At, float Times) t) => GameFont.Width(t.Text) * t.Times;

    /// <summary>The whole window of a phone upright and on its side, of a tablet, of a computer and of a very wide one.</summary>
    public static TheoryData<int, int> BarSizes => new() { { 720, 1280 }, { 720, 1600 }, { 1334, 750 }, { 2340, 1080 }, { 1024, 768 }, { 1920, 1080 } };

    private static Rectangle[] Faces(Player p) => [.. p.Seen.Icons.Where(i => IsBossIcon(i.Name)).Select(i => i.Area)];

    private static void BarsAreRight(Player p, int alive)
    {
        int shown = Math.Min(alive, 4);
        Rectangle all = Assert.Single(p.Seen.Boxes);
        Rectangle[] faces = Faces(p);
        Assert.Equal(shown, faces.Length);
        // The first bar of the list is the health of the hero.
        var bars = p.Seen.Bars.Skip(1).ToArray();
        Assert.Equal(shown, bars.Length);
        Assert.All(bars.Skip(1), b => Assert.True(b.Area.Width < bars[0].Area.Width && b.Area.Height < bars[0].Area.Height));
        Assert.True(bars.Skip(1).Select(b => b.Area.Y).Distinct().Count() <= 1);
        foreach (Rectangle part in faces.Concat(bars.Select(b => b.Area)))
            Assert.True(part.X >= all.X && part.Y >= all.Y && part.X + part.Width <= all.X + all.Width && part.Y + part.Height <= all.Y + all.Height, $"{part} is out of {all}");
        // Only the strongest is written, with a percentage and never the number of the life.
        var share = Assert.Single(p.Seen.Text, t => t.Text.EndsWith('%'));
        Assert.Equal("72%", share.Text);
        Assert.True(Raylib.CheckCollisionPointRec(share.At, bars[0].Area));
        Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("kk/", StringComparison.Ordinal));
        // Small, as asked for: about a twentieth of a wide screen, and the space beside the small bars is free.
        if (p.View.Wide) Assert.InRange((faces.Sum(f => f.Width * f.Height) + bars.Sum(b => b.Area.Width * b.Area.Height)) / (p.View.Width * p.View.Height), 0, 0.055f);
        foreach ((Rectangle area, string label) in p.Seen.Touch) Assert.False(Raylib.CheckCollisionRecs(area, all), $"\"{label}\" {area} is under the bars {all}");
        ScreenTests.Fits(p);
    }

    [Theory, MemberData(nameof(BarSizes))]
    [Trait("Group", "run")]
    public void Boss_lives_have_one_main_bar_and_small_ones_and_leave_when_beaten(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        Rectangle first = default;
        for (int n = 1; n <= 6; n++)
        {
            p.App.HudDemo(n);
            p.Frames(2);
            BarsAreRight(p, n);
            Rectangle main = p.Seen.Bars[1].Area;
            if (n == 1) first = main;
            Assert.Equal(first, main); // it does not move when others come
            Assert.True(main.Y < p.View.Height * 0.35f, "at the top by default");
        }
        p.App.HudDemo(4);
        p.Frames(2);
        Simulation sim = p.App.Run!;
        Entity victim = default;
        float weakest = float.MaxValue;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
                if (enemies[i].Miniboss && enemies[i].MaxHp < weakest) (victim, weakest) = (chunk.Entity(i), enemies[i].MaxHp);
        }
        sim.World.Destroy(victim);
        p.Frames(2);
        BarsAreRight(p, 3);
    });

    /// <summary>At the bottom they stay clear of the thumbs, or of the small icons of the powers when nobody touches the screen.</summary>
    [Theory, MemberData(nameof(BarSizes))]
    [Trait("Group", "run")]
    public void Boss_lives_at_the_bottom_leave_the_controls_free(int width, int height) => window.Play(width, height, p =>
    {
        for (int touch = 0; touch < 2; touch++)
        {
            p.Platform.Touch = touch == 1;
            p.App.Open("Controls");
            p.Frames(2);
            bool wide = p.View.Wide || touch == 0;
            if (touch == 1) p.Tap(wide ? "Horizontal" : "Vertical");
            Fit(p, touch == 1);
            Core.Profile saved = Core.Profile.Parse(p.Save.Text);
            Assert.True((wide ? saved.Sideways : saved.Upright).BossBarsLow);
            p.App.AutoStart(0, autopilot: false);
            p.Frames(2);
            for (int n = 1; n <= 4; n++)
            {
                p.App.HudDemo(n);
                p.Frames(2);
                BarsAreRight(p, n);
                Rectangle all = p.Seen.Boxes[0];
                Assert.True(all.Y > p.View.Height * 0.55f, $"{all} is at the bottom");
                foreach (var power in p.Seen.Icons.Where(i => i.Name == "roll" || i.Name.StartsWith("ult_", StringComparison.Ordinal)))
                    Assert.False(Raylib.CheckCollisionRecs(power.Area, all), $"{power} is under the bars {all}");
                if (p.Seen.Gamepad is { } pad)
                    foreach (var at in new[] { pad.Roll, pad.Ult }) Assert.False(Raylib.CheckCollisionCircleRec(at, pad.ButtonRadius, all));
            }
        }

        static void Fit(Player p, bool touch)
        {
            p.Frames(2);
            ScreenTests.Fits(p);
            if (p.Seen.Touch.Any(t => t.Label == "Vida dos chefes: em cima")) p.Tap("Vida dos chefes: em cima"); // a computer has the choices of a phone on its side
            p.Frames(2);
            Assert.Contains(p.Seen.Touch, t => t.Label == "Vida dos chefes: embaixo");
        }
    });

    [Theory, InlineData(720, 1280), InlineData(1334, 750)]
    [Trait("Group", "run")]
    public void Player_life_level_and_money_fit_in_one_top_line(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        p.App.HudDemo(3);
        p.Frames(2);
        var player = Assert.Single(p.Seen.Text, t => t.Text == "900,1k");
        Assert.InRange(Wide(player), PixelFont.Width(player.Text) - 1, PixelFont.Width(player.Text));
        Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("Zip", StringComparison.Ordinal));
        Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("900,1k /", StringComparison.Ordinal));
        var top = p.Seen.Text.Where(t => t.Text is "900,1k" or "Nv1" or "¢0").ToArray();
        Assert.Equal(3, top.Length);
        float Center((string Text, System.Numerics.Vector2 At, float Times) t) =>
            t.At.Y + (t.Text == "900,1k" ? PixelFont.Height / 2f : 2 + GameFont.SmallPixelHeight / 2f);
        Assert.InRange(top.Max(Center) - top.Min(Center), 0f, 0.01f);
        foreach (var chip in top.Where(t => t.Text != "900,1k"))
            Assert.InRange(Wide(chip), 6, 20);
        var clock = Assert.Single(p.Seen.Text, t => t.Text.Contains(':') && t.Text.All(c => char.IsDigit(c) || c == ':'));
        Assert.InRange(Wide(clock), PixelFont.Width(clock.Text) - 1, PixelFont.Width(clock.Text));
        Assert.True(clock.At.X > p.View.Width * 0.45f, "the clock sits on the right, next to the gear");
        Assert.Contains(p.Seen.Text, t => t.Text == "72%");
        ScreenTests.Fits(p);
    });

    [Theory, InlineData(720, 1280), InlineData(1334, 750)]
    [Trait("Group", "run")]
    public void Player_shield_is_a_blue_extension_of_the_life_bar(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        Simulation sim = p.App.Run!;
        sim.Bonus.Add("shield", 90);
        sim.RecomputeStats();
        sim.Player.Shield = sim.Stats["shield"];
        p.Frames(2);
        var bar = Assert.Single(p.Seen.Bars);
        Assert.Equal(9, bar.Area.Height);
        float total = sim.MaxHp + sim.Stats["shield"];
        Assert.InRange(bar.Fill, sim.Player.Hp / total - 0.001f, sim.Player.Hp / total + 0.001f);
        Assert.InRange(bar.ExtraFill, sim.Player.Shield / total - 0.001f, sim.Player.Shield / total + 0.001f);
        Assert.True(bar.ExtraColor.B > 220 && bar.ExtraColor.B > bar.ExtraColor.R, "the shield part is blue");
        ScreenTests.Fits(p);
        sim.Player.ShieldDelay = 15;
        sim.Player.Shield = 0;
        p.Frames(2);
        bar = Assert.Single(p.Seen.Bars);
        Assert.Equal(0, bar.ExtraFill);
        ScreenTests.Fits(p);
    });
}
