using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public class SimulationTests
{
    private static readonly Vector2 Bounds = new(180, 320);

    private static List<(Vector2, byte)> Run(ulong seed, int steps)
    {
        using var simulation = new Simulation(seed, Bounds);
        for (int i = 0; i < steps; i++)
            simulation.Step(new InputSnapshot(new Vector2(MathF.Sin(i * 0.1f), MathF.Cos(i * 0.07f))));

        var state = new List<(Vector2, byte)> { (simulation.World.Get<Position>(simulation.Player).Value, 255) };
        simulation.World.Query(new QueryDescription().WithAll<Position, Mote>(),
            (ref Position p, ref Mote m) => state.Add((p.Value, m.Variant)));
        return state;
    }

    [Fact]
    public void Same_seed_and_input_give_the_same_run() => Assert.Equal(Run(7, 2000), Run(7, 2000));

    [Fact]
    public void Different_seeds_give_different_runs() => Assert.NotEqual(Run(7, 100), Run(8, 100));

    [Fact]
    public void Ten_minutes_neither_leak_nor_lose_entities()
    {
        using var simulation = new Simulation(3, Bounds);
        for (int i = 0; i < 60 * 60 * 10; i++) simulation.Step(default);
        Assert.Equal(Simulation.MoteCount + 1, simulation.World.Size);
    }

    [Fact]
    public void Diagonal_input_is_not_faster()
    {
        using var simulation = new Simulation(1, Bounds);
        simulation.Step(new InputSnapshot(Vector2.One));
        float speed = simulation.World.Get<Velocity>(simulation.Player).Value.Length();
        Assert.Equal(PlayerControlSystem.Speed, speed, 0.001f);
    }

    [Fact]
    public void Shrinking_the_playfield_pulls_everything_back_inside()
    {
        using var simulation = new Simulation(1, Bounds);
        simulation.Resize(new Vector2(50, 60));
        simulation.Step(default);
        simulation.World.Query(new QueryDescription().WithAll<Position>(), (ref Position p) =>
        {
            Assert.InRange(p.Value.X, 0, 50);
            Assert.InRange(p.Value.Y, 0, 60);
        });
    }
}
