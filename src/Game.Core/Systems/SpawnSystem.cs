using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>The common enemies of a map, more by the minute. Its events are in <see cref="WaveSystem"/>.</summary>
public static class SpawnSystem
{
    public static void Run(Simulation sim)
    {
        Balance balance = sim.Balance;
        // Nobody new appears while a boss is on its way, and nothing of the timeline is lost.
        if (EntranceSystem.Waiting(sim)) return;
        if (sim.Victorious || sim.Surviving) return; // what follows is up to SurvivalSystem
        WaveSystem.Run(sim);
        if (EntranceSystem.Waiting(sim)) return;
        float time = sim.Time - sim.WaitedForBoss, dt = Simulation.StepSeconds;
        float progress = MathF.Min(1, time / sim.RunLength);

        bool horde = false;
        foreach (float at in balance.HordeTimes)
        {
            if (time >= at && time - dt < at && !sim.BossCalled)
            {
                // Each horde has a nano boss in it, and with it a chest.
                SpawnNear(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true);
                sim.Messages.Add("horde");
            }
            horde |= time >= at && time < at + balance.HordeSeconds;
        }

        float rate = balance.SpawnStart + (balance.SpawnEnd - balance.SpawnStart) * progress;
        rate *= (1 + sim.TeamStat("corruption")) * sim.Foes.SpawnRate * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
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

    /// <summary>
    /// Normal brings the map's first boss, Desafio the second, Hardcore both. They come after the wait of the map (<see cref="EntranceSystem"/>),
    /// or at once when it has none.
    /// </summary>
    public static void CallBoss(Simulation sim, Vector2 at, bool now = false)
    {
        sim.BossCalled = true;
        MapDef map = sim.Area;
        DifficultyDef d = sim.Foes;
        sim.BossMoment = FinaleSystem.Moment(sim, sim.Time - sim.WaitedForBoss);
        now |= map.EntranceSeconds <= 0;
        if (now) sim.Messages.Add("bossComing");
        else sim.Entrance = new Entrance(map.Entrance, at, map.EntranceSeconds);
        if (d.Boss1 != 0) Call(map.Boss1, new Vector2(d.Boss2 != 0 ? -36 : 0, 0));
        if (d.Boss2 != 0) Call(map.Boss2, new Vector2(d.Boss1 != 0 ? 36 : 0, 0));

        void Call(string id, Vector2 offset)
        {
            int type = sim.Content.EnemyIndex(id);
            Vector2 where = at + offset;
            sim.BossesLeft++;
            if (now) sim.Bosses.Add(sim.World.Create(new Position { Value = where }, new PreviousPosition { Value = where }, EntranceSystem.Make(sim, type)));
            else sim.Entrance!.Bosses.Add(new Coming(type, where, map.EntranceSeconds + sim.Entrance.Bosses.Count * sim.Combat.BossEntranceGap));
        }
    }
}
