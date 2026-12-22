using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class MoteSpawnSystem
{
    private static readonly QueryDescription Motes = new QueryDescription().WithAll<Mote>();

    /// <summary>Tops the motes back up to the target count.</summary>
    public static void Run(World world, Rng rng, Vector2 bounds)
    {
        int missing = Simulation.MoteCount - world.CountEntities(in Motes);
        for (int i = 0; i < missing; i++) SpawnOne(world, rng, bounds);
    }

    public static void SpawnOne(World world, Rng rng, Vector2 bounds)
    {
        var position = new Vector2(rng.Range(0, bounds.X), rng.Range(0, bounds.Y));
        var velocity = new Vector2(rng.Range(-24f, 24f), rng.Range(-24f, 24f));
        world.Create(
            new Position { Value = position },
            new PreviousPosition { Value = position },
            new Velocity { Value = velocity },
            new Lifetime { Seconds = rng.Range(2f, 12f) },
            new Mote { Variant = (byte)rng.Range(0, 3) });
    }
}
