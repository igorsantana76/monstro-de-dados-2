using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>The monster's special power: charges over time and with kills, and grows with the run's level.</summary>
public static class UltSystem
{
    public static float Damage(Simulation sim) => (sim.Ult.Damage + sim.Ult.DamagePerRank * (sim.Player.UltRank - 1)) * sim.Stats.Damage;
    public static int Count(Simulation sim) => sim.Ult.Count + sim.Ult.CountPerRank * (sim.Player.UltRank - 1) + sim.Player.Quantity * sim.Combat.QuantityUlt;
    public static bool Ready(Simulation sim) => sim.Player.UltRank > 0 && sim.Player.UltCooldown <= 0 && sim.Player.UltTime <= 0;

    /// <summary>Cooldown of the special after the ultCooldown items (seconds less, never below zero).</summary>
    public static float CooldownSeconds(Simulation sim) => MathF.Max(0, sim.Ult.Cooldown - sim.Stats["ultCooldown"]);

    /// <param name="again">The second time, with the broken mirror.</param>
    public static void Cast(Simulation sim, bool again = false)
    {
        if (!again && !Ready(sim)) return;
        PlayerState p = sim.Player;
        UltDef ult = sim.Ult;
        if (ult.Kind == "guillotine")
        {
            (p.Leaps, p.LeapsWon, p.UltReached) = (Count(sim), 0, new Volley());
            if (!Leap(sim)) return; // nobody to jump on: it stays charged
            p.UltCooldown = CooldownSeconds(sim);
            p.UltAgain = !again && Deals.Of(sim, "brokenMirror") is not null;
            p.RollTime = 0;
            sim.Tell("ultCast");
            return;
        }
        p.UltCooldown = CooldownSeconds(sim);
        p.UltAgain = !again && Deals.Of(sim, "brokenMirror") is not null;
        p.UltTime = ult.Seconds * (1 + sim.Stats["duration"]);
        p.UltTick = 0;
        p.UltAge = 0;
        p.Invulnerable = MathF.Max(p.Invulnerable, 0.6f);
        float radius = ult.Radius * sim.Stats.Area, damage = Damage(sim);
        Span<int> found = stackalloc int[128];
        int near = sim.Grid.Query(p.Position, 140, found);
        p.UltReached = new Volley();
        switch (ult.Kind)
        {
            case "meteor":
                for (int i = 0; i < Count(sim); i++)
                {
                    // One enemy for each meteor; those left over fall anywhere around.
                    Vector2 at = p.Position + new Vector2(sim.CombatRng.Range(-70f, 70f), sim.CombatRng.Range(-90f, 90f));
                    if (i < near) at = sim.Grid[Draw(sim, found[i..near])].Position;
                    sim.AddZone(new Zone { Kind = ZoneKind.Meteor, Position = at, Radius = radius, Damage = damage, Volley = p.UltReached, Shot = i,
                        Life = 0.3f + ult.Seconds * i / Count(sim) });
                }
                break;
            case "blizzard":
            {
                int hits = sim.Grid.Query(p.Position, radius, found);
                for (int i = 0; i < hits; i++)
                {
                    ref Enemy target = ref sim.World.Get<Enemy>(sim.Grid[found[i]].Entity);
                    if (!sim.Content.Enemies[target.Type].IsBig) target.Freeze = p.UltTime; // bosses and captains resist it, as with any freeze
                }
                break;
            }
            case "singularity":
                p.UltAt = near > 0 ? sim.Grid[found[0]].Position : p.Position;
                sim.AddZone(new Zone { Kind = ZoneKind.Singularity, Position = p.UltAt, Radius = radius, Damage = damage,
                    Life = p.UltTime, Pull = 90 });
                PickupSystem.PullAll(sim);
                break;
        }
        sim.Tell("ultCast");
    }

    /// <summary>Takes one of these at random and leaves it in front, so that the next draw, which starts after it, cannot repeat it.</summary>
    private static int Draw(Simulation sim, Span<int> from)
    {
        int pick = sim.CombatRng.Range(0, from.Length);
        (from[0], from[pick]) = (from[pick], from[0]);
        return from[0];
    }

