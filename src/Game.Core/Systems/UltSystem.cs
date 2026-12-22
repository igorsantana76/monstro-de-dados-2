using System.Numerics;

namespace Game.Core.Systems;

/// <summary>The monster's special power: charges over time and with kills, and grows with the run's level.</summary>
public static class UltSystem
{
    public static float Damage(Simulation sim) => (sim.Ult.Damage + sim.Ult.DamagePerRank * (sim.Player.UltRank - 1)) * sim.Stats.Damage;
    public static int Count(Simulation sim) => sim.Ult.Count + sim.Ult.CountPerRank * (sim.Player.UltRank - 1);
    public static bool Ready(Simulation sim) => sim.Player.UltRank > 0 && sim.Player.UltCooldown <= 0 && sim.Player.UltTime <= 0;

    public static void Cast(Simulation sim)
    {
        if (!Ready(sim)) return;
        PlayerState p = sim.Player;
        UltDef ult = sim.Ult;
        p.UltCooldown = ult.Cooldown;
        p.UltTime = ult.Seconds * (1 + sim.Stats["duration"]);
        p.UltTick = 0;
        p.UltAge = 0;
        p.Invulnerable = MathF.Max(p.Invulnerable, 0.6f);
        float radius = ult.Radius * sim.Stats.Area, damage = Damage(sim);
        Span<int> found = stackalloc int[128];
        int near = sim.Grid.Query(p.Position, 140, found);
        switch (ult.Kind)
        {
            case "meteor":
                for (int i = 0; i < Count(sim); i++)
                {
                    Vector2 at = near > 0 ? sim.Grid[found[sim.Rng.Range(0, near)]].Position
                        : p.Position + new Vector2(sim.Rng.Range(-70f, 70f), sim.Rng.Range(-90f, 90f));
                    sim.Zones.Add(new Zone { Kind = ZoneKind.Meteor, Position = at, Radius = radius, Damage = damage,
                        Life = 0.3f + ult.Seconds * i / Count(sim) });
                }
                break;
            case "blizzard":
            {
                int hits = sim.Grid.Query(p.Position, radius, found);
                for (int i = 0; i < hits; i++) sim.World.Get<Enemy>(sim.Grid[found[i]].Entity).Freeze = p.UltTime;
                break;
            }
            case "singularity":
                p.UltAt = near > 0 ? sim.Grid[found[0]].Position : p.Position;
                sim.Zones.Add(new Zone { Kind = ZoneKind.Singularity, Position = p.UltAt, Radius = radius, Damage = damage,
                    Life = p.UltTime, Pull = 90 });
                PickupSystem.PullAll(sim);
                break;
        }
        sim.Messages.Add("ultCast");
    }

    public static void Run(Simulation sim)
    {
        PlayerState p = sim.Player;
        const float dt = Simulation.StepSeconds;
        p.UltCooldown = MathF.Max(0, p.UltCooldown - dt);
        if (p.UltTime <= 0) return;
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
                for (int i = 0; i < Count(sim) && near > 0; i++)
                {
                    var item = sim.Grid[found[sim.Rng.Range(0, near)]];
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
                    Vector2 at = p.Position + new Vector2(sim.Rng.Range(-radius, radius), sim.Rng.Range(-radius, radius));
                    sim.Effect(EffectKind.Spark, at, at + new Vector2(6, 10), 1, 0.3f);
                }
                int hits = sim.Grid.Query(p.Position, radius, found);
                for (int i = 0; i < hits; i++) WeaponSystem.Strike(sim, sim.Grid[found[i]].Entity, damage, "ult", slow: true);
                break;
            }
            case "swarm":
            {
                p.UltTick = 0.25f;
                for (int i = 0; i < Count(sim); i++)
                {
                    float a = sim.Time * 3 + i * MathF.Tau / Count(sim);
                    var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    Spawning.Projectile(sim, p.Position + dir * 14, dir * radius * 1.6f,
                        new Projectile { Kind = ProjectileKind.Bolt, Damage = damage, Life = 0.7f });
                }
                break;
            }
        }
    }
}
