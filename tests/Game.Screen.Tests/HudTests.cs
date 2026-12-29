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
    [Theory]
    [InlineData(720, 1280)]
    [InlineData(1334, 750)]
    [Trait("Group", "run")]
    public void Boss_lives_adapt_to_the_amount_and_leave_when_beaten(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        p.App.HudDemo(6);
        p.Frames(2);
        Assert.Equal(6, p.Seen.Icons.Count(i => i.Name.StartsWith("body_", StringComparison.Ordinal)));
        Assert.Equal(2, p.Seen.Icons.Where(i => i.Name.StartsWith("body_", StringComparison.Ordinal)).Select(i => i.Area.Y).Distinct().Count());
        ScreenTests.Fits(p);
        p.App.HudDemo(4);
        p.Frames(2);
        Rectangle[] four = [.. p.Seen.Icons.Where(i => i.Name.StartsWith("body_", StringComparison.Ordinal)).Select(i => i.Area)];
        Assert.Equal(4, four.Length);
        // On the wide window 4 fit in one line; on the tall one the strongest is alone above three.
        if (p.View.Wide)
        {
            Assert.Single(four.Select(f => f.Y).Distinct());
        }
        else
        {
            Assert.Equal(2, four.Select(f => f.Y).Distinct().Count());
            Assert.Equal(1, four.Count(f => f.Y == four.Min(a => a.Y)));
        }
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
        Assert.Equal(3, p.Seen.Icons.Count(i => i.Name.StartsWith("body_", StringComparison.Ordinal)));
        Assert.Single(p.Seen.Icons.Where(i => i.Name.StartsWith("body_", StringComparison.Ordinal)).Select(i => i.Area.Y).Distinct());
        ScreenTests.Fits(p);
        p.App.HudDemo(1);
        p.Frames(2);
        Rectangle only = Assert.Single(p.Seen.Icons, i => i.Name.StartsWith("body_", StringComparison.Ordinal)).Area;
        float chip = p.View.Wide ? 190 : 104;
        Assert.InRange(only.X, (p.View.Width - chip) / 2f + 1, (p.View.Width - chip) / 2f + 3);
        ScreenTests.Fits(p);
    });

    [Theory, InlineData(720, 1280), InlineData(1334, 750)]
    [Trait("Group", "run")]
    public void Player_life_uses_short_numbers_and_keeps_the_hud_inside_boxes(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.Frames(2);
        p.App.HudDemo(3);
        p.Frames(2);
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("900,1k / 1,5kk", StringComparison.Ordinal));
        Assert.Contains(p.Seen.Text, t => t.Text.Contains("1,8kk/2,5kk", StringComparison.Ordinal));
        ScreenTests.Fits(p);
    });
}
