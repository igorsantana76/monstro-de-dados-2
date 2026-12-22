using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class PickupSystem
{
    public static readonly QueryDescription Pickups = new QueryDescription().WithAll<Position, PreviousPosition, Pickup>();

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        PlayerState p = sim.Player;
        Drops drops = sim.Drops;
        float radius = sim.Balance.PickupRadius * (1 + sim.Stats["pickup"]);
        bool bomb = false, magnet = false;
        foreach (ref Chunk chunk in sim.World.Query(in Pickups))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Pickup> pickups = chunk.GetSpan<Pickup>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Pickup item = ref pickups[i];
                previous[i].Value = positions[i].Value;
                Vector2 to = p.Position - positions[i].Value;
                float distance = to.Length();
                if (distance < radius) item.Pulled = true;
                if (item.Pulled && distance > 0.01f) positions[i].Value += to / distance * MathF.Min(distance, sim.Balance.PickupPullSpeed * dt);
                if (distance > 8) continue;

                switch (item.Kind)
                {
                    case PickupKind.Xp: p.Xp += LevelSystem.Gain(sim, item.Value); break;
                    case PickupKind.Bits: p.Bits += (int)MathF.Round(item.Value * (1 + sim.Stats["bits"]) * (p.Stonks > 0 ? drops.StonksMultiplier : 1)); break;
                    case PickupKind.Overclock: p.Overclock = drops.OverclockSeconds; sim.Messages.Add("overclockMsg"); break;
                    case PickupKind.Proxy: p.Proxy = drops.ProxySeconds; sim.Messages.Add("proxyMsg"); break;
                    case PickupKind.Stonks: p.Stonks = drops.StonksSeconds; sim.Messages.Add("stonksMsg"); break;
                    case PickupKind.Heal: p.Hp = MathF.Min(sim.MaxHp, p.Hp + item.Value); break;
                    case PickupKind.Magnet: magnet = true; sim.Messages.Add("magnetMsg"); break;
                    case PickupKind.Bomb: bomb = true; sim.Messages.Add("bombMsg"); break;
                    case PickupKind.Freeze: sim.FreezeAll = drops.FreezeSeconds; sim.Messages.Add("frozenMsg"); break;
                    case PickupKind.Turbo: p.Turbo = drops.TurboSeconds; sim.Messages.Add("turboMsg"); break;
                }
                sim.Commands.Destroy(chunk.Entity(i));
            }
        }
        if (magnet) PullAll(sim);
        if (bomb)
        {
            sim.Effect(EffectKind.Blast, p.Position, p.Position, drops.BombRadius, 0.4f);
            for (int i = 0; i < sim.Grid.Count; i++)
                if (sim.World.IsAlive(sim.Grid[i].Entity) && Vector2.Distance(sim.Grid[i].Position, p.Position) < drops.BombRadius)
                    sim.Hits.Add(new Hit(sim.Grid[i].Entity, drops.BombDamage * sim.Stats.Damage, false, false));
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
