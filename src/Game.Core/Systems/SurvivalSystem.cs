namespace Game.Core.Systems;

/// <summary>What comes after the bosses of the last map of a run: only the strongest enemies of the map, stronger with each minute.</summary>
public static class SurvivalSystem
{
    /// <summary>Whole minutes survived.</summary>
    public static int Minutes(Simulation sim) => sim.Surviving ? (int)(sim.Time / 60) : 0;

    /// <summary>Each step of survival makes them stronger: start × (1 + steps / curve)³.</summary>
    private static float Grown(Simulation sim, float start, float curve) =>
        start * DetMath.Pow(1 + (int)(sim.Time / sim.Content.Survival.StepSeconds) / curve, 3);

    public static float Hp(Simulation sim) => sim.Surviving ? Grown(sim, sim.Content.Survival.HpStart, sim.Content.Survival.HpCurve) : 1;
    public static float Damage(Simulation sim) => sim.Surviving ? Grown(sim, sim.Content.Survival.DamageStart, sim.Content.Survival.DamageCurve) : 1;

    /// <summary>Whole speed steps of <see cref="Survival.SpeedStepSeconds"/> survived, up to the end of the ramp.</summary>
    private static int SpeedStep(Simulation sim, Survival rules, int steps) =>
        Math.Clamp((int)(sim.Time / rules.SpeedStepSeconds), 0, steps);

    /// <summary>
    /// Seconds from the average spawn ring to a stationary hero. It falls in steps of 15 s, from
    /// <see cref="Survival.SpeedSecondsStart"/> at the start to <see cref="Survival.SpeedSecondsEnd"/> at the end of the ramp.
    /// </summary>
    public static float ArrivalSeconds(Simulation sim)
    {
        Survival rules = sim.Content.Survival;
        int steps = Math.Max(1, (int)DetMath.Round(rules.SpeedRampSeconds / rules.SpeedStepSeconds));
        int step = SpeedStep(sim, rules, steps);
        return rules.SpeedSecondsStart * DetMath.Pow(rules.SpeedSecondsEnd / rules.SpeedSecondsStart, (float)step / steps);
    }

    /// <summary>Pixels per second of every enemy in survival, so that all cross the average spawn ring in <see cref="ArrivalSeconds"/>.</summary>
    public static float Speed(Simulation sim)
    {
        float distance = (sim.Balance.SpawnMinDistance + sim.Balance.SpawnMaxDistance) / 2;
        return distance / ArrivalSeconds(sim);
    }

    public static void Run(Simulation sim)
    {
        if (!sim.Surviving || sim.SpawnsPaused) return;
        Survival rules = sim.Content.Survival;
        int minutes = Minutes(sim);
        // A new minute: a warning, and its minibosses rising out of the floor in sight of the hero.
        if (minutes > sim.SurvivedMinutes)
        {
            sim.SurvivedMinutes = minutes;
            sim.Messages.Add("survivalUp");
            int count = rules.MinibossMinutes > 0 ? Math.Min(rules.MinibossMax, 1 + (minutes - 1) / rules.MinibossMinutes) : 0;
            count += SpawnSystem.More(sim, count);
            for (int i = 0; i < count; i++) SpawnSystem.SpawnEmerging(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), i, count);
        }

        float rate = MathF.Min(rules.SpawnMax, rules.SpawnStart + rules.SpawnPerMinute * minutes)
            * sim.Foes.SpawnRate * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
        if (sim.SpawnRng.NextFloat() >= rate * Simulation.StepSeconds
            || sim.World.CountEntities(in GridSystem.Enemies) >= sim.Balance.EnemyCap * sim.PerPlayer(sim.Content.Coop.EnemyCapPerPlayer)) return;
        int total = 0;
        foreach (string id in sim.Area.Enemies) total += Weight(sim, id);
        if (total <= 0) return;
        int roll = sim.SpawnRng.Range(0, total);
        foreach (string id in sim.Area.Enemies)
        {
            if ((roll -= Weight(sim, id)) >= 0) continue;
            float elite = MathF.Min(rules.EliteMax, rules.EliteStart + rules.ElitePerMinute * minutes);
            SpawnSystem.SpawnNear(sim, sim.Content.EnemyIndex(id), elite: sim.SpawnRng.NextFloat() < elite);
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
