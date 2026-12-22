using System.Numerics;

namespace Game.Core.Systems;

/// <summary>Weapons fire on their own; each behaviour is driven entirely by its JSON numbers.</summary>
public static class WeaponSystem
{
    public static float OrbitAngle(Simulation sim) => sim.Time * sim.Combat.OrbitSpeed;
    public static float OrbitRadius(Simulation sim, PowerDef def) => def.Range * sim.Stats.Area;

    public static int Count(Simulation sim, PowerSlot slot)
    {
        int count = slot.Def.Count + (int)sim.Stats["count"];
        if (slot.Def.CountEvery > 0) count += (slot.Level - 1) / (slot.Def.CountEvery * 2);
        return count;
    }

    public static void Run(Simulation sim)
    {
        PlayerState p = sim.Player;
        Combat c = sim.Combat;
        Span<int> found = stackalloc int[96];
        Span<int> struck = stackalloc int[32];
        foreach (PowerSlot slot in p.Powers)
        {
            PowerDef def = slot.Def;
            float damage = (def.Damage + def.DamagePerLevel * (slot.Level - 1)) * sim.Stats.Damage * (p.Overclock > 0 ? sim.Drops.OverclockDamage : 1);
            float area = sim.Stats.Area;
            int count = Count(sim, slot);
            slot.Timer -= Simulation.StepSeconds;

            if (def.Behavior == "orbit")
            {
                for (int k = 0; k < count; k++)
                {
                    float a = OrbitAngle(sim) + k * MathF.Tau / count;
                    Vector2 orb = p.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * OrbitRadius(sim, def);
                    int hits = sim.Grid.Query(orb, c.OrbSize, found);
                    for (int i = 0; i < hits; i++)
                    {
                        var item = sim.Grid[found[i]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.OrbitCooldown > 0) continue;
                        e.OrbitCooldown = def.Cooldown / sim.Stats.AttackSpeed;
                        Strike(sim, item.Entity, damage, slow: true);
                    }
                }
                continue;
            }
            if (slot.Timer > 0) continue;
            float cooldown = def.Cooldown / sim.Stats.AttackSpeed;

            switch (def.Behavior)
            {
                case "arc":
                {
                    int nearest = sim.Grid.Nearest(p.Position, c.ArcAimRange, default);
                    Vector2 aim = nearest >= 0 ? Vector2.Normalize(sim.Grid[nearest].Position - p.Position + new Vector2(0.01f, 0)) : p.Facing;
                    float reach = def.Range * area;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = k % 2 == 0 ? aim : -aim;
                        sim.Effect(EffectKind.Arc, p.Position, p.Position + dir * reach, reach, 0.18f);
                        int hits = sim.Grid.Query(p.Position, reach, found);
                        for (int i = 0; i < hits; i++)
                        {
                            var item = sim.Grid[found[i]];
                            Vector2 to = item.Position - p.Position;
                            if (to.Length() < 12 || Vector2.Dot(Vector2.Normalize(to), dir) > c.ArcWidth) Strike(sim, item.Entity, damage);
                        }
                    }
                    break;
                }
                case "chain":
                {
                    Vector2 from = p.Position;
                    int jumps = 0;
                    for (; jumps < Math.Min(count, struck.Length); jumps++)
                    {
                        int next = sim.Grid.Nearest(from, jumps == 0 ? def.Range * area : c.ChainJumpRange * area, struck[..jumps]);
                        if (next < 0) break;
                        struck[jumps] = next;
                        var item = sim.Grid[next];
                        sim.Effect(EffectKind.Bolt, from, item.Position, 1, 0.14f);
                        Strike(sim, item.Entity, damage);
                        from = item.Position;
                    }
                    if (jumps == 0) continue; // hold the shot until something is in range
                    break;
                }
                case "homing":
                {
                    if (sim.Grid.Nearest(p.Position, def.Range, default) < 0) continue;
                    for (int k = 0; k < count; k++)
                    {
                        float a = k * MathF.Tau / count + sim.Time;
                        Spawning.Projectile(sim, p.Position, new Vector2(MathF.Cos(a), MathF.Sin(a)) * c.HomingSpawnSpeed * (1 + sim.Stats["projSpeed"]),
                            new Projectile { Kind = ProjectileKind.Homing, Damage = damage, Life = c.HomingLife * (1 + sim.Stats["duration"]) });
                    }
                    break;
                }
                case "zone":
                {
                    for (int k = 0; k < count; k++)
                    {
                        int nearest = sim.Grid.Nearest(p.Position, c.ZoneAimRange, default);
                        Vector2 at = nearest >= 0 ? sim.Grid[nearest].Position : p.Position;
                        at += new Vector2(sim.Rng.Range(-14f, 14f), sim.Rng.Range(-14f, 14f)) * k;
                        sim.Zones.Add(new Zone { Position = at, Radius = def.Range * area, Life = c.ZoneSeconds * (1 + sim.Stats["duration"]), Damage = damage });
                    }
                    break;
                }
                case "beam":
                {
                    int nearest = sim.Grid.Nearest(p.Position, def.Range, default);
                    if (nearest < 0) continue;
                    Vector2 aim = Vector2.Normalize(sim.Grid[nearest].Position - p.Position + new Vector2(0.01f, 0));
                    for (int k = 0; k < count; k++)
                    {
                        float a = k * MathF.Tau / count;
                        Vector2 dir = Vector2.Transform(aim, Matrix3x2.CreateRotation(a));
                        sim.Effect(EffectKind.Beam, p.Position, p.Position + dir * def.Range, 5 * area, 0.22f);
                        for (int i = 0; i < sim.Grid.Count; i++)
                        {
                            var item = sim.Grid[i];
                            Vector2 to = item.Position - p.Position;
                            float along = Vector2.Dot(to, dir);
                            if (along > 0 && along < def.Range && (to - dir * along).Length() < item.Radius + 4 * area)
                                Strike(sim, item.Entity, damage);
                        }
                    }
                    break;
                }
            }
            slot.Timer = cooldown;
            // Processador Duplo: the same attack again almost at once.
            if (sim.Stats["doubleAttack"] > 0 && sim.Rng.NextFloat() < sim.Stats["doubleAttack"]) slot.Timer = c.DoubleAttackDelay;
        }

