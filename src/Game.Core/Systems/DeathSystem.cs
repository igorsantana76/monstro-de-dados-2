using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Removes the dead and drops what they carried.</summary>
public static class DeathSystem
{
    /// <summary>The fragments of an enemy, more with Dificuldade. What is not whole is left to chance.</summary>
    private static int Worth(Simulation sim, int xp)
    {
        float worth = xp * (1 + sim.TeamStat("difficulty") * sim.Balance.DifficultyXp);
        int whole = (int)worth;
        return worth > whole && sim.LootRng.NextFloat() < worth - whole ? whole + 1 : whole;
    }

    public static void Run(Simulation sim)
    {
        Drops drops = sim.Drops;
        Span<int> found = stackalloc int[32];
        int count = sim.Hits.Count; // blasts below append new hits for the next step
        for (int h = 0; h < count; h++)
        {
            Entity entity = sim.Hits[h].Target;
            sim.Use(sim.Hits[h].Owner);
            if (!sim.World.IsAlive(entity)) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(entity);
            if (e.Killer) { if (e.Hp <= 0) e.Hp = 1; continue; }
            if (e.Hp > 0 || e.State == -1) continue;
            EnemyDef def = sim.Content.Enemies[e.Type];
            Vector2 at = sim.World.Get<Position>(entity).Value;
            // Servidor Zumbi gets up once.
            if (def.Behavior == "zombie" && !e.Revived)
            {
                e.Revived = true;
                e.Hp = e.MaxHp * sim.Combat.ZombieReviveHp;
                e.State = EnemySystem.Down;
                e.Timer = sim.Combat.ZombieReviveSeconds;
                e.Poison = 0;
                e.Cuts = 0;
                continue;
            }
            e.State = -1; // counted once even if hit twice in a step
            sim.Commands.Destroy(entity);
            sim.Player.Kills++;
            if (e.Miniboss) sim.MinibossesBeaten++;
            if (e.Elite && !e.NoLoot) Deals.Fell(sim);
            // The body the renderer lets fall apart: From is where, To.X the direction it faced, Value the kind of enemy.
            sim.Effect(EffectKind.Death, at, new Vector2(e.Yaw, e.Scale), e.Miniboss ? 2 : e.Elite ? 1 : 0, def.Behavior == "boss" ? 1.6f : 0.4f, e.Type, e.Frame);
            if (e.Arena && --sim.ArenaLeft == 0) sim.ArenaReward = true;
            if (sim.Stats["killCooldown"] > 0)
                foreach (PowerSlot power in sim.Player.Powers) power.Timer -= sim.Stats["killCooldown"];
            if (sim.Player.UltRank > 0) sim.Player.UltCooldown -= sim.Ult.SecondsPerKill;
            if (def.Behavior == "boss")
            {
                sim.BossChests++;
                sim.BossFell = (at, sim.TotalTime);
                sim.ChestWait = drops.BossChestWait;
                Spawning.Chest(sim, at, 1);
                if (--sim.BossesLeft <= 0) sim.BossDefeated = true;
                else sim.Messages.Add("bossFell");
                continue;
            }
            if (e.Guardian) sim.ObjectiveDone++;
            if (e.Stolen > 0) Spawning.Pickup(sim, at + new Vector2(-5, 0), PickupKind.Bits, e.Stolen);
            if (e.Poison > 0)
            {
                // The infection jumps to up to two neighbours.
                int close = sim.Grid.Query(at, e.PoisonSpread, found), infected = 0;
                for (int i = 0; i < close && infected < 2; i++)
                {
                    Entity other = sim.Grid[found[i]].Entity;
                    if (other == entity || !sim.World.IsAlive(other)) continue;
                    ref Enemy next = ref sim.World.Get<Enemy>(other);
                    if (next.Poison > 0 || next.Hp <= 0) continue;
                    (next.Poison, next.PoisonDamage, next.PoisonSpread, next.PoisonOwner) = (e.Poison, e.PoisonDamage, e.PoisonSpread, e.PoisonOwner);
                    infected++;
                }
            }
            if (!e.NoLoot)
            {
                Spawning.Pickup(sim, at, PickupKind.Xp, Worth(sim, e.Elite || e.Miniboss ? def.Xp * drops.EliteXpMultiplier : def.Xp));
                if (sim.LootRng.NextFloat() < drops.BitsChance || e.Elite) Spawning.Pickup(sim, at + new Vector2(5, 0), PickupKind.Bits, e.Elite ? drops.EliteBits : drops.BitsValue);
            }
            if (e.Miniboss && !e.Poor)
            {
                if (!e.NoLoot)
                    for (int i = 0; i < drops.MinibossBitsPiles; i++) Spawning.Pickup(sim, at + new Vector2(sim.LootRng.Range(-18f, 18f), sim.LootRng.Range(-18f, 18f)), PickupKind.Bits, drops.MinibossBitsValue);
                Spawning.Chest(sim, at, 2);
                sim.Messages.Add("chestMsg");
            }
            else if (e.Bearer)
            {
                Spawning.Chest(sim, at, 0, e.RewardLevels);
                sim.Messages.Add("chestMsg");
            }
            if (!e.NoLoot)
            {
                if (sim.Stats["freeZip"] > 0 && e.Elite && sim.LootRng.NextFloat() < sim.Stats["freeZip"]) Offers.FreeModule(sim);
                float roll = sim.LootRng.NextFloat();
                // One roll decides which power-up falls, if any.
                if ((roll -= drops.HealChance * sim.Difficulty.HealDrops) < 0) Spawning.Pickup(sim, at, PickupKind.Heal, drops.HealValue);
                else if ((roll -= drops.MagnetChance) < 0) Spawning.Pickup(sim, at, PickupKind.Magnet, 0);
                else if ((roll -= drops.BombChance) < 0) Spawning.Pickup(sim, at, PickupKind.Bomb, 0);
                else if ((roll -= drops.FreezeChance) < 0) Spawning.Pickup(sim, at, PickupKind.Freeze, 0);
                else if ((roll -= drops.TurboChance) < 0) Spawning.Pickup(sim, at, PickupKind.Turbo, 0);
                else if ((roll -= drops.OverclockChance) < 0) Spawning.Pickup(sim, at, PickupKind.Overclock, 0);
                else if ((roll -= drops.ProxyChance) < 0) Spawning.Pickup(sim, at, PickupKind.Proxy, 0);
                else if ((roll -= drops.StonksChance) < 0) Spawning.Pickup(sim, at, PickupKind.Stonks, 0);
            }

            if (def.Behavior == "split")
                for (int i = 0; i < 2; i++) Spawning.Around(sim, sim.Content.EnemyIndex("swarm"), at, 8, tight: sim.Surviving, noLoot: e.NoLoot);

            if (sim.Stats["deathBlast"] > 0 && sim.CombatRng.NextFloat() < sim.Stats["deathBlast"])
            {
                float blast = sim.Combat.DeathBlastRadius;
                sim.Effect(EffectKind.Blast, at, at, blast, 0.25f);
                int near = sim.Grid.Query(at, blast, found);
                for (int i = 0; i < near; i++)
                    if (sim.Grid[found[i]].Entity != entity) sim.AddHit(sim.Grid[found[i]].Entity, sim.Combat.DeathBlastDamage * sim.Stats.Damage, false, false);
            }
        }
        sim.Hits.RemoveRange(0, count);
    }
}
