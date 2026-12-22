using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class MovementSystem
{
    private static readonly QueryDescription Moving =
        new QueryDescription().WithAll<Position, PreviousPosition, Velocity>();

    /// <summary>Moves everything and bounces it off the edges of the playfield.</summary>
    public static void Run(World world, Vector2 bounds)
    {
        foreach (ref Chunk chunk in world.Query(in Moving))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Velocity> velocities = chunk.GetSpan<Velocity>();
            for (int i = 0; i < chunk.Count; i++)
            {
                previous[i].Value = positions[i].Value;
                Vector2 next = positions[i].Value + velocities[i].Value * Simulation.StepSeconds;
                Vector2 clamped = Vector2.Clamp(next, Vector2.Zero, bounds);
                if (clamped.X != next.X) velocities[i].Value.X *= -1;
                if (clamped.Y != next.Y) velocities[i].Value.Y *= -1;
                positions[i].Value = clamped;
            }
        }
    }
}
