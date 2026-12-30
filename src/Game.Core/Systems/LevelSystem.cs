namespace Game.Core.Systems;

public static class LevelSystem
{
    /// <summary>The table in balance.json says what each level asks for; past the cap it repeats the last entry.</summary>
    public static int XpFor(Balance balance, int level) => balance.XpPerLevel[Math.Clamp(level, 1, balance.XpPerLevel.Length) - 1];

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
            while (p.Level < sim.Balance.MaxLevel && p.Xp >= sim.XpNeeded(p.Level))
            {
                p.Xp -= sim.XpNeeded(p.Level);
                p.Level++;
                p.TotalLevel++;
                p.PendingLevels++;
                sim.RecomputeStats();
            }
            if (p.Level >= sim.Balance.MaxLevel) p.Xp = Math.Min(p.Xp, sim.XpNeeded(p.Level));
            // The ult unlocks and grows with the run's level, which keeps counting across maps.
            int rank = 0;
            foreach (int at in sim.Balance.UltLevels) if (p.TotalLevel >= at) rank++;
            if (rank > p.UltRank)
            {
                sim.Tell(p.UltRank == 0 ? "ultReady" : "ultUp");
                p.UltRank = rank;
                p.UltCooldown = 0;
            }
        }
        if (sim.ArenaReward && !sim.SomeoneChoosing)
        {
            sim.ArenaReward = false;
            sim.Quarantined++;
            sim.Messages.Add("cleared");
            sim.Everyone(Offers.FreeModule);
        }
        foreach (PlayerState p in sim.Players)
        {
            if (p.Downed || p.Choosing) continue;
            sim.Use(p.Index);
            // Evolution comes before the ordinary cards of the same level.
            if (p.Stage < 2 && p.TotalLevel >= sim.Balance.EvolutionLevels[p.Stage]) p.Decision = Offers.Evolution(sim);
            else if (p.PendingLevels > 0)
            {
                p.PendingLevels--;
                p.Decision = Offers.LevelUp(sim);
            }
        }
        sim.Use(0);
    }
}
