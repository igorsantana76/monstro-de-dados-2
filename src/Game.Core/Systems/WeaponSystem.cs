using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Weapons fire on their own; each behaviour is driven entirely by its JSON numbers.</summary>
public static class WeaponSystem
{
    public static float OrbitAngle(Simulation sim) => sim.Time * sim.Combat.OrbitSpeed;
    public static float OrbitRadius(Simulation sim, PowerSlot slot) => slot.Range * sim.Combat.RangeScale * RangeArea(sim);

    /// <summary>How much the area/size bonus reaches the weapon's range; full size stays for hitboxes.</summary>
    public static float RangeArea(Simulation sim) => 1 + (sim.Stats.Area - 1) * sim.Combat.AreaRangeScale;

    /// <summary>How many shots, blows, orbs or marks one attack has: the power's own, those of its cards and the hero's quantity.</summary>
    public static int Count(Simulation sim, PowerSlot slot) => slot.Def.Count + slot.More + (int)sim.Stats["count"];

    public static void Run(Simulation sim)
    {
        PlayerState p = sim.Player;
        Combat c = sim.Combat;
        Span<int> found = stackalloc int[96];
        Span<int> struck = stackalloc int[32];
        foreach (PowerSlot slot in p.Powers)
        {
            PowerDef def = slot.Def;
            float damage = slot.Damage * sim.Stats.Damage * (p.Overclock > 0 ? sim.Drops.OverclockDamage : 1);
            float area = sim.Stats.Area, range = slot.Range * c.RangeScale, spread = RangeArea(sim), longer = 1 + sim.Stats["duration"], faster = 1 + sim.Stats["projSpeed"];
            int count = Count(sim, slot);
            // Those that quantity added come after the power's own, and may hit for less.
            int own = count - p.Quantity;
            float Damage(int k) => k < own ? damage : damage * c.QuantityDamage;
            slot.Timer -= Simulation.StepSeconds;
            float cooldown = slot.Cooldown / sim.Stats.AttackSpeed;

            if (def.Behavior == "orbit")
            {
                for (int k = 0; k < count; k++)
                {
                    float a = OrbitAngle(sim) + k * MathF.Tau / count;
                    Vector2 orb = p.Position + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * OrbitRadius(sim, slot);
                    int hits = sim.Grid.Query(orb, c.OrbSize * slot.Of("size"), found);
                    for (int i = 0; i < hits; i++)
                    {
                        var item = sim.Grid[found[i]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.OrbitCooldown > 0) continue;
                        e.OrbitCooldown = cooldown;
                        Strike(sim, item.Entity, Damage(k), def.Id, slow: true);
                    }
                }
                continue;
            }
            if (slot.Spins > 0 && (slot.Swing -= Simulation.StepSeconds) <= 0)
            {
                // Each turn or echo goes a little further than the one before, and only for whoever was not reached yet.
                int turn = count - slot.Spins;
                float weapon = Damage(turn), every = cooldown / count, reach = range * spread * (1 + c.EchoGrow * turn);
                if (def.Behavior == "nova")
                {
                    Pulse(sim, slot, weapon, reach);
                    slot.Swing = MathF.Min(c.NovaEcho, every);
                }
                else
                {
                    Spin(sim, slot, weapon, reach);
                    if (slot == p.Powers[0] && slot.Spun) p.AttackAge = c.CleaveWindup; // the body turns again
                    // Many spins go faster, so that more of them never means fewer attacks.
                    (slot.Spun, slot.Swing) = (true, Math.Clamp(every, c.CleaveSpinFastest, c.CleaveSpinSeconds));
                }
                slot.Spins--;
            }
            if (slot.Timer > 0) continue;
            // Only an attack of several parts has to remember whom it struck.
            Volley? volley = count > 1 ? new Volley() : null;

            switch (def.Behavior)
            {
                case "cleave":
                    // The swing waits for someone to cut, and for the one before it to end.
                    if (slot.Spins > 0 || sim.Grid.Nearest(p.Position, range * spread, default) < 0) continue;
                    (slot.Spins, slot.Spun, slot.Swing, slot.Reached) = (count, false, c.CleaveWindup, new Volley());
                    break;
                case "arc":
                {
                    Vector2 aim = p.Facing;
                    float reach = range * spread;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = Toward(sim, volley, k, count, MathF.Max(c.ArcAimRange, reach), ref aim);
                        sim.Effect(EffectKind.Arc, p.Position, p.Position + dir * reach, reach, 0.18f);
                        int hits = sim.Grid.Query(p.Position, reach, found);
                        for (int i = 0; i < hits; i++)
                        {
                            var item = sim.Grid[found[i]];
                            Vector2 to = item.Position - p.Position;
                            if ((DetMath.Length(to) < 12 || Vector2.Dot(DetMath.Normalize(to), dir) > c.ArcWidth) && volley?.Takes(item.Entity, k) != false)
                                Strike(sim, item.Entity, Damage(k), def.Id);
                        }
                    }
                    break;
                }
                case "chain":
                {
                    Vector2 from = p.Position;
                    int jumps = 0;
                    float overload = slot.Of("size");
                    for (; jumps < Math.Min(count, struck.Length); jumps++)
                    {
                        float reach = jumps == 0 ? MathF.Min(range * spread, c.ChainReach) : c.ChainJumpRange;
                        int next = sim.Grid.Nearest(from, reach, struck[..jumps]);
                        if (next < 0) break;
                        var item = sim.Grid[next];
                        // A jump that would leave the hero's visible neighborhood is not taken.
                        if (DetMath.Distance(item.Position, p.Position) > c.ChainReach) break;
                        struck[jumps] = next;
                        sim.Effect(EffectKind.Bolt, from, item.Position, 1, 0.14f);
                        Strike(sim, item.Entity, Damage(jumps) * overload, def.Id);
                        from = item.Position;
                    }
                    if (jumps == 0) continue; // hold the shot until something is in range
                    break;
                }
                case "homing":
                {
                    if (sim.Grid.Nearest(p.Position, range, default) < 0) continue;
                    for (int k = 0; k < count; k++)
                    {
                        float a = k * MathF.Tau / count + sim.Time;
                        int prey = Prey(sim, volley, p.Position, range);
                        Spawning.Projectile(sim, p.Position, new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * c.HomingSpawnSpeed * faster,
                            new Projectile { Kind = ProjectileKind.Homing, Damage = Damage(k), Life = c.HomingLife * longer, Source = def, Volley = volley, Shot = k,
                                Target = prey >= 0 ? sim.Grid[prey].Entity : Entity.Null, Out = MathF.Max(120, range) });
                    }
                    break;
                }
                case "zone" or "vortex":
                {
                    bool hole = def.Behavior == "vortex";
                    float radius = range * area;
                    if (hole && sim.Grid.Nearest(p.Position, c.ZoneAimRange, default) < 0) continue;
                    Span<Vector2> laid = stackalloc Vector2[Math.Min(count, 32)];
                    for (int k = 0; k < laid.Length; k++)
                    {
                        laid[k] = Spot(sim, laid[..k], c.ZoneAimRange, radius * 2);
                        sim.AddZone(new Zone { Kind = hole ? ZoneKind.Vortex : ZoneKind.Glitch, Position = laid[k], Radius = radius, Damage = Damage(k), Volley = volley, Shot = k,
                            Life = (hole ? slot.Seconds : c.ZoneSeconds * slot.Of("seconds")) * longer, Pull = hole ? slot.Speed : 0 });
                    }
                    break;
                }
                case "mines":
                {
                    // One at his feet, the others around it, never one over another.
                    float radius = range * area, turn = sim.CombatRng.Range(0, MathF.Tau);
                    for (int k = 0; k < count; k++)
                        sim.AddZone(new Zone { Kind = ZoneKind.Mine, Position = k == 0 ? p.Position : p.Position + Ring(k, count, turn, radius * 2), Radius = radius,
                            Life = slot.Seconds * longer, Damage = Damage(k), Volley = volley, Shot = k });
                    break;
                }
                case "beam":
                {
                    if (sim.Grid.Nearest(p.Position, range, default) < 0) continue;
                    Vector2 aim = p.Facing;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = Toward(sim, volley, k, count, range, ref aim);
                        sim.Effect(EffectKind.Beam, p.Position, p.Position + dir * range, 5 * area, 0.22f);
                        for (int i = 0; i < sim.Grid.Count; i++)
                        {
                            var item = sim.Grid[i];
                            if (item.Body.Crossed(p.Position, dir, range, 4 * area) && volley?.Takes(item.Entity, k) != false)
                                Strike(sim, item.Entity, Damage(k), def.Id);
                        }
                    }
                    break;
                }
                case "boomerang" or "saw":
                {
                    bool saw = def.Behavior == "saw";
                    float sight = saw ? c.SawAimRange : range * spread;
                    if (sim.Grid.Nearest(p.Position, sight, default) < 0) continue;
                    Vector2 aim = p.Facing;
                    float speed = slot.Speed * faster, life = slot.Seconds * longer; // base flight time; its size comes from the Tamanho upgrades
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 dir = Toward(sim, volley, k, count, sight, ref aim);
                        Spawning.Projectile(sim, p.Position, dir * speed, new Projectile
                        {
                            Kind = saw ? ProjectileKind.Saw : ProjectileKind.Boomerang, Damage = Damage(k), Life = life, Source = def,
                            Volley = volley, Shot = k, Speed = speed, Out = life * c.BoomerangOut, Size = saw ? def.Range * area + 2 : c.BoomerangSize * area * slot.Of("size"),
                        });
                    }
                    break;
                }
                case "nova":
                    // One wave now, and one echo for each of the others.
                    if (slot.Spins > 0) continue;
                    slot.Reached = new Volley();
                    Pulse(sim, slot, damage, range * spread);
                    (slot.Spins, slot.Spun, slot.Swing) = (count - 1, true, MathF.Min(c.NovaEcho, cooldown / count));
                    break;
                case "trail":
                {
                    // Only a moving monster leaves a trail.
                    if (p.WalkTime <= 0 && p.RollTime <= 0) continue;
                    float radius = range * area;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 side = new(-p.Facing.Y, p.Facing.X);
                        sim.AddZone(new Zone { Kind = ZoneKind.Trail, Position = p.Position + side * ((k + 1) / 2 * radius * 2 * (k % 2 == 0 ? 1 : -1)),
                            Radius = radius, Life = slot.Seconds * longer, Damage = Damage(k), Volley = volley, Shot = k });
                    }
                    break;
                }
                case "rain":
                {
                    float wide = slot.Of("range"), radius = c.RainRadius * wide * area;
                    if (sim.Grid.Nearest(p.Position, range, default) < 0) continue;
                    int near = sim.Grid.Query(p.Position, range, found);
                    for (int k = 0; k < count; k++)
                    {
                        // One enemy for each pixel, drawn among those near; the pixels left over fall where there is nobody in particular.
                        Vector2 at = p.Position + new Vector2(sim.CombatRng.Range(-range, range), sim.CombatRng.Range(-range, range)) * 0.7f;
                        if (k < near)
                        {
                            int pick = sim.CombatRng.Range(k, near);
                            (found[k], found[pick]) = (found[pick], found[k]);
                            at = sim.Grid[found[k]].Position + new Vector2(sim.CombatRng.Range(-8f, 8f), sim.CombatRng.Range(-8f, 8f));
                        }
                        sim.AddZone(new Zone { Kind = ZoneKind.Rain, Position = at, Radius = radius, Life = slot.Seconds + k * 0.08f, Damage = Damage(k), Volley = volley, Shot = k });
                    }
                    break;
                }
                case "virus":
                {
                    int near = sim.Grid.Query(p.Position, range, found), infected = 0;
                    for (int i = 0; i < near && infected < count; i++)
                    {
                        var item = sim.Grid[found[i]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.Poison > 0) continue;
                        e.Poison = slot.Seconds * longer;
                        e.PoisonDamage = Damage(infected);
                        e.PoisonOwner = p.Index;
                        e.PoisonSpread = slot.Speed * area;
                        sim.Effect(EffectKind.Bolt, p.Position, item.Position, 1, 0.12f);
                        infected++;
                    }
                    if (infected == 0) continue;
                    break;
                }
                case "drone":
                {
                    if (sim.Grid.Nearest(p.Position, range, default) < 0) continue;
                    float speed = slot.Speed * faster;
                    for (int k = 0; k < count; k++)
                    {
                        Vector2 from = DronePosition(sim, k, count);
                        int prey = Prey(sim, volley, p.Position, range);
                        // Those with nobody left to shoot at shoot outwards.
                        Vector2 aim = DetMath.Normalize((prey >= 0 ? sim.Grid[prey].Position - from : from - p.Position) + new Vector2(0.01f, 0));
                        Spawning.Projectile(sim, from, aim * speed,
                            new Projectile { Kind = ProjectileKind.Bolt, Damage = Damage(k), Life = def.Seconds, Source = def, Volley = volley, Shot = k });
                    }
                    break;
                }
                case "compress":
                {
                    // Takes the toughest in reach and crushes a share of their maximum health.
                    int near = sim.Grid.Query(p.Position, range * spread, found);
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
                        bool big = e.Miniboss || sim.Content.Enemies[e.Type].IsBig;
                        sim.Effect(EffectKind.Warning, item.Position, item.Position, item.Radius + 5, 0.25f);
                        Strike(sim, item.Entity, Damage(k) + e.MaxHp * slot.Speed * (big ? c.CompressBossFactor : 1) * (k < own ? 1 : c.QuantityDamage), def.Id);
                    }
                    break;
                }
            }
            slot.Timer = cooldown;
            if (slot == p.Powers[0]) p.AttackAge = 0;
            // Processador Duplo: the same attack again almost at once.
            if (sim.Stats["doubleAttack"] > 0 && sim.CombatRng.NextFloat() < sim.Stats["doubleAttack"]) slot.Timer = c.DoubleAttackDelay;
        }
    }

    /// <summary>The directions of one attack that found nobody share the circle evenly.</summary>
    private static Vector2 Around(Vector2 aim, int k, int count) => k == 0 ? aim : Vector2.Transform(aim, Matrix3x2.CreateRotation(k * MathF.Tau / count));

    /// <summary>The closest enemy that no other part of this attack goes for or struck, or -1.</summary>
    public static int Prey(Simulation sim, Volley? volley, Vector2 from, float range)
    {
        if (volley is null) return sim.Grid.Nearest(from, range, default);
        int best = -1;
        float nearest = range * range;
        for (int i = 0; i < sim.Grid.Count; i++)
        {
            var item = sim.Grid[i];
            float far = item.Body.FarSquared(from);
            if (far >= nearest || !volley.Free(item.Entity)) continue;
            (best, nearest) = (i, far);
        }
        if (best >= 0) volley.Aim(sim.Grid[best].Entity);
        return best;
    }

    /// <summary>Where one part of an attack goes: to an enemy of its own or, with none left, elsewhere around the first.</summary>
    private static Vector2 Toward(Simulation sim, Volley? volley, int k, int count, float range, ref Vector2 aim)
    {
        int prey = Prey(sim, volley, sim.Player.Position, range);
        if (prey < 0) return Around(aim, k, count);
        Vector2 dir = DetMath.Normalize(sim.Grid[prey].Position - sim.Player.Position + new Vector2(0.01f, 0));
        if (k == 0) aim = dir;
        return dir;
    }

    /// <summary>A place on the closest enemy that is clear of the ones already laid; with none, one beside them.</summary>
    private static Vector2 Spot(Simulation sim, ReadOnlySpan<Vector2> laid, float range, float apart)
    {
        static bool Clear(ReadOnlySpan<Vector2> laid, Vector2 at, float apart)
        {
            foreach (Vector2 other in laid) if (Vector2.DistanceSquared(at, other) < apart * apart * 0.98f) return false;
            return true;
        }
        Vector2 from = sim.Player.Position;
        int best = -1;
        float nearest = range * range;
        for (int i = 0; i < sim.Grid.Count; i++)
        {
            float far = sim.Grid[i].Body.FarSquared(from);
            if (far >= nearest || !Clear(laid, sim.Grid[i].Position, apart)) continue;
            (best, nearest) = (i, far);
        }
        if (best >= 0) return sim.Grid[best].Position;
        if (laid.Length == 0) return from;
        for (int ring = 1; ring < 4; ring++)
            for (int i = 0; i < ring * 6; i++)
            {
                float a = i * MathF.Tau / (ring * 6);
                Vector2 at = laid[0] + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * apart * ring;
                if (Clear(laid, at, apart)) return at;
            }
        return laid[0];
    }

    /// <summary>Places around a middle one, on as many circles as they need to stay apart.</summary>
    private static Vector2 Ring(int k, int count, float turn, float apart)
    {
        int ring = 1, before = 1;
        while (k >= before + ring * 6) before += 6 * ring++;
        float a = turn + (k - before) * MathF.Tau / Math.Min(ring * 6, count - before);
        return new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * apart * ring;
    }

    /// <summary>One wave of the firewall, which pushes whoever it reaches.</summary>
    private static void Pulse(Simulation sim, PowerSlot slot, float damage, float reach)
    {
        PlayerState p = sim.Player;
        sim.Effect(EffectKind.Blast, p.Position, p.Position, reach, 0.3f);
        Span<int> found = stackalloc int[96];
        int hits = sim.Grid.Query(p.Position, reach, found);
        for (int i = 0; i < hits; i++)
        {
            var item = sim.Grid[found[i]];
            if (!slot.Reached.Takes(item.Entity, slot.Spins)) continue;
            Strike(sim, item.Entity, damage, slot.Def.Id);
            ref Position at = ref sim.World.Get<Position>(item.Entity);
            Vector2 away = at.Value - p.Position;
            if (away != Vector2.Zero && sim.World.Get<Enemy>(item.Entity).Miniboss == false)
                at.Value = sim.Map.Move(at.Value, DetMath.Normalize(away) * sim.Combat.NovaPush * slot.Of("push") * (1 + sim.Stats["knockback"]), 4);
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
            if (!slot.Reached.Takes(item.Entity, slot.Spins)) continue;
            bool blade = item.Body.Rim(p.Position) > reach * c.CleaveHandle;
            Strike(sim, item.Entity, blade ? damage : damage * c.CleaveHandleDamage, def.Id);
            if (!blade) continue;
            ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
            if (e.Cuts == 0) e.CutTick = c.CutTick;
            e.Cuts = Math.Min(c.CutMax, e.Cuts + 1);
            e.CutTime = def.Seconds * (1 + sim.Stats["duration"]);
            (e.CutDamage, e.CutOwner) = (weapon * slot.Speed, p.Index);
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
                    if (DetMath.Length(to) < 4 || sim.World.Get<Enemy>(item.Entity).Miniboss) continue;
                    ref Position at = ref sim.World.Get<Position>(item.Entity);
                    at.Value = sim.Map.Move(at.Value, DetMath.Normalize(to) * zone.Pull * Simulation.StepSeconds, 4);
                }
            }
            switch (zone.Kind)
            {
                case ZoneKind.Glitch or ZoneKind.Trail or ZoneKind.Vortex:
                    if (zone.Tick <= 0)
                    {
                        zone.Tick = c.ZoneTick;
                        int hits = sim.Grid.Query(zone.Position, zone.Radius, found);
                        for (int k = 0; k < hits; k++)
                            if (zone.Volley?.Takes(sim.Grid[found[k]].Entity, zone.Shot, sim.TotalTime, c.ZoneTick) != false) Strike(sim, sim.Grid[found[k]].Entity, zone.Damage, source);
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
        for (int k = 0; k < hits; k++)
            if (zone.Volley?.Takes(sim.Grid[found[k]].Entity, zone.Shot) != false) Strike(sim, sim.Grid[found[k]].Entity, zone.Damage, source);
    }

    private static string SourceOf(ZoneKind kind) => kind switch
    {
        ZoneKind.Glitch => "glitch_zone", ZoneKind.Trail => "trail", ZoneKind.Vortex => "cache_hole",
        ZoneKind.Mine => "mines", ZoneKind.Rain => "rain", _ => "ult",
    };

    public static Vector2 DronePosition(Simulation sim, int index, int count)
    {
        float a = sim.Time * 1.4f + index * MathF.Tau / Math.Max(1, count);
        return sim.Player.Position + new Vector2(DetMath.Cos(a) * 20, DetMath.Sin(a) * 12 - 10);
    }

    public static void Strike(Simulation sim, Arch.Core.Entity target, float damage, string source, bool slow = false)
    {
        sim.AddHit(target, damage, sim.Stats["freeze"] > 0 && sim.CombatRng.NextFloat() < sim.Stats["freeze"], slow, source);
        // Cabo Desencapado: a spark that jumps to one neighbour.
        if (sim.Stats["shock"] <= 0 || sim.CombatRng.NextFloat() >= sim.Stats["shock"] || !sim.World.IsAlive(target)) return;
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
