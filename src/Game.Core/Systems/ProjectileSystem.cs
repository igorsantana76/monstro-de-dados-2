using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

public static class ProjectileSystem
{
    public static readonly QueryDescription Projectiles = new QueryDescription().WithAll<Position, PreviousPosition, Velocity, Projectile>();

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        Combat c = sim.Combat;
        Span<int> found = stackalloc int[16];
        foreach (ref Chunk chunk in sim.World.Query(in Projectiles))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Velocity> velocities = chunk.GetSpan<Velocity>();
            Span<Projectile> projectiles = chunk.GetSpan<Projectile>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Projectile shot = ref projectiles[i];
                sim.Use(shot.Owner);
                shot.Life -= dt;
                shot.Age += dt;
                if (shot.Kind == ProjectileKind.Homing)
                {
                    // Its own enemy to the end; when that one falls, the closest that no other packet has.
                    if (shot.Target == Entity.Null || !sim.World.IsAlive(shot.Target))
                    {
                        int nearest = WeaponSystem.Prey(sim, shot.Volley, positions[i].Value, shot.Out);
                        shot.Target = nearest >= 0 ? sim.Grid[nearest].Entity : Entity.Null;
                    }
                    if (shot.Target != Entity.Null)
                    {
                        Vector2 want = DetMath.Normalize(sim.World.Get<Position>(shot.Target).Value - positions[i].Value + new Vector2(0.01f, 0)) * c.HomingSpeed;
                        velocities[i].Value = DetMath.Lerp(velocities[i].Value, want, c.HomingTurn);
                    }
                }
                previous[i].Value = positions[i].Value;
                if (shot.Kind == ProjectileKind.Boomerang && shot.Age > shot.Out)
                {
                    Vector2 home = DetMath.Normalize(sim.Player.Position - positions[i].Value + new Vector2(0.01f, 0)) * shot.Speed * 1.3f;
                    velocities[i].Value = DetMath.Lerp(velocities[i].Value, home, 0.15f);
                }
                Vector2 next = positions[i].Value + velocities[i].Value * dt;
                if (shot.Kind == ProjectileKind.Saw)
                {
                    // Bounces off walls, one axis at a time.
                    if (sim.Map.Solid(new Vector2(next.X, positions[i].Value.Y))) velocities[i].Value.X *= -1;
                    if (sim.Map.Solid(new Vector2(positions[i].Value.X, next.Y))) velocities[i].Value.Y *= -1;
                    next = positions[i].Value + velocities[i].Value * dt;
                }
                positions[i].Value = next;

                bool spent = shot.Life <= 0;
                if (shot.Kind == ProjectileKind.EnemyShot)
                {
                    foreach (PlayerState p in sim.Players)
                    {
                        if (p.Downed || p.Choosing || DetMath.Distance(positions[i].Value, p.Position) >= sim.Balance.PlayerRadius + 2) continue;
                        sim.Use(p.Index);
                        DamageSystem.HurtPlayer(sim, shot.Damage, source: shot.SourceEnemy);
                        spent = true;
                        break;
                    }
                }
                else if (!spent && shot.Kind is ProjectileKind.Boomerang or ProjectileKind.Saw)
                {
                    // Pierces: each enemy can only be cut again after a moment.
                    int hits = sim.Grid.Query(positions[i].Value, shot.Size, found);
                    for (int k = 0; k < hits; k++)
                    {
                        var item = sim.Grid[found[k]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.PierceCooldown > 0 || shot.Volley?.Takes(item.Entity, shot.Shot) == false) continue;
                        e.PierceCooldown = 0.3f;
                        WeaponSystem.Strike(sim, item.Entity, shot.Damage, shot.Source!.Id);
                    }
                    if (shot.Kind == ProjectileKind.Boomerang && shot.Age > shot.Out * 1.5f &&
                        DetMath.Distance(positions[i].Value, sim.Player.Position) < 8) spent = true;
                }
                else if (!spent)
                {
                    int hits = sim.Grid.Query(positions[i].Value, 3, found);
                    for (int k = 0; k < hits && !spent; k++)
                    {
                        // Goes through whoever another shot of the same attack already struck.
                        if (shot.Volley?.Takes(sim.Grid[found[k]].Entity, shot.Shot) == false) continue;
                        WeaponSystem.Strike(sim, sim.Grid[found[k]].Entity, shot.Damage, shot.Source?.Id ?? "ult");
                        spent = true;
                    }
                }
                if (spent) sim.Commands.Destroy(chunk.Entity(i));
            }
        }

        for (int i = sim.Strikes.Count - 1; i >= 0; i--)
        {
            Zone strike = sim.Strikes[i];
            strike.Life -= dt;
            sim.Strikes[i] = strike;
            if (strike.Life > 0) continue;
            sim.Effect(EffectKind.Blast, strike.Position, strike.Position, strike.Radius, 0.25f);
            foreach (PlayerState p in sim.Players)
            {
                sim.Use(p.Index);
                if (strike.Damage > 0 && DetMath.Distance(strike.Position, p.Position) < strike.Radius) DamageSystem.HurtPlayer(sim, strike.Damage, source: strike.Source);
            }
            if (strike.Weather) EventSystem.Land(sim, strike);
            sim.Strikes.RemoveAt(i);
        }
    }
}
