using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>The wave timeline of a sector.</summary>
public static class SpawnSystem
{
    public static void Run(Simulation sim)
    {
        Balance balance = sim.Balance;
        float time = sim.Time, dt = Simulation.StepSeconds;
        float progress = MathF.Min(1, time / sim.RunLength);

        foreach (float at in balance.MinibossTimes)
            if (Crossed(time, at) && !sim.BossDefeated)
            {
                SpawnNear(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true);
                sim.Messages.Add("miniboss");
            }
        bool horde = false;
        foreach (float at in balance.HordeTimes)
        {
            if (Crossed(time, at)) sim.Messages.Add("horde");
            horde |= time >= at && time < at + balance.HordeSeconds;
        }

        float rate = balance.SpawnStart + (balance.SpawnEnd - balance.SpawnStart) * progress;
        rate *= (1 + sim.TeamStat("corruption")) * sim.Difficulty.SpawnRate * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
        if (horde) rate *= balance.HordeMultiplier;
        if (sim.Formatting) rate *= balance.FormationSpawnMultiplier;
        if (sim.BossCalled) rate *= balance.BossSpawnMultiplier;

        if (sim.Rng.NextFloat() >= rate * dt || sim.World.CountEntities(in GridSystem.Enemies) >= balance.EnemyCap * sim.PerPlayer(sim.Content.Coop.EnemyCapPerPlayer)) return;
        int total = 0;
        foreach (string id in sim.Area.Enemies)
        {
            EnemyDef def = sim.Content.Enemies[sim.Content.EnemyIndex(id)];
            if (time >= def.From) total += def.Weight;
        }
        if (total <= 0) return;
        int roll = sim.Rng.Range(0, total);
        foreach (string id in sim.Area.Enemies)
        {
            int i = sim.Content.EnemyIndex(id);
            EnemyDef def = sim.Content.Enemies[i];
            if (time < def.From || (roll -= def.Weight) >= 0) continue;
            SpawnNear(sim, i, elite: time > balance.EliteFromSeconds && sim.Rng.NextFloat() < balance.EliteChance);
            return;
        }
    }

    private static bool Crossed(float time, float at) => time >= at && time - Simulation.StepSeconds < at;

    /// <summary>Just outside the screen; pop-ups instead appear close by, after a warning.</summary>
    public static void SpawnNear(Simulation sim, int type, bool elite = false, bool miniboss = false)
    {
        sim.UseAny();
        bool popup = sim.Content.Enemies[type].Behavior == "popup";
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = sim.Rng.Range(0, MathF.Tau);
            float distance = popup ? sim.Rng.Range(sim.Combat.PopupMinDistance, sim.Combat.PopupMaxDistance)
                : sim.Rng.Range(sim.Balance.SpawnMinDistance, sim.Balance.SpawnMaxDistance);
            Vector2 at = sim.Player.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            (int x, int y) = Map.TileOf(at);
            if (sim.Map[x, y] == Tile.Cable || !sim.Player.Field.Reaches(x, y)) continue;
            if (popup) sim.Effect(EffectKind.Warning, at, at, 7, sim.Combat.PopupWarning);
            Spawning.At(sim, at, Spawning.Make(sim, type, elite, miniboss));
            return;
        }
    }

    /// <summary>Normal brings the map's first boss, Desafio the second, Hardcore both at once.</summary>
    public static void CallBoss(Simulation sim, Vector2 at)
    {
        sim.BossCalled = true;
        sim.Messages.Add("bossComing");
        DifficultyDef d = sim.Difficulty;
        if (d.Boss1 != 0) Spawn(sim.Area.Boss1, new Vector2(d.Boss2 != 0 ? -36 : 0, 0));
        if (d.Boss2 != 0) Spawn(sim.Area.Boss2, new Vector2(d.Boss1 != 0 ? 36 : 0, 0));

        void Spawn(string id, Vector2 offset)
        {
            Enemy boss = Spawning.Make(sim, sim.Content.EnemyIndex(id));
            boss.Hp = boss.MaxHp = boss.MaxHp * d.BossHp * (1 + sim.World_.PirateBossHp * sim.Pirated);
            Vector2 where = at + offset;
            sim.Bosses.Add(sim.World.Create(new Position { Value = where }, new PreviousPosition { Value = where }, boss));
            sim.BossesLeft++;
        }
    }
}
