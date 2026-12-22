using System.Numerics;
using Arch.Buffer;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>
/// Phase 0 test bed: one player and 500 motes that keep dying and respawning, so the
/// published web build exercises the parts of Arch that trimming or AOT could break.
/// </summary>
public sealed class Simulation : IDisposable
{
    public const float StepSeconds = 1f / 60f;
    public const int MoteCount = 500;

    private readonly CommandBuffer _commands = new();
    private readonly Rng _rng;

    public World World { get; } = World.Create();
    public Entity Player { get; }

    /// <summary>Playfield size in virtual pixels.</summary>
    public Vector2 Bounds { get; private set; }

    public long StepCount { get; private set; }

    public Simulation(ulong seed, Vector2 bounds)
    {
        _rng = new Rng(seed);
        Bounds = bounds;
        Player = World.Create(
            new Position { Value = bounds / 2 },
            new PreviousPosition { Value = bounds / 2 },
            new Velocity(),
            new Player());
        for (int i = 0; i < MoteCount; i++) MoteSpawnSystem.SpawnOne(World, _rng, Bounds);
    }

    /// <summary>The window changed shape; entities are pulled back inside on the next step.</summary>
    public void Resize(Vector2 bounds) => Bounds = bounds;

    // System order is declared here and nowhere else.
    public void Step(in InputSnapshot input)
    {
        PlayerControlSystem.Run(World, Player, input);
        MovementSystem.Run(World, Bounds);
        LifetimeSystem.Run(World, _commands);
        _commands.Playback(World);
        MoteSpawnSystem.Run(World, _rng, Bounds);
        StepCount++;
    }

    public void Dispose()
    {
        _commands.Dispose();
        World.Destroy(World);
    }
}
