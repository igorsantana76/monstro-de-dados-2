using Arch.Core;

namespace Game.Core.Systems;

public static class GridSystem
{
    public static readonly QueryDescription Enemies = new QueryDescription().WithAll<Position, PreviousPosition, Enemy>();

    public static void Run(Simulation sim)
    {
        sim.Grid.Clear();
        foreach (ref Chunk chunk in sim.World.Query(in Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                // Enemies still rising out of the floor cannot be hit or hurt anyone.
                if (enemies[i].State is EnemySystem.Rising or EnemySystem.Down) continue;
                sim.Grid.Add(chunk.Entity(i), positions[i].Value, enemies[i].Radius);
            }
        }
    }
}
