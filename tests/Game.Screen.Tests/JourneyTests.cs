using Game.Core;
using Game.Engine;
using Xunit;

namespace Game.Screen.Tests;

/// <summary>What the player sees after the boss: the survival, the way out, and the way to the next map.</summary>
[Collection("window")]
public sealed class JourneyTests(GameWindow window)
{
    public static TheoryData<int, int> Sizes => ScreenTests.Sizes();

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheSurvivalFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true);
        p.App.WinMap(0.1f);
        for (int i = 0; i < 3; i++)
        {
            p.Frames(5);
            ScreenTests.Fits(p);
            Assert.DoesNotContain(p.Seen.Text, t => t.Text.StartsWith("Sobrevivência", StringComparison.Ordinal));
            p.App.FastForward(3);
        }
        Assert.Contains("cabos:1", p.App.Saved.Cleared); // kept while the run goes on
        // The way out: win, or go on.
        Simulation sim = p.App.Run!;
        sim.Idle = false;
        p.App.Visit("Portal");
        sim.Player.Position = sim.Map.Structures.Single(s => s.Kind == StructureKind.Portal).Position;
        p.App.FastForward(5, stopAtDecision: true);
        p.Frames(60);
        Assert.True(p.App.CardsShown);
        ScreenTests.Fits(p);
        sim.Choose(Array.FindIndex(sim.Decision!.Cards, c => c.Kind == CardKind.LeaveWin));
        p.Frames(200);
        Assert.NotNull(p.App.Feasting); // the short scene
        ScreenTests.Fits(p);
        p.Tap("Continuar");
        p.Frames(3);
        Assert.Equal(Scene.Result, p.Seen.Scene);
        ScreenTests.Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "MAPA VENCIDO!");
    });

    [Theory, MemberData(nameof(Sizes))]
    [Trait("Group", "run")]
    public void TheWayToTheNextMapFits(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: true, difficulty: 1);
        p.App.WinMap(1);
        p.Frames(3);
        ScreenTests.Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Acrópole Neon em", StringComparison.Ordinal));
        for (int i = 0; i < 900 && p.App.Run!.MapIndex == 0; i++) { p.Frames(); if (p.App.Run.Decision is not null) p.App.Run.Choose(0); }
        Assert.Equal(1, p.App.Run!.MapIndex);
        p.Frames(5);
        ScreenTests.Fits(p);
        Assert.Contains(p.Seen.Text, t => t.Text == "Acrópole Neon");
        Assert.Equal("music_deserto", p.App.MusicWanted);
    });

    /// <summary>Asked for by Igor: a light on the ground leads to the portal by a way that can be walked, hardly seen from afar and clear with the portal close by.</summary>
    [Theory, InlineData(720, 1280, false), InlineData(1280, 720, false), InlineData(720, 1280, true), InlineData(1280, 720, true)]
    [Trait("Group", "run")]
    public void ALightLeadsToThePortal(int width, int height, bool above) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        if (above) p.App.LookFromAbove();
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        System.Numerics.Vector2 portal = sim.Map.Structures.Single(s => s.Kind == StructureKind.Portal).Position;
        p.App.Visit("Portal:420");
        p.Frames(60);
        Assert.NotEmpty(p.App.Trail);
        Assert.InRange(p.App.TrailStrength, 0.1f, 0.5f);
        Assert.All(p.App.Trail, at => Assert.False(sim.Map.Solid(at), $"{at} is inside a wall"));
        Assert.InRange(System.Numerics.Vector2.Distance(p.App.Trail[0], sim.Player.Position), 0, 20);
        p.App.Visit("Portal:60");
        p.App.LookFromBehind(0, 20);
        if (above) p.App.LookFromAbove();
        p.Frames(120);
        Assert.True(p.App.TrailStrength > 0.7f, $"strength {p.App.TrailStrength}");
        Assert.InRange(System.Numerics.Vector2.Distance(p.App.Trail[^1], portal), 0, 1);
    });

    /// <summary>Asked for by Igor: the waves run at one pace over the ground, also while the hero walks and the way is found anew.</summary>
    [Theory, InlineData(720, 1280), InlineData(1280, 720)]
    [Trait("Group", "run")]
    public void TheWavesRunAtOnePace(int width, int height) => window.Play(width, height, p =>
    {
        p.App.AutoStart(0, autopilot: false);
        p.App.LookFromAbove();
        Simulation sim = p.App.Run!;
        sim.Immortal = true;
        p.App.Visit("Portal:420");
        p.Frames(60);
        float worst = 0, off = 0, ran = 0;
        for (int i = 0; i < 240; i++)
        {
            System.Numerics.Vector2 place = p.App.Trail[Math.Min(14, p.App.Trail.Count - 1)], here = sim.Player.Position;
            float before = p.App.WaveAt(place)!.Value;
            // Walks along the light, and from one side to the other.
            System.Numerics.Vector2 way = System.Numerics.Vector2.Normalize(p.App.Trail[Math.Min(8, p.App.Trail.Count - 1)] - here), side = new(-way.Y, way.X);
            here += way * 0.7f + side * (i / 40 % 2 == 0 ? 0.4f : -0.4f);
            if (!sim.Map.Blocked(here, 6)) sim.Player.Position = here;
            p.Frames();
            float moved = p.App.WaveAt(place)!.Value - before;
            moved -= MathF.Round(moved); // only the part of a wave counts
            worst = MathF.Max(worst, MathF.Abs(moved - p.App.WaveStep));
            (off, ran) = (off + moved, ran + p.App.WaveStep);
        }
        Assert.InRange(ran, 240 / 60f * 55 / 95 * 0.9f, 240 / 60f * 55 / 95 * 1.1f);
        Assert.InRange(off / ran, 0.93f, 1.07f);
        Assert.True(worst < 0.04f, $"a jump of {worst} waves");
    });
}
