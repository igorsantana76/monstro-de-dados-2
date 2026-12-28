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
            Assert.Contains(p.Seen.Text, t => t.Text.StartsWith("Sobrevivência", StringComparison.Ordinal));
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
}
