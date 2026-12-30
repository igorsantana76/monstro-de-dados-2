using System.Numerics;

namespace Game.Core.Systems;

/// <summary>What comes after the bosses of the last map of a run: only the strongest enemies of the map, stronger with each minute.</summary>
public static class SurvivalSystem
{
    /// <summary>Whole minutes survived.</summary>
    public static int Minutes(Simulation sim) => sim.Surviving ? (int)(sim.Time / 60) : 0;

    /// <summary>Seconds since the multipliers began to grow, or -1 while they are frozen.</summary>
    private static float ScaleAge(Simulation sim)
    {
        Survival rules = sim.Content.Survival;
        float freeze = sim.SurvivalBossAtStart
            ? MathF.Min(sim.SurvivalBossFellAt >= 0 ? sim.SurvivalBossFellAt : float.MaxValue, rules.BossFreezeSeconds)
            : rules.FreezeSeconds;
        return sim.Time >= freeze ? sim.Time - freeze : -1;
    }

    /// <summary>Strength level: 0 while frozen, 1 when the freeze ends, and one more for each whole step after it.</summary>
    private static int Level(Simulation sim, float step)
    {
        float age = ScaleAge(sim);
        return age < 0 ? 0 : 1 + (int)(age / step);
    }

    /// <summary>Each level of survival makes them stronger: start × (1 + levels / curve)³.</summary>
    private static float Grown(Simulation sim, float start, float curve) =>
        start * DetMath.Pow(1 + Level(sim, sim.Content.Survival.StepSeconds) / curve, 3);

    public static float Hp(Simulation sim) => sim.Surviving
        ? Grown(sim, sim.SurvivalBossAtStart ? sim.Content.Survival.BossHpStart : sim.Content.Survival.HpStart, sim.Content.Survival.HpCurve) : 1;
    public static float Damage(Simulation sim) => sim.Surviving
        ? Grown(sim, sim.SurvivalBossAtStart ? sim.Content.Survival.BossDamageStart : sim.Content.Survival.DamageStart, sim.Content.Survival.DamageCurve) : 1;

    /// <summary>
    /// Seconds from the average spawn ring to a stationary hero. It falls in steps of
    /// <see cref="Survival.SpeedStepSeconds"/> once the freeze ends, from <see cref="Survival.SpeedSecondsStart"/>
    /// to <see cref="Survival.SpeedSecondsEnd"/> at the end of the ramp.
    /// </summary>
    public static float ArrivalSeconds(Simulation sim)
    {
        Survival rules = sim.Content.Survival;
        int steps = Math.Max(1, (int)DetMath.Round(rules.SpeedRampSeconds / rules.SpeedStepSeconds));
        int step = Math.Clamp(Level(sim, rules.SpeedStepSeconds), 0, steps);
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
            Spawn(sim, sim.Content.EnemyIndex(id), sim.SpawnRng.NextFloat() < elite);
            return;
        }
    }

    /// <summary>Every enemy rises from the same side, in a block of lanes and one behind the other, and walks together.</summary>
    private static void Spawn(Simulation sim, int type, bool elite)
    {
        Survival rules = sim.Content.Survival;
        int columns = Math.Max(1, rules.BlockColumns), slot = sim.SurvivalSpawn++;
        int column = slot % columns;
        float lateral = (column - (columns - 1) / 2f) * rules.BlockGap;
        float distance = (sim.Balance.SpawnMinDistance + sim.Balance.SpawnMaxDistance) / 2;
        Vector2 dir = new(DetMath.Cos(sim.SurvivalSide), DetMath.Sin(sim.SurvivalSide)), perp = new(-dir.Y, dir.X);
        Vector2 at = sim.Player.Position + dir * distance + perp * lateral;
        for (int k = 0; k < 24; k++)
        {
            if (k > 0)
            {
                float shift = (k + 1) / 2 * (k % 2 == 0 ? -1 : 1);
                at = sim.Player.Position + dir * distance + perp * (lateral + shift * rules.BlockGap);
            }
            (int x, int y) = Map.TileOf(at);
            if (sim.Map[x, y] != Tile.Cable && sim.Player.Field.Reaches(x, y)) break;
            if (k == 23) at = WaveSystem.Place(sim, sim.SurvivalSide, distance);
        }
        sim.UseAny();
        Enemy spawned = Spawning.Make(sim, type, elite: elite) with { Tight = true };
        Spawning.At(sim, at, spawned);
        if (spawned.State == EnemySystem.Rising) sim.Effect(EffectKind.Warning, at, at, 7, sim.Combat.PopupWarning);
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
