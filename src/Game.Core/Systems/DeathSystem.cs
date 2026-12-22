using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Removes the dead and drops what they carried.</summary>
public static class DeathSystem
{
    public static void Run(Simulation sim)
    {
        Span<int> found = stackalloc int[32];
        int count = sim.Hits.Count; // blasts below append new hits for the next step
        for (int h = 0; h < count; h++)
        {
            Entity entity = sim.Hits[h].Target;
            if (!sim.World.IsAlive(entity)) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(entity);
            if (e.Hp > 0 || e.State == -1) continue;
            e.State = -1; // counted once even if hit twice in a step
            sim.Commands.Destroy(entity);

            EnemyDef def = sim.Content.Enemies[e.Type];
            Vector2 at = sim.World.Get<Position>(entity).Value;
            sim.Player.Kills++;
            if (e.Arena && --sim.ArenaLeft == 0) sim.ArenaReward = true;
            if (sim.Stats["killCooldown"] > 0)
                foreach (PowerSlot power in sim.Player.Powers) power.Timer -= sim.Stats["killCooldown"];
            if (def.Behavior == "boss")
            {
                sim.BossDefeated = true;
                continue;
            }
            Spawning.Pickup(sim, at, PickupKind.Xp, e.Elite || e.Miniboss ? def.Xp * 10 : def.Xp);
            if (sim.Rng.NextFloat() < 0.14f || e.Elite) Spawning.Pickup(sim, at + new Vector2(5, 0), PickupKind.Bits, e.Elite ? 25 : 3);
            if (e.Miniboss)
            {
                for (int i = 0; i < 8; i++) Spawning.Pickup(sim, at + new Vector2(sim.Rng.Range(-18f, 18f), sim.Rng.Range(-18f, 18f)), PickupKind.Bits, 10);
                Offers.FreeModule(sim);
            }
            if (sim.Stats["freeZip"] > 0 && e.Elite && sim.Rng.NextFloat() < sim.Stats["freeZip"]) Offers.FreeModule(sim);
            float roll = sim.Rng.NextFloat();
            if (roll < 0.004f) Spawning.Pickup(sim, at, PickupKind.Heal, 25);
            else if (roll < 0.006f) Spawning.Pickup(sim, at, PickupKind.Magnet, 0);
            else if (roll < 0.0075f) Spawning.Pickup(sim, at, PickupKind.Bomb, 0);
            else if (roll < 0.009f) Spawning.Pickup(sim, at, PickupKind.Freeze, 0);
            else if (roll < 0.0105f) Spawning.Pickup(sim, at, PickupKind.Turbo, 0);
            else if (roll < 0.0118f) Spawning.Pickup(sim, at, PickupKind.Overclock, 0);
            else if (roll < 0.0128f) Spawning.Pickup(sim, at, PickupKind.Proxy, 0);
            else if (roll < 0.014f) Spawning.Pickup(sim, at, PickupKind.Stonks, 0);

            if (def.Behavior == "split")
                for (int i = 0; i < 2; i++) Spawning.Around(sim, sim.Content.EnemyIndex("swarm"), at, 8);

            if (sim.Stats["deathBlast"] > 0 && sim.Rng.NextFloat() < sim.Stats["deathBlast"])
            {
                sim.Effect(EffectKind.Blast, at, at, 22, 0.25f);
                int near = sim.Grid.Query(at, 22, found);
                for (int i = 0; i < near; i++)
                    if (sim.Grid[found[i]].Entity != entity) sim.Hits.Add(new Hit(sim.Grid[found[i]].Entity, 10 * sim.Stats.Damage, false, false));
            }
        }
        sim.Hits.RemoveRange(0, count);
    }
}
