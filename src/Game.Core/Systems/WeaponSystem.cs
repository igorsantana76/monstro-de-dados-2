using System.Numerics;

namespace Game.Core.Systems;

/// <summary>Weapons fire on their own; each behaviour is driven entirely by its JSON numbers.</summary>
public static class WeaponSystem
{
    public static float OrbitAngle(Simulation sim) => sim.Time * sim.Combat.OrbitSpeed;
    public static float OrbitRadius(Simulation sim, PowerDef def) => def.Range * sim.Stats.Area;

    /// <summary>How many shots, blows, orbs or marks one attack has: the power's own plus the hero's quantity.</summary>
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
            // Those that quantity added come after the power's own, and may hit for less.
            int own = count - p.Quantity;
            float Damage(int k) => k < own ? damage : damage * c.QuantityDamage;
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
                        Strike(sim, item.Entity, Damage(k), def.Id, slow: true);
                    }
                }
                continue;
            }
            if (slot.Spins > 0 && (slot.Swing -= Simulation.StepSeconds) <= 0)
            {
                float weapon = Damage(count - slot.Spins), every = def.Cooldown / sim.Stats.AttackSpeed / count;
                if (def.Behavior == "nova")
                {
                    Pulse(sim, def, weapon, def.Range * area, push: slot.Spins == 1);
                    slot.Swing = MathF.Min(c.NovaEcho, every);
                }
                else
                {
                    Spin(sim, slot, weapon, def.Range * area);
                    if (slot == p.Powers[0] && slot.Spun) p.AttackAge = c.CleaveWindup; // the body turns again
                    // Many spins go faster, so that more of them never means fewer attacks.
                    (slot.Spun, slot.Swing) = (true, Math.Clamp(every, c.CleaveSpinFastest, c.CleaveSpinSeconds));
                }
                slot.Spins--;
            }
            if (slot.Timer > 0) continue;
            float cooldown = def.Cooldown / sim.Stats.AttackSpeed;

            switch (def.Behavior)
            {
                case "cleave":
                    // The swing waits for someone to cut, and for the one before it to end.
                    if (slot.Spins > 0 || sim.Grid.Nearest(p.Position, def.Range * area, default) < 0) continue;
                    (slot.Spins, slot.Spun, slot.Swing) = (count, false, c.CleaveWindup);
                    break;
                case "arc":
                {
                    int nearest = sim.Grid.Nearest(p.Position, c.ArcAimRange, default);
                    Vector2 aim = nearest >= 0 ? Vector2.Normalize(sim.Grid[nearest].Position - p.Position + new Vector2(0.01f, 0)) : p.Facing;
                    float reach = def.Range * area;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = Around(aim, k, count);
                        sim.Effect(EffectKind.Arc, p.Position, p.Position + dir * reach, reach, 0.18f);
                        int hits = sim.Grid.Query(p.Position, reach, found);
                        for (int i = 0; i < hits; i++)
                        {
                            var item = sim.Grid[found[i]];
                            Vector2 to = item.Position - p.Position;
                            if (to.Length() < 12 || Vector2.Dot(Vector2.Normalize(to), dir) > c.ArcWidth) Strike(sim, item.Entity, Damage(k), def.Id);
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
                        Strike(sim, item.Entity, Damage(jumps), def.Id);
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
                            new Projectile { Kind = ProjectileKind.Homing, Damage = Damage(k), Life = c.HomingLife * (1 + sim.Stats["duration"]), Source = slot.Def });
                    }
                    break;
                }
                case "zone":
                {
                    int aimed = 0;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 at = Another(sim, struck, ref aimed, c.ZoneAimRange, 14 * k) ?? p.Position;
                        sim.AddZone(new Zone { Position = at, Radius = def.Range * area, Life = c.ZoneSeconds * (1 + sim.Stats["duration"]), Damage = Damage(k) });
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
                        Vector2 dir = Around(aim, k, count);
                        sim.Effect(EffectKind.Beam, p.Position, p.Position + dir * def.Range, 5 * area, 0.22f);
                        for (int i = 0; i < sim.Grid.Count; i++)
                        {
                            var item = sim.Grid[i];
                            Vector2 to = item.Position - p.Position;
                            float along = Vector2.Dot(to, dir);
                            if (along > 0 && along < def.Range && (to - dir * along).Length() < item.Radius + 4 * area)
                                Strike(sim, item.Entity, Damage(k), def.Id);
                        }
                    }
                    break;
                }
                case "boomerang" or "saw":
                {
                    int nearest = sim.Grid.Nearest(p.Position, def.Range, default);
                    if (nearest < 0) continue;
                    Vector2 aim = Vector2.Normalize(sim.Grid[nearest].Position - p.Position + new Vector2(0.01f, 0));
                    bool saw = def.Behavior == "saw";
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = Around(aim, k, count);
                        Spawning.Projectile(sim, p.Position, dir * def.Speed * (1 + sim.Stats["projSpeed"]), new Projectile
                        {
                            Kind = saw ? ProjectileKind.Saw : ProjectileKind.Boomerang, Damage = Damage(k),
                            Life = def.Seconds * (saw ? 1 + sim.Stats["duration"] : 1), Source = slot.Def,
                        });
                    }
                    break;
                }
                case "nova":
                    // One wave now, and one echo for each of the others.
                    if (slot.Spins > 0) continue;
                    Pulse(sim, def, damage, def.Range * area, push: count == 1);
                    (slot.Spins, slot.Spun, slot.Swing) = (count - 1, true, MathF.Min(c.NovaEcho, cooldown / count));
                    break;
                case "trail":
                {
                    // Only a moving monster leaves a trail.
                    if (p.WalkTime <= 0 && p.RollTime <= 0) continue;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 side = new(-p.Facing.Y, p.Facing.X);
                        sim.AddZone(new Zone { Kind = ZoneKind.Trail, Position = p.Position + side * ((k + 1) / 2 * 12 * (k % 2 == 0 ? 1 : -1)),
                            Radius = def.Range * area, Life = def.Seconds * (1 + sim.Stats["duration"]), Damage = Damage(k) });
                    }
                    break;
                }
                case "rain":
                {
                    if (sim.Grid.Nearest(p.Position, def.Range, default) < 0) continue;
                    int near = sim.Grid.Query(p.Position, def.Range, found);
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 at = near > 0 ? sim.Grid[found[sim.Rng.Range(0, near)]].Position : p.Position;
                        at += new Vector2(sim.Rng.Range(-12f, 12f), sim.Rng.Range(-12f, 12f));
                        sim.AddZone(new Zone { Kind = ZoneKind.Rain, Position = at, Radius = c.RainRadius * area,
                            Life = def.Seconds + k * 0.08f, Damage = Damage(k) });
                    }
                    break;
                }
                case "vortex" or "mines":
                {
                    bool mine = def.Behavior == "mines";
                    int aimed = 0;
                    if (!mine && sim.Grid.Nearest(p.Position, c.ZoneAimRange, default) < 0) continue;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 at = mine ? p.Position : Another(sim, struck, ref aimed, c.ZoneAimRange, 30) ?? p.Position;
                        if (mine && k > 0) at += new Vector2(sim.Rng.Range(-30f, 30f), sim.Rng.Range(-30f, 30f));
                        sim.AddZone(new Zone { Kind = mine ? ZoneKind.Mine : ZoneKind.Vortex, Position = at, Radius = def.Range * area,
                            Life = def.Seconds * (1 + sim.Stats["duration"]), Damage = Damage(k), Pull = mine ? 0 : def.Speed });
                    }
                    break;
                }
                case "virus":
                {
                    int near = sim.Grid.Query(p.Position, def.Range, found), infected = 0;
                    for (int i = 0; i < near && infected < count; i++)
                    {
                        var item = sim.Grid[found[i]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.Poison > 0) continue;
                        e.Poison = def.Seconds * (1 + sim.Stats["duration"]);
                        e.PoisonDamage = Damage(infected);
                        e.PoisonOwner = p.Index;
                        e.PoisonSpread = def.Speed * area;
                        sim.Effect(EffectKind.Bolt, p.Position, item.Position, 1, 0.12f);
                        infected++;
                    }
                    if (infected == 0) continue;
                    break;
                }
                case "drone":
                {
                    int nearest = sim.Grid.Nearest(p.Position, def.Range, default);
                    if (nearest < 0) continue;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 from = DronePosition(sim, k, count);
                        Vector2 aim = Vector2.Normalize(sim.Grid[nearest].Position - from + new Vector2(0.01f, 0));
                        Spawning.Projectile(sim, from, aim * def.Speed * (1 + sim.Stats["projSpeed"]),
                            new Projectile { Kind = ProjectileKind.Bolt, Damage = Damage(k), Life = def.Seconds, Source = slot.Def });
                    }
                    break;
                }
                case "compress":
                {
                    // Takes the toughest in reach and crushes a share of their maximum health.
                    int near = sim.Grid.Query(p.Position, def.Range * area, found);
                    if (near == 0) continue;
                    Span<bool> used = stackalloc bool[96];
                    for (int k = 0; k < count; k++)
                    {
                        int best = -1;
                        float most = 0;
                        for (int i = 0; i < near; i++)
                        {
                            float hp = sim.World.Get<Enemy>(sim.Grid[found[i]].Entity).Hp;
                            if (!used[i] && hp > most) (best, most) = (i, hp);
                        }
                        if (best < 0) break;
                        used[best] = true;
                        var item = sim.Grid[found[best]];
                        Enemy e = sim.World.Get<Enemy>(item.Entity);
                        bool big = e.Miniboss || sim.Content.Enemies[e.Type].Behavior == "boss";
                        sim.Effect(EffectKind.Warning, item.Position, item.Position, item.Radius + 5, 0.25f);
                        Strike(sim, item.Entity, Damage(k) + e.MaxHp * def.Speed * (big ? c.CompressBossFactor : 1) * (k < own ? 1 : c.QuantityDamage), def.Id);
                    }
                    break;
                }
            }
            slot.Timer = cooldown;
            if (slot == p.Powers[0]) p.AttackAge = 0;
            // Processador Duplo: the same attack again almost at once.
            if (sim.Stats["doubleAttack"] > 0 && sim.Rng.NextFloat() < sim.Stats["doubleAttack"]) slot.Timer = c.DoubleAttackDelay;
        }
    }

    /// <summary>The directions of one attack share the circle evenly: two are front and back.</summary>
    private static Vector2 Around(Vector2 aim, int k, int count) => k == 0 ? aim : Vector2.Transform(aim, Matrix3x2.CreateRotation(k * MathF.Tau / count));

    /// <summary>The closest enemy that this attack has not marked yet. With none left, a spot near the closest one; with nobody at all, nothing.</summary>
    private static Vector2? Another(Simulation sim, Span<int> marked, ref int count, float range, float spread)
    {
        Vector2 from = sim.Player.Position;
        int next = count < marked.Length ? sim.Grid.Nearest(from, range, marked[..count]) : -1;
        if (next >= 0) { marked[count++] = next; return sim.Grid[next].Position; }
        next = sim.Grid.Nearest(from, range, default);
        if (next < 0) return spread > 0 ? from + new Vector2(sim.Rng.Range(-spread, spread), sim.Rng.Range(-spread, spread)) : null;
        return sim.Grid[next].Position + new Vector2(sim.Rng.Range(-spread, spread), sim.Rng.Range(-spread, spread));
    }

    /// <summary>One wave of the firewall. Only the last one pushes, or the others would find nobody.</summary>
    private static void Pulse(Simulation sim, PowerDef def, float damage, float reach, bool push)
    {
        PlayerState p = sim.Player;
        sim.Effect(EffectKind.Blast, p.Position, p.Position, reach, 0.3f);
        Span<int> found = stackalloc int[96];
        int hits = sim.Grid.Query(p.Position, reach, found);
        for (int i = 0; i < hits; i++)
        {
            var item = sim.Grid[found[i]];
            Strike(sim, item.Entity, damage, def.Id);
            if (!push) continue;
            ref Position at = ref sim.World.Get<Position>(item.Entity);
            Vector2 away = at.Value - p.Position;
            if (away != Vector2.Zero && sim.World.Get<Enemy>(item.Entity).Miniboss == false)
                at.Value = sim.Map.Move(at.Value, Vector2.Normalize(away) * sim.Combat.NovaPush * (1 + sim.Stats["knockback"]), 4);
        }
    }

    /// <summary>One turn of the axe: the blade at the rim cuts, the handle inside only hits.</summary>
    private static void Spin(Simulation sim, PowerSlot slot, float weapon, float reach)
    {
        PlayerState p = sim.Player;
        Combat c = sim.Combat;
        PowerDef def = slot.Def;
        float damage = weapon * (slot.Spun ? c.CleaveExtraSpin : 1);
        sim.Effect(EffectKind.Cleave, p.Position, p.Position, reach, 0.44f);
        Span<int> found = stackalloc int[96];
        int hits = sim.Grid.Query(p.Position, reach, found);
        for (int i = 0; i < hits; i++)
        {
            var item = sim.Grid[found[i]];
            bool blade = Vector2.Distance(item.Position, p.Position) + item.Radius > reach * c.CleaveHandle;
            Strike(sim, item.Entity, blade ? damage : damage * c.CleaveHandleDamage, def.Id);
            if (!blade) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
            if (e.Cuts == 0) e.CutTick = c.CutTick;
            e.Cuts = Math.Min(c.CutMax, e.Cuts + 1);
            e.CutTime = def.Seconds * (1 + sim.Stats["duration"]);
            (e.CutDamage, e.CutOwner) = (weapon * def.Speed, p.Index);
        }
    }

    /// <summary>What everyone left on the ground.</summary>
    public static void RunZones(Simulation sim)
    {
        Combat c = sim.Combat;
        Span<int> found = stackalloc int[96];
        for (int i = sim.Zones.Count - 1; i >= 0; i--)
        {
            Zone zone = sim.Zones[i];
            sim.Use(zone.Owner);
            zone.Life -= Simulation.StepSeconds;
            zone.Tick -= Simulation.StepSeconds;
            string source = SourceOf(zone.Kind);
            bool remove = zone.Life <= 0;
            if (zone.Pull > 0)
            {
                int caught = sim.Grid.Query(zone.Position, zone.Radius * 1.6f, found);
                for (int k = 0; k < caught; k++)
                {
                    var item = sim.Grid[found[k]];
                    Vector2 to = zone.Position - item.Position;
                    if (to.Length() < 4 || sim.World.Get<Enemy>(item.Entity).Miniboss) continue;
                    ref Position at = ref sim.World.Get<Position>(item.Entity);
                    at.Value = sim.Map.Move(at.Value, Vector2.Normalize(to) * zone.Pull * Simulation.StepSeconds, 4);
                }
            }
            switch (zone.Kind)
            {
                case ZoneKind.Glitch or ZoneKind.Trail or ZoneKind.Vortex:
                    if (zone.Tick <= 0)
                    {
                        zone.Tick = c.ZoneTick;
                        int hits = sim.Grid.Query(zone.Position, zone.Radius, found);
                        for (int k = 0; k < hits; k++) Strike(sim, sim.Grid[found[k]].Entity, zone.Damage, source);
                    }
                    break;
                case ZoneKind.Mine:
                    if (sim.Grid.Query(zone.Position, c.MineTrigger, found) > 0) { Burst(sim, zone, source, found); remove = true; }
                    break;
                default: // rain, meteor and the end of a singularity land once, when their time runs out
                    if (remove) Burst(sim, zone, source, found);
                    break;
            }
            if (remove) sim.Zones.RemoveAt(i);
            else sim.Zones[i] = zone;
        }
    }

    private static void Burst(Simulation sim, in Zone zone, string source, Span<int> found)
    {
        sim.Effect(EffectKind.Blast, zone.Position, zone.Position, zone.Radius, 0.25f);
        int hits = sim.Grid.Query(zone.Position, zone.Radius, found);
        for (int k = 0; k < hits; k++) Strike(sim, sim.Grid[found[k]].Entity, zone.Damage, source);
    }

    private static string SourceOf(ZoneKind kind) => kind switch
    {
        ZoneKind.Glitch => "glitch_zone", ZoneKind.Trail => "trail", ZoneKind.Vortex => "cache_hole",
        ZoneKind.Mine => "mines", ZoneKind.Rain => "rain", _ => "ult",
    };

    public static Vector2 DronePosition(Simulation sim, int index, int count)
    {
        float a = sim.Time * 1.4f + index * MathF.Tau / Math.Max(1, count);
        return sim.Player.Position + new Vector2(MathF.Cos(a) * 20, MathF.Sin(a) * 12 - 10);
    }

    public static void Strike(Simulation sim, Arch.Core.Entity target, float damage, string source, bool slow = false)
    {
        sim.AddHit(target, damage, sim.Stats["freeze"] > 0 && sim.Rng.NextFloat() < sim.Stats["freeze"], slow, source);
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
            sim.AddHit(other.Entity, damage * sim.Combat.SparkDamage, false, false, source);
            return;
        }
    }
}
