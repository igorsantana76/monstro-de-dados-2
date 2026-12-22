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
                    int nearest = sim.Grid.Nearest(positions[i].Value, 120, default);
                    if (nearest >= 0)
                    {
                        Vector2 want = Vector2.Normalize(sim.Grid[nearest].Position - positions[i].Value + new Vector2(0.01f, 0)) * c.HomingSpeed;
                        velocities[i].Value = Vector2.Lerp(velocities[i].Value, want, c.HomingTurn);
                    }
                }
                previous[i].Value = positions[i].Value;
                if (shot.Kind == ProjectileKind.Boomerang && shot.Age > shot.Source!.Seconds * 0.4f)
                {
                    Vector2 home = Vector2.Normalize(sim.Player.Position - positions[i].Value + new Vector2(0.01f, 0)) * shot.Source.Speed * 1.3f;
                    velocities[i].Value = Vector2.Lerp(velocities[i].Value, home, 0.15f);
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
                        if (p.Downed || Vector2.Distance(positions[i].Value, p.Position) >= sim.Balance.PlayerRadius + 2) continue;
                        sim.Use(p.Index);
                        DamageSystem.HurtPlayer(sim, shot.Damage);
                        spent = true;
                        break;
                    }
                }
                else if (!spent && shot.Kind is ProjectileKind.Boomerang or ProjectileKind.Saw)
                {
                    // Pierces: each enemy can only be cut again after a moment.
                    int hits = sim.Grid.Query(positions[i].Value, shot.Source!.Behavior == "saw" ? shot.Source.Range + 2 : 6, found);
                    for (int k = 0; k < hits; k++)
                    {
                        var item = sim.Grid[found[k]];
                        ref Enemy e = ref sim.World.Get<Enemy>(item.Entity);
                        if (e.PierceCooldown > 0) continue;
                        e.PierceCooldown = 0.3f;
                        WeaponSystem.Strike(sim, item.Entity, shot.Damage, shot.Source.Id);
                    }
                    if (shot.Kind == ProjectileKind.Boomerang && shot.Age > shot.Source.Seconds * 0.6f &&
                        Vector2.Distance(positions[i].Value, sim.Player.Position) < 8) spent = true;
                }
                else if (!spent && sim.Grid.Query(positions[i].Value, 3, found) > 0)
                {
                    WeaponSystem.Strike(sim, sim.Grid[found[0]].Entity, shot.Damage, shot.Source?.Id ?? "ult");
                    spent = true;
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
                if (strike.Damage > 0 && Vector2.Distance(strike.Position, p.Position) < strike.Radius) DamageSystem.HurtPlayer(sim, strike.Damage);
            }
            if (strike.Weather) EventSystem.Land(sim, strike);
            sim.Strikes.RemoveAt(i);
        }
    }
}
