using Arch.Core;
using Game.Core;
using Game.Core.Systems;
using Game.Engine;
using Raylib_cs;
using Xunit;

namespace Game.Screen.Tests;

/// <summary>The compact HUD: player life and chips at the top-left, bosses in the center in one or two rows, vanishing when beaten.</summary>
[Collection("window")]
public sealed class HudTests(GameWindow window)
{
    private static bool IsBossIcon(string name) =>
        name.StartsWith("body_", StringComparison.Ordinal) || name.StartsWith("portrait_", StringComparison.Ordinal);

    [Theory]
    [InlineData(720, 1280)]
    [InlineData(1334, 750)]
    [Trait("Group", "run")]
    public void Boss_lives_keep_the_same_box_and_leave_when_beaten(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        int side = p.View.Wide ? 52 : 1;
        float? blockHeight = null, blockTop = null;
        // One boss fills the whole box; two or three share it in one line; four to six use two lines.
        // One line uses the tall portrait faces; two lines use the square faces. Every card has the same icon
        // column and margins, the bar spans the inner width with the number inside it, and the block never changes size.
        for (int n = 1; n <= 6; n++)
        {
            p.App.HudDemo(n);
            p.Frames(2);
            (string Name, Rectangle Area)[] all = [.. p.Seen.Icons.Where(i => IsBossIcon(i.Name)).Select(i => (i.Name, i.Area))];
            Assert.Equal(n, all.Length);
            Assert.All(all, icon => Assert.Equal(n <= 3 ? 20 : 14, icon.Area.Width));
            if (n <= 3) Assert.All(all, icon => { Assert.StartsWith("portrait_", icon.Name); Assert.Equal(32, icon.Area.Height); });
            else Assert.All(all, icon => { Assert.StartsWith("body_", icon.Name); Assert.Equal(14, icon.Area.Height); });
            Rectangle[] icons = [.. all.Select(i => i.Area)];
            Rectangle[] boxes = [.. p.Seen.Boxes];
            Assert.Equal(n, boxes.Length);
            float left = boxes.Min(b => b.X), right = boxes.Max(b => b.X + b.Width);
            float top = boxes.Min(b => b.Y), bottom = boxes.Max(b => b.Y + b.Height);
            Assert.Equal(side, left);
            Assert.Equal(p.View.Width - side, right);
            blockHeight ??= bottom - top;
            blockTop ??= top;
            Assert.InRange(bottom - top, blockHeight.Value - 0.01f, blockHeight.Value + 0.01f);
            Assert.InRange(top, blockTop.Value - 0.01f, blockTop.Value + 0.01f);
            int gap = p.View.Wide ? 3 : 2, cols = n <= 3 ? n : 3;
            int rowH = n <= 3 ? (int)blockHeight.Value : ((int)blockHeight.Value - 2) / 2;
            Rectangle[][] rows = [.. boxes.GroupBy(b => b.Y).OrderBy(g => g.Key).Select(g => g.ToArray())];
            Assert.Equal(n <= 3 ? 1 : 2, rows.Length);
            Assert.Equal(n <= 3 ? n : n - 3, rows[0].Length);
            if (n > 3) Assert.Equal(3, rows[1].Length);
            for (int r = 0; r < rows.Length; r++)
            {
                Assert.All(rows[r], b => Assert.Equal(rowH, (int)b.Height));
                Assert.Equal(side, rows[r].Min(b => b.X));
                Assert.Equal(p.View.Width - side, rows[r].Max(b => b.X + b.Width));
                Assert.Equal(right - left, rows[r].Sum(b => b.Width) + gap * (rows[r].Length - 1));
                if (r > 0) Assert.Equal(rows[r - 1][0].Y + rowH + 2, rows[r][0].Y);
            }
            // Every face sits two pixels from its card's left and top content margin.
            foreach ((string _, Rectangle icon) in all)
            {
                Rectangle box = Assert.Single(boxes, b => icon.X >= b.X && icon.X + icon.Width <= b.X + b.Width && icon.Y >= b.Y && icon.Y + icon.Height <= b.Y + b.Height);
                Assert.Equal(box.X + 2, icon.X);
                Assert.Equal(box.Y + (n <= 3 ? 6 : 2), icon.Y);
            }
            // The bars span the inner width, are nine pixels high, and hold the pixel-font number inside.
            var bars = p.Seen.Bars.Skip(1).ToArray();
            Assert.Equal(n, bars.Length);
            var values = p.Seen.Text.Where(t => t.Text.Contains('/') && !t.Text.Contains(' ')).ToArray();
            Assert.Equal(n, values.Length);
            Assert.All(values, t => Assert.InRange(MathF.Abs(GameFont.Width(t.Text) * t.Times - PixelFont.Width(t.Text)), 0f, 0.01f));
            foreach (Rectangle box in boxes)
            {
                var bar = Assert.Single(bars, b => b.Area.X == box.X + 2 && b.Area.Width == box.Width - 4 && b.Area.Y > box.Y && b.Area.Y + b.Area.Height < box.Y + box.Height);
                Assert.Equal(9, bar.Area.Height);
                var text = Assert.Single(values, t => t.At.X >= bar.Area.X + 1 && t.At.X + PixelFont.Width(t.Text) <= bar.Area.X + bar.Area.Width - 1 && t.At.Y >= bar.Area.Y + 1 && t.At.Y + PixelFont.Height <= bar.Area.Y + bar.Area.Height - 1);
                Assert.Equal(bar.Area.Y + 2, text.At.Y);
                Assert.Equal(bar.Area.X + bar.Area.Width - 2, text.At.X + PixelFont.Width(text.Text), 2);
            }
            for (int r = 0; r < rows.Length; r++)
            {
                var rowValues = values.Where(t => boxes.Any(b => b.Y == rows[r][0].Y && t.At.X >= b.X && t.At.X <= b.X + b.Width && t.At.Y >= b.Y && t.At.Y < b.Y + b.Height)).ToArray();
                Assert.Equal(rows[r].Length, rowValues.Length);
                Assert.Equal(p.View.Width - side - 4, rowValues.Max(t => t.At.X + PixelFont.Width(t.Text)), 2);
            }
            ScreenTests.Fits(p);
        }

        p.App.HudDemo(4);
        p.Frames(2);
        Rectangle[] four = [.. p.Seen.Icons.Where(i => IsBossIcon(i.Name)).Select(i => i.Area)];
        Assert.Equal(4, four.Length);
        // Four always takes two rows: the strongest alone above the other three.
        Assert.Equal(2, four.Select(f => f.Y).Distinct().Count());
        Assert.Equal(1, four.Count(f => f.Y == four.Min(a => a.Y)));
        ScreenTests.Fits(p);
        Simulation sim = p.App.Run!;
        Entity victim = default;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count && victim == Entity.Null; i++)
                if (enemies[i].Miniboss) victim = chunk.Entity(i);
        }
        Assert.NotEqual(Entity.Null, victim);
        sim.World.Destroy(victim);
        // the destroyed boss is out of the grid on the next step
        p.Frames(2);
        Assert.Equal(3, p.Seen.Icons.Count(i => IsBossIcon(i.Name)));
        Assert.Single(p.Seen.Icons.Where(i => IsBossIcon(i.Name)).Select(i => i.Area.Y).Distinct());
        Assert.All(p.Seen.Icons.Where(i => IsBossIcon(i.Name)), i => Assert.StartsWith("portrait_", i.Name));
        ScreenTests.Fits(p);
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
        Assert.InRange(MathF.Abs(GameFont.Width(player.Text) * player.Times - PixelFont.Width(player.Text)), 0f, 0.01f);
        Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("Zip", StringComparison.Ordinal));
        Assert.DoesNotContain(p.Seen.Text, t => t.Text.Contains("900,1k /", StringComparison.Ordinal));
        var top = p.Seen.Text.Where(t => t.Text is "900,1k" or "Nv1" or "¢0").ToArray();
        Assert.Equal(3, top.Length);
        Assert.InRange(top.Max(t => t.At.Y) - top.Min(t => t.At.Y), 0f, 1.01f);
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("1,8kk/2,5kk", StringComparison.Ordinal));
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