    /// <summary>Jumps on whoever bleeds the most, or on the closest one, and never twice on the same.</summary>
    private static bool Leap(Simulation sim)
    {
        PlayerState p = sim.Player;
        Combat c = sim.Combat;
        int best = -1, most = -1;
        float nearest = float.MaxValue;
        for (int i = 0; i < sim.Grid.Count && p.Leaps > 0; i++)
        {
            float far = sim.Grid[i].Body.Far(p.Position);
            if (far > c.LeapRange + sim.Grid[i].Radius || !sim.World.IsAlive(sim.Grid[i].Entity)) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(sim.Grid[i].Entity);
            if (e.Hp <= 0 || e.State == EnemySystem.Down || e.Cuts < most || !p.UltReached.Free(sim.Grid[i].Entity) || (e.Cuts == most && far >= nearest)) continue;
            (best, most, nearest) = (i, e.Cuts, far);
        }
        if (best < 0)
        {
            (p.Leaps, p.UltTime) = (0, 0);
            return false;
        }
        var prey = sim.Grid[best];
        p.Leaps--;
        p.LeapPrey = prey.Entity;
        p.UltReached.Aim(prey.Entity);
        p.LeapStruck = false;
        p.UltAt = prey.Position;
        p.LeapFrom = p.Position;
        p.LeapTo = Landing(sim, p, prey.Body);
        p.LeapTime = p.LeapSeconds = sim.Ult.Seconds;
        p.UltTime = 1; // until the last leap lands
        p.UltAge = 0;
        if (sim.Ult.LeapInvulnerable > 0) p.Invulnerable = MathF.Max(p.Invulnerable, sim.Ult.LeapInvulnerable);
        Vector2 way = prey.Position - p.Position;
        if (way.LengthSquared() > 1)
        {
            p.Facing = DetMath.Normalize(way);
            p.Yaw = DetMath.Atan2(p.Facing.X, p.Facing.Y);
        }
        DamageSystem.Stun(sim, prey.Entity, sim.Ult.Seconds + Simulation.StepSeconds * 2);
        return true;
    }

    /// <summary>A free spot at arm's length of the prey, starting with the near side; without one the blow falls from where he stands.</summary>
    private static Vector2 Landing(Simulation sim, PlayerState p, in Body prey)
    {
        Vector2 back = p.Position - prey.Position;
        float reach = prey.Radius + sim.Balance.PlayerRadius, start = back.LengthSquared() > 0.01f ? DetMath.Atan2(back.Y, back.X) : 0;
        for (int i = 0; i < 8; i++)
        {
            float a = start + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * MathF.PI / 4;
            Vector2 way = new(DetMath.Cos(a), DetMath.Sin(a)), at = prey.Position + way * reach;
            for (float far = reach; prey.Boxed && prey.Gap(at) < sim.Balance.PlayerRadius && far < 80; far += 3) at = prey.Position + way * far;
            if (sim.Map.Blocked(at, sim.Balance.PlayerRadius)) continue;
            if (sim.ArenaLeft > 0 && p.Trapped && DetMath.Distance(at, sim.ArenaCenter) > sim.World_.ArenaRadius) continue;
            return at;
        }
        return p.Position;
    }

