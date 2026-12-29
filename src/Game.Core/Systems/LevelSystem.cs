namespace Game.Core.Systems;

public static class LevelSystem
{
    /// <summary>The first levels ask for more, less so at each one: there are many hordes and chests now.</summary>
    public static int XpFor(Balance balance, int level) => (int)MathF.Round((balance.XpBase + balance.XpStep * (level - 1))
        * (1 + balance.XpEarly * MathF.Max(0, 1 - (level - 1f) / balance.XpEarlyLevels)));

    public static int Gain(Simulation sim, int xp)
    {
        float amount = xp * (1 + sim.TeamStat("xp") / sim.Players.Length);
        int whole = (int)amount;
        return whole + (sim.LootRng.NextFloat() < amount - whole ? 1 : 0);
    }

    public static void Run(Simulation sim)
    {
        foreach (PlayerState p in sim.Players)
        {
            sim.Use(p.Index);
            while (p.Xp >= sim.XpNeeded(p.Level))
            {
                p.Xp -= sim.XpNeeded(p.Level);
                p.Level++;
                p.PendingLevels++;
                sim.RecomputeStats();
            }
            // The ult unlocks and grows with the run's level.
            int rank = 0;
            foreach (int at in sim.Balance.UltLevels) if (p.Level >= at) rank++;
            if (rank > p.UltRank)
            {
                sim.Tell(p.UltRank == 0 ? "ultReady" : "ultUp");
                p.UltRank = rank;
                p.UltCooldown = 0;
            }
        }
        if (sim.AnyDecision) return;
        if (sim.ArenaReward)
        {
            sim.ArenaReward = false;
            sim.Quarantined++;
            sim.Messages.Add("cleared");
            sim.Everyone(Offers.FreeModule);
            return;
        }
        foreach (PlayerState p in sim.Players)
        {
            sim.Use(p.Index);
            // Evolution comes before the ordinary cards of the same level.
            if (p.Stage < 2 && p.Level >= sim.Balance.EvolutionLevels[p.Stage]) p.Decision = Offers.Evolution(sim);
            else if (p.PendingLevels > 0)
            {
                p.PendingLevels--;
                p.Decision = Offers.LevelUp(sim);
            }
        }
    }
}
