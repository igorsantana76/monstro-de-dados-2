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
        float progress = MathF.Min(1, time / sim.SectorLength + balance.SpawnSectorProgress * sim.Sector);

        foreach (float at in balance.MinibossTimes)
            if (Crossed(time, at) && !sim.BossDefeated)
            {
                SpawnNear(sim, sim.Content.EnemyIndex("tank"), miniboss: true);
                sim.Messages.Add("miniboss");
            }
        bool horde = false;
        foreach (float at in balance.HordeTimes)
        {
            if (Crossed(time, at)) sim.Messages.Add("horde");
            horde |= time >= at && time < at + balance.HordeSeconds;
        }

        float rate = balance.SpawnStart + (balance.SpawnEnd - balance.SpawnStart) * progress;
        rate *= 1 + sim.Stats["corruption"];
        if (horde) rate *= balance.HordeMultiplier;
        if (sim.Formatting) rate *= balance.FormationSpawnMultiplier;
        if (sim.BossCalled) rate *= balance.BossSpawnMultiplier;

        if (sim.Rng.NextFloat() >= rate * dt || sim.World.CountEntities(in GridSystem.Enemies) >= balance.EnemyCap) return;
        int total = 0;
        foreach (EnemyDef def in sim.Content.Enemies) if (time >= def.From) total += def.Weight;
        int roll = sim.Rng.Range(0, total);
        for (int i = 0; i < sim.Content.Enemies.Length; i++)
        {
            EnemyDef def = sim.Content.Enemies[i];
            if (time < def.From) continue;
            if ((roll -= def.Weight) >= 0) continue;
            SpawnNear(sim, i, elite: time > balance.EliteFromSeconds && sim.Rng.NextFloat() < balance.EliteChance);
            return;
        }
    }

    private static bool Crossed(float time, float at) => time >= at && time - Simulation.StepSeconds < at;

    /// <summary>Just outside the screen; pop-ups instead appear close by, after a warning.</summary>
    public static void SpawnNear(Simulation sim, int type, bool elite = false, bool miniboss = false)
    {
        bool popup = sim.Content.Enemies[type].Behavior == "popup";
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = sim.Rng.Range(0, MathF.Tau);
            float distance = popup ? sim.Rng.Range(sim.Combat.PopupMinDistance, sim.Combat.PopupMaxDistance)
                : sim.Rng.Range(sim.Balance.SpawnMinDistance, sim.Balance.SpawnMaxDistance);
            Vector2 at = sim.Player.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            (int x, int y) = Map.TileOf(at);
            if (sim.Map[x, y] == Tile.Cable || !sim.ToPlayer.Reaches(x, y)) continue;
            if (popup) sim.Effect(EffectKind.Warning, at, at, 7, sim.Combat.PopupWarning);
            Spawning.At(sim, at, Spawning.Make(sim, type, elite, miniboss));
            return;
        }
    }

    public static void CallBoss(Simulation sim, Vector2 at)
    {
        sim.BossCalled = true;
        sim.Messages.Add("bossComing");
        Enemy boss = Spawning.Make(sim, sim.Content.EnemyIndex("root"));
        boss.Hp = boss.MaxHp = boss.MaxHp * sim.Balance.BossScale[sim.Sector] * (1 + sim.World_.PirateBossHp * sim.Pirated);
        Entity entity = sim.World.Create(new Position { Value = at }, new PreviousPosition { Value = at }, boss);
        sim.Boss = entity;
    }
}
