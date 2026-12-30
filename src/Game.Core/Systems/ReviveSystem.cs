using System.Numerics;

namespace Game.Core.Systems;

/// <summary>Co-op: standing next to a fallen teammate brings them back.</summary>
public static class ReviveSystem
{
    public static void Run(Simulation sim)
    {
        Coop rules = sim.Content.Coop;
        foreach (PlayerState fallen in sim.Players)
        {
            if (!fallen.Downed) continue;
            int helpers = 0;
            foreach (PlayerState p in sim.Players)
                if (!p.Downed && !p.Choosing && p.Hp > 0 && DetMath.Distance(p.Position, fallen.Position) <= rules.ReviveRadius) helpers++;
            fallen.Rescue = helpers > 0 ? fallen.Rescue + helpers * Simulation.StepSeconds : MathF.Max(0, fallen.Rescue - Simulation.StepSeconds);
            if (fallen.Rescue < rules.ReviveSeconds) continue;
            sim.Use(fallen.Index);
            fallen.Downed = false;
            fallen.Rescue = 0;
            fallen.Hp = sim.MaxHp * rules.ReviveHealth;
            fallen.Invulnerable = rules.ReviveSafetySeconds;
            sim.Messages.Add("rescued");
        }
    }
}
