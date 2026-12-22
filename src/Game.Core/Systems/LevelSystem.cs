namespace Game.Core.Systems;

public static class LevelSystem
{
    public static int XpFor(Balance balance, int level) => balance.XpBase + balance.XpStep * (level - 1);

    public static int Gain(Simulation sim, int xp)
    {
        float amount = xp * (1 + sim.Stats["xp"]);
        int whole = (int)amount;
        return whole + (sim.Rng.NextFloat() < amount - whole ? 1 : 0);
    }

    public static void Run(Simulation sim)
    {
        PlayerState p = sim.Player;
        while (p.Xp >= XpFor(sim.Balance, p.Level))
        {
            p.Xp -= XpFor(sim.Balance, p.Level);
            p.Level++;
            sim.PendingLevels++;
            sim.RecomputeStats();
        }
        // The ult unlocks and grows with the run's level.
        int rank = 0;
        foreach (int at in sim.Balance.UltLevels) if (p.Level >= at) rank++;
        if (rank > p.UltRank)
        {
            sim.Messages.Add(p.UltRank == 0 ? "ultReady" : "ultUp");
            p.UltRank = rank;
            p.UltCooldown = 0;
        }
        if (sim.Decision is not null) return;
        if (sim.ArenaReward)
        {
            sim.ArenaReward = false;
            sim.Messages.Add("cleared");
            Offers.FreeModule(sim);
            return;
        }
        // Evolution comes before the ordinary cards of the same level.
        if (p.Stage < 2 && p.Level >= sim.Balance.EvolutionLevels[p.Stage]) sim.Decision = Offers.Evolution(sim);
        else if (sim.PendingLevels > 0)
        {
            sim.PendingLevels--;
            sim.Decision = Offers.LevelUp(sim);
        }
    }
}
