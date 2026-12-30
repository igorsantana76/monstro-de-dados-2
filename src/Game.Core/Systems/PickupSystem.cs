using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class PickupSystem
{
    public static readonly QueryDescription Pickups = new QueryDescription().WithAll<Position, PreviousPosition, Pickup>();

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        Drops drops = sim.Drops;
        bool magnet = false;
        PlayerState? bomber = null;
        int chest = -1, chestOwner = -1, chestLevels = 0;
        foreach (ref Chunk chunk in sim.World.Query(in Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Pickup> pickups = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Pickup item = ref pickups[i];
                previous[i].Value = positions[i].Value;
                sim.UseNearest(positions[i].Value);
                PlayerState p = sim.Player;
                if (item.Kind == PickupKind.Chest)
                {
                    // It is walked up to, never pulled. One at a time: another waits until the cards of the first are gone.
                    if (chest >= 0 || p.Choosing || p.Downed || DetMath.Distance(p.Position, positions[i].Value) > drops.ChestReach) continue;
                    chest = item.Value;
                    chestOwner = p.Index;
                    chestLevels = item.RewardLevels;
                    sim.Commands.Destroy(chunk.Entity(i));
                    continue;
                }
                float radius = sim.Balance.PickupRadius * (1 + p.Stats["pickup"]);
                Vector2 to = p.Position - positions[i].Value;
                float distance = DetMath.Length(to);
                if (distance < radius) item.Pulled = true;
                if (item.Pulled && distance > 0.01f) positions[i].Value += to / distance * MathF.Min(distance, sim.Balance.PickupPullSpeed * dt);
                if (distance > 8) continue;

                switch (item.Kind)
                {
                    // In co-op everyone gains from what anyone collects, except repairs, which go to whoever took them.
                    case PickupKind.Xp:
                        int gain = LevelSystem.Gain(sim, item.Value);
                        foreach (PlayerState each in sim.Players) each.Xp += gain;
                        break;
                    case PickupKind.Bits:
                        foreach (PlayerState each in sim.Players)
                            each.Bits += (int)DetMath.Round(item.Value * (1 + each.Stats["bits"]) * (each.Stonks > 0 ? drops.StonksMultiplier : 1));
                        break;
                    case PickupKind.Overclock: foreach (PlayerState each in sim.Players) each.Overclock = drops.OverclockSeconds; sim.Messages.Add("overclockMsg"); break;
                    case PickupKind.Proxy: foreach (PlayerState each in sim.Players) each.Proxy = drops.ProxySeconds; sim.Messages.Add("proxyMsg"); break;
                    case PickupKind.Stonks: foreach (PlayerState each in sim.Players) each.Stonks = drops.StonksSeconds; sim.Messages.Add("stonksMsg"); break;
                    case PickupKind.Heal: p.Hp = MathF.Min(sim.MaxHp, p.Hp + item.Value); break;
                    case PickupKind.Magnet: magnet = true; sim.Messages.Add("magnetMsg"); break;
                    case PickupKind.Bomb: bomber = p; sim.Messages.Add("bombMsg"); break;
                    case PickupKind.Freeze: sim.FreezeAll = drops.FreezeSeconds; sim.Messages.Add("frozenMsg"); break;
                    case PickupKind.Turbo: foreach (PlayerState each in sim.Players) each.Turbo = drops.TurboSeconds; sim.Messages.Add("turboMsg"); break;
                }
                sim.Commands.Destroy(chunk.Entity(i));
            }
        }
        if (magnet) PullAll(sim);
        if (chest >= 0)
        {
            if (chestLevels > 0)
                foreach (PlayerState each in sim.Players)
                    if (each.Level < sim.Balance.MaxLevel) each.Xp += sim.XpNeeded(each.Level);
            if (chest > 0) sim.BossChests--;
            sim.Use(chestOwner);
            Offers.OpenChest(sim, chest);
            sim.Use(0);
        }
        if (bomber is not null)
        {
            sim.Use(bomber.Index);
            Vector2 center = bomber.Position;
            sim.Effect(EffectKind.Blast, center, center, drops.BombRadius, 0.4f);
            for (int i = 0; i < sim.Grid.Count; i++)
                if (sim.World.IsAlive(sim.Grid[i].Entity) && sim.Grid[i].Body.Far(center) < drops.BombRadius)
                    sim.AddHit(sim.Grid[i].Entity, drops.BombDamage * sim.Stats.Damage, false, false);
        }
    }

    /// <summary>Adds the value to the closest item of the same kind already on the ground.</summary>
    public static bool Merge(Simulation sim, Vector2 at, PickupKind kind, int value)
    {
        Entity best = Entity.Null;
        float nearest = float.MaxValue;
        foreach (ref Chunk chunk in sim.World.Query(in Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<Pickup> pickups = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
            {
                if (pickups[i].Kind != kind) continue;
                float d = Vector2.DistanceSquared(at, positions[i].Value);
                if (d >= nearest) continue;
                nearest = d;
                best = chunk.Entity(i);
            }
        }
        if (best == Entity.Null) return false;
        sim.World.Get<Pickup>(best).Value += value;
        return true;
    }

    public static void PullAll(Simulation sim)
    {
        foreach (ref Chunk chunk in sim.World.Query(in Pickups))
        {
            Span<Pickup> pickups = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
                if (pickups[i].Kind == PickupKind.Xp) pickups[i].Pulled = true;
        }
    }
}
