using System.Numerics;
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
                sim.Grid.Add(chunk.Entity(i), BodyOf(sim, enemies[i], positions[i].Value));
            }
        }
        sim.Grid.FinishBuild();
    }

    /// <summary>What can be hit, and hurts to touch, of an enemy: the boxes bosses.json gives the big ones, or a circle.</summary>
    public static Body BodyOf(Simulation sim, in Enemy e, Vector2 at)
    {
        EnemyDef def = sim.Content.Enemies[e.Type];
        return def.IsBig && sim.Content.BossOf(def) is { } boss ? new Body(at, e.Radius, boss.Body, e.Scale > 0 ? e.Scale : 1, e.Yaw) : new Body(at, e.Radius);
    }
}