    private static void Execute(Simulation sim)
    {
        PlayerState p = sim.Player;
        if (p.LeapTime > 0) return;
        if (p.LeapStruck)
        {
            // The dead are gone only by the step after the blow: each one killed is worth one more leap.
            if (p.LeapPrey != Entity.Null && !sim.World.IsAlive(p.LeapPrey) && p.LeapsWon < sim.Combat.LeapExtra) (p.Leaps, p.LeapsWon) = (p.Leaps + 1, p.LeapsWon + 1);
            Leap(sim);
            return;
        }
        // The axe comes down.
        Combat c = sim.Combat;
        float damage = Damage(sim), splash = sim.Ult.Radius * sim.Stats.Area;
        Entity prey = p.LeapPrey;
        if (sim.World.IsAlive(prey))
        {
            p.UltAt = sim.World.Get<Position>(prey).Value;
            p.UltReached.Takes(prey, 0);
            WeaponSystem.Strike(sim, prey, damage * (1 + c.LeapPerCut * sim.World.Get<Enemy>(prey).Cuts), "ult");
        }
        else p.LeapPrey = Entity.Null; // someone else was faster
        Span<int> found = stackalloc int[96];
        int near = sim.Grid.Query(p.UltAt, splash, found);
        for (int i = 0; i < near; i++)
            if (sim.Grid[found[i]].Entity != prey && p.UltReached.Free(sim.Grid[found[i]].Entity) && p.UltReached.Takes(sim.Grid[found[i]].Entity, 0)) WeaponSystem.Strike(sim, sim.Grid[found[i]].Entity, damage * c.LeapSplash, "ult");
        sim.Effect(EffectKind.Chop, p.UltAt, p.UltAt, splash, 0.5f);
        p.LeapStruck = true;
    }

    public static void Run(Simulation sim)
    {
        PlayerState p = sim.Player;
        const float dt = Simulation.StepSeconds;
        p.UltCooldown = MathF.Max(0, p.UltCooldown - dt);
        if (p.UltTime <= 0)
        {
            if (!p.UltAgain) return;
            float left = p.UltCooldown;
            p.UltAgain = false;
            Cast(sim, again: true);
            p.UltCooldown = left;
            return;
        }
        if (sim.Ult.Kind == "guillotine") { Execute(sim); return; }
        p.UltTime -= dt;
        p.UltTick -= dt;
        if (p.UltTick > 0) return;
        float radius = sim.Ult.Radius * sim.Stats.Area, damage = Damage(sim);
        Span<int> found = stackalloc int[128];
        switch (sim.Ult.Kind)
        {
            case "storm":
            {
                p.UltTick = 0.15f;
                int near = sim.Grid.Query(p.Position, radius, found);
                for (int i = 0; i < Math.Min(Count(sim), near); i++)
                {
                    var item = sim.Grid[Draw(sim, found[i..near])];
                    sim.Effect(EffectKind.Bolt, item.Position + new Vector2(0, -60), item.Position, 1, 0.12f);
                    WeaponSystem.Strike(sim, item.Entity, damage, "ult");
                }
                break;
            }
            case "blizzard":
            {
                p.UltTick = 0.5f;
                for (int i = 0; i < 24; i++)
                {
                    Vector2 at = p.Position + new Vector2(sim.CombatRng.Range(-radius, radius), sim.CombatRng.Range(-radius, radius));
                    sim.Effect(EffectKind.Spark, at, at + new Vector2(6, 10), 1, 0.3f);
                }
                int hits = sim.Grid.Query(p.Position, radius, found);
                for (int i = 0; i < hits; i++) WeaponSystem.Strike(sim, sim.Grid[found[i]].Entity, damage, "ult", slow: true);
                break;
            }
            case "swarm":
            {
                p.UltTick = 0.25f;
                var volley = new Volley();
                for (int i = 0; i < Count(sim); i++)
                {
                    // Each drone shoots at an enemy of its own; those left over shoot around.
                    float a = sim.Time * 3 + i * MathF.Tau / Count(sim);
                    var dir = new Vector2(DetMath.Cos(a), DetMath.Sin(a));
                    if (WeaponSystem.Prey(sim, volley, p.Position, radius * 1.6f) is >= 0 and var prey) dir = DetMath.Normalize(sim.Grid[prey].Position - p.Position + new Vector2(0.01f, 0));
                    Spawning.Projectile(sim, p.Position + dir * 14, dir * radius * 1.6f,
                        new Projectile { Kind = ProjectileKind.Bolt, Damage = damage, Life = 0.7f, Volley = volley, Shot = i });
                }
                break;
            }
        }
    }
}
