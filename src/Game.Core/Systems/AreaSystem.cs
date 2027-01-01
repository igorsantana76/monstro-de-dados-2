using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Counts down the ground marked by a boss, and strikes whoever is still on it.</summary>
public static class AreaSystem
{
    /// <summary>How long a struck area stays on show.</summary>
    public const float ShownSeconds = 0.22f;

    public static void Run(Simulation sim)
    {
        // A frozen boss holds its blow.
        if (sim.FreezeAll > 0) return;
        for (int i = sim.Areas.Count - 1; i >= 0; i--)
        {
            Area area = sim.Areas[i];
            area.Life -= Simulation.StepSeconds;
            if (!area.Struck)
            {
                // The swarm that runs from a coming boss forgets its blows.
                if (EntranceSystem.Waiting(sim)) { sim.Areas.RemoveAt(i); continue; }
                // The blow falls with whoever was preparing it.
                if (!sim.World.IsAlive(area.Boss)) { sim.Areas.RemoveAt(i); continue; }
                if (area.Life <= 0)
                {
                    if (area.Damage <= 0) { sim.Areas.RemoveAt(i); continue; }
                    area.Struck = true;
                    area.Life = ShownSeconds;
                    foreach (PlayerState p in sim.Players)
                    {
                        sim.Use(p.Index);
                        if (area.Covers(p.Position)) DamageSystem.HurtPlayer(sim, area.Damage, boss: true, source: area.Boss);
                    }
                }
            }
            else if (area.Life <= 0) { sim.Areas.RemoveAt(i); continue; }
            sim.Areas[i] = area;
        }
    }

    /// <summary>Whether the floor is already marked by a boss. Two bosses never mark it at once, so there is always a way out.</summary>
    public static bool Busy(Simulation sim)
    {
        foreach (Area area in sim.Areas) if (!area.Struck) return true;
        foreach (Zone strike in sim.Strikes) if (!strike.Weather) return true;
        return false;
    }
}
