namespace Game.Core.Systems;

/// <summary>What comes after the bosses of the last map of a run: only the strongest enemies of the map, stronger with each minute.</summary>
public static class SurvivalSystem
{
    /// <summary>Whole minutes survived.</summary>
    public static int Minutes(Simulation sim) => sim.Surviving ? (int)(sim.Time / 60) : 0;

    /// <summary>Each step of survival makes them stronger, ever faster: start × (1 + steps / curve)³.</summary>
    private static float Grown(Simulation sim, float start, float curve) =>
        start * MathF.Pow(1 + (int)(sim.Time / sim.Content.Survival.StepSeconds) / curve, 3);

    public static float Hp(Simulation sim) => sim.Surviving ? Grown(sim, sim.Content.Survival.HpStart, sim.Content.Survival.HpCurve) : 1;
    public static float Damage(Simulation sim) => sim.Surviving ? Grown(sim, sim.Content.Survival.DamageStart, sim.Content.Survival.DamageCurve) : 1;
    public static float Speed(Simulation sim) => sim.Surviving ? MathF.Min(sim.Content.Survival.SpeedMax, Grown(sim, sim.Content.Survival.SpeedStart, sim.Content.Survival.SpeedCurve)) : 1;

    public static void Run(Simulation sim)
    {
        if (!sim.Surviving) return;
        Survival rules = sim.Content.Survival;
        int minutes = Minutes(sim);
        // A new minute: a warning, and its minibosses.
        if (minutes > sim.SurvivedMinutes)
        {
            sim.SurvivedMinutes = minutes;
            sim.Messages.Add("survivalUp");
            int count = rules.MinibossMinutes > 0 ? Math.Min(rules.MinibossMax, 1 + (minutes - 1) / rules.MinibossMinutes) : 0;
            count += SpawnSystem.More(sim, count);
            for (int i = 0; i < count; i++) SpawnSystem.SpawnNear(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true);
        }

        float rate = MathF.Min(rules.SpawnMax, rules.SpawnStart + rules.SpawnPerMinute * minutes)
            * sim.Foes.SpawnRate * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
        if (sim.Rng.NextFloat() >= rate * Simulation.StepSeconds
            || sim.World.CountEntities(in GridSystem.Enemies) >= sim.Balance.EnemyCap * sim.PerPlayer(sim.Content.Coop.EnemyCapPerPlayer)) return;
        int total = 0;
        foreach (string id in sim.Area.Enemies) total += Weight(sim, id);
        if (total <= 0) return;
        int roll = sim.Rng.Range(0, total);
        foreach (string id in sim.Area.Enemies)
        {
            if ((roll -= Weight(sim, id)) >= 0) continue;
            float elite = MathF.Min(rules.EliteMax, rules.EliteStart + rules.ElitePerMinute * minutes);
            SpawnSystem.SpawnNear(sim, sim.Content.EnemyIndex(id), elite: sim.Rng.NextFloat() < elite);
            return;
        }
    }

    /// <summary>How often a kind of the map comes: as always, but only the ones with the most life.</summary>
    public static int Weight(Simulation sim, string id)
    {
        EnemyDef def = sim.Content.Enemies[sim.Content.EnemyIndex(id)];
        int stronger = 0;
        foreach (string other in sim.Area.Enemies)
        {
            EnemyDef rival = sim.Content.Enemies[sim.Content.EnemyIndex(other)];
            if (rival.Weight > 0 && rival.Hp > def.Hp) stronger++;
        }
        return stronger < sim.Content.Survival.Kinds ? def.Weight : 0;
    }
}
