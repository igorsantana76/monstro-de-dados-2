using System.Numerics;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: a small delay, as in Dota, when the hero turns or changes direction, so that the body has weight.</summary>
public class TurnWeightTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    /// <summary>Walks to the right until the body faces it, on the clear ground where a run starts.</summary>
    private static Simulation Walking(Content content, int monster = 0)
    {
        var sim = new Simulation(content, content.Monsters[monster], 5) { Immortal = true };
        for (int i = 0; i < 40; i++)
        {
            sim.Player.Position = sim.Map.Start;
            PlayerSystem.Walk(sim, sim.Player, new InputSnapshot(Vector2.UnitX, false));
        }
        return sim;
    }

    private static float Speed(Simulation sim) => Vector2.Distance(sim.Player.Position, sim.Player.Previous) / Simulation.StepSeconds;

    /// <summary>Seconds of walking lost by turning <paramref name="degrees"/> from a full walk.</summary>
    private static float Lost(Content content, float degrees, int monster = 0)
    {
        using Simulation sim = Walking(content, monster);
        float full = Speed(sim), a = degrees * MathF.PI / 180, lost = 0;
        for (int i = 0; i < 30; i++)
        {
            PlayerSystem.Walk(sim, sim.Player, new InputSnapshot(new Vector2(MathF.Cos(a), MathF.Sin(a)), false));
            lost += (1 - Speed(sim) / full) * Simulation.StepSeconds;
        }
        Assert.Equal(full, Speed(sim), 0.1f);
        return lost;
    }

    public static float LongestDelay(Content content) => Lost(content, 179);

    [Fact]
    public void Every_hero_feels_a_sharp_turn_but_only_a_little()
    {
        for (int m = 0; m < Data.Monsters.Length; m++)
        {
            Assert.InRange(Lost(Data, 179, m), 0.1f, 0.25f);
            Assert.InRange(Lost(Data, 90, m), 0.03f, 0.15f);
        }
    }

    [Fact]
    public void A_gentle_curve_costs_nothing()
    {
        Assert.Equal(0, Lost(Data, 20), 0.005f);
        using Simulation sim = Walking(Data);
        float full = Speed(sim);
        // A whole circle in two seconds.
        for (int i = 0; i < 120; i++)
        {
            float a = i * MathF.Tau / 120;
            PlayerSystem.Walk(sim, sim.Player, new InputSnapshot(new Vector2(MathF.Cos(a), MathF.Sin(a)), false));
            Assert.Equal(full, Speed(sim), 0.1f);
        }
    }

    [Fact]
    public void A_roll_never_waits_for_the_body()
    {
        using Simulation sim = Walking(Data);
        Vector2 from = sim.Player.Position;
        PlayerSystem.Walk(sim, sim.Player, new InputSnapshot(-Vector2.UnitX, Roll: true));
        Assert.True(sim.Player.RollTime > 0);
        Assert.Equal(from.X - Data.Balance.RollDistance, sim.Player.RollTo.X, 0.5f);
        Assert.Equal(0, Angles.Difference(-MathF.PI / 2, sim.Player.Yaw), 0.001f);
        Assert.True(sim.Player.Position.X < from.X);
    }

    [Fact]
    public void The_weight_can_be_taken_away_in_the_settings()
    {
        var store = new ContentStore(file => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), file)));
        Content light = store.Set("balance.json", "turnPace", "1");
        Assert.Equal(0, Lost(light, 179), 0.005f);
    }
}
