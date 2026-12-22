using Arch.Buffer;
using Arch.Core;

namespace Game.Core.Systems;

public static class LifetimeSystem
{
    private static readonly QueryDescription Mortal = new QueryDescription().WithAll<Lifetime>();

    /// <summary>Queues expired entities for removal; never destroys while iterating.</summary>
    public static void Run(World world, CommandBuffer commands)
    {
        foreach (ref Chunk chunk in world.Query(in Mortal))
        {
            Span<Lifetime> lifetimes = chunk.GetSpan<Lifetime>();
            for (int i = 0; i < chunk.Count; i++)
            {
                lifetimes[i].Seconds -= Simulation.StepSeconds;
                if (lifetimes[i].Seconds <= 0) commands.Destroy(chunk.Entity(i));
            }
        }
    }
}