        for (int i = sim.Zones.Count - 1; i >= 0; i--)
        {
            Zone zone = sim.Zones[i];
            zone.Life -= Simulation.StepSeconds;
            zone.Tick -= Simulation.StepSeconds;
            if (zone.Tick <= 0)
            {
                zone.Tick = c.ZoneTick;
                int hits = sim.Grid.Query(zone.Position, zone.Radius, found);
                for (int k = 0; k < hits; k++) Strike(sim, sim.Grid[found[k]].Entity, zone.Damage);
            }
            if (zone.Life <= 0) sim.Zones.RemoveAt(i);
            else sim.Zones[i] = zone;
        }
    }

    public static void Strike(Simulation sim, Arch.Core.Entity target, float damage, bool slow = false)
    {
        sim.Hits.Add(new Hit(target, damage, sim.Stats["freeze"] > 0 && sim.Rng.NextFloat() < sim.Stats["freeze"], slow));
        // Cabo Desencapado: a spark that jumps to one neighbour.
        if (sim.Stats["shock"] <= 0 || sim.Rng.NextFloat() >= sim.Stats["shock"] || !sim.World.IsAlive(target)) return;
        Vector2 from = sim.World.Get<Position>(target).Value;
        Span<int> near = stackalloc int[2];
        int count = sim.Grid.Query(from, sim.Combat.SparkRange, near);
        for (int i = 0; i < count; i++)
        {
            var other = sim.Grid[near[i]];
            if (other.Entity == target) continue;
            sim.Effect(EffectKind.Bolt, from, other.Position, 1, 0.12f);
            sim.Hits.Add(new Hit(other.Entity, damage * sim.Combat.SparkDamage, false, false));
            return;
        }
    }
}
