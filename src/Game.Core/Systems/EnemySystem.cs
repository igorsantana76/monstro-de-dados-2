using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Steering, attacks and contact damage.</summary>
public static class EnemySystem
{
    public const int Rising = 9;

    public static void Run(Simulation sim)
    {
        const float dt = Simulation.StepSeconds;
        Combat c = sim.Combat;
        Vector2 target = sim.Player.Position;
        Span<int> near = stackalloc int[8];
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                ref Enemy e = ref enemies[i];
                Vector2 position = positions[i].Value;
                previous[i].Value = position;
                e.Flash = MathF.Max(0, e.Flash - dt);
                e.OrbitCooldown = MathF.Max(0, e.OrbitCooldown - dt);
                e.Slow = MathF.Max(0, e.Slow - dt);
                e.Age += dt;
                if (e.State == Rising)
                {
                    if (e.Age >= c.PopupWarning) e.State = 0;
                    continue;
                }
                if (sim.FreezeAll > 0 || e.Freeze > 0) { e.Freeze = MathF.Max(0, e.Freeze - dt); continue; }

                EnemyDef def = sim.Content.Enemies[e.Type];
                Vector2 toPlayer = target - position;
                float distance = toPlayer.Length();
                Vector2 direct = distance > 0.01f ? toPlayer / distance : Vector2.Zero;
                Vector2 flow = distance > 40 ? sim.ToPlayer.Direction(position) : Vector2.Zero;
                Vector2 heading = flow == Vector2.Zero ? direct : flow;
                if (e.Arena) heading = direct;
                float speed = e.Speed * (e.Slow > 0 ? c.SlowFactor : 1);

                switch (def.Behavior)
                {
                    case "shoot":
                        if (distance < c.ShooterStopDistance) { heading = distance < c.ShooterKeepDistance ? -direct : Vector2.Zero; }
                        e.Timer += dt;
                        if (e.Timer >= c.ShooterCooldown && distance < c.ShooterRange) { e.Timer = 0; Spawning.Shot(sim, position, direct, e.Damage); }
                        break;
                    case "explode":
                        if (e.State == 0 && distance < c.ExploderTrigger) { e.State = 1; e.Timer = c.ExploderFuse; }
                        if (e.State == 1)
                        {
                            heading = Vector2.Zero;
                            e.Flash = e.Timer % 0.2f < 0.1f ? 0.05f : 0;
                            e.Timer -= dt;
                            if (e.Timer <= 0)
                            {
                                sim.Effect(EffectKind.Blast, position, position, c.ExploderRadius, 0.3f);
                                if (distance < c.ExploderRadius) DamageSystem.HurtPlayer(sim, e.Damage);
                                e.Hp = 0;
                                sim.Hits.Add(new Hit(chunk.Entity(i), 0, false, false));
                            }
                        }
                        break;
                    case "boss":
                        Boss(sim, ref e, position, direct, distance, ref heading, ref speed);
                        break;
                }

                // Push apart a little so the swarm stays readable.
                int count = sim.Grid.Query(position, e.Radius * 0.6f, near);
                Vector2 push = Vector2.Zero;
                for (int n = 0; n < count; n++)
                {
                    Vector2 away = position - sim.Grid[near[n]].Position;
                    if (away != Vector2.Zero) push += Vector2.Normalize(away);
                }

                Vector2 velocity = heading * speed + push * 9;
                positions[i].Value = sim.Map.Move(position, velocity * dt, e.Radius * 0.7f);
                if (MathF.Abs(velocity.X) > 2) e.FacingLeft = velocity.X < 0;

                if (distance < e.Radius + sim.Balance.PlayerRadius - 1)
                {
                    DamageSystem.HurtPlayer(sim, e.Damage, def.Behavior == "boss");
                    if (sim.Stats["thorns"] > 0 && e.OrbitCooldown <= 0)
                    {
                        e.OrbitCooldown = c.ThornsInterval;
                        sim.Hits.Add(new Hit(chunk.Entity(i), sim.Stats["thorns"], false, false));
                    }
                }
            }
        }
    }

    /// <summary>Three readable patterns in turn: a ring of shots, a charge, and marked strikes with helpers.</summary>
    private static void Boss(Simulation sim, ref Enemy e, Vector2 position, Vector2 direct, float distance,
        ref Vector2 heading, ref float speed)
    {
        const float dt = Simulation.StepSeconds;
        Combat c = sim.Combat;
        e.Timer += dt;
        int pattern = e.State % 3;
        if (pattern == 0)
        {
            if (e.Timer >= c.BossRingCooldown)
            {
                for (int k = 0; k < c.BossRingShots; k++)
                {
                    float a = k * MathF.Tau / c.BossRingShots + e.State;
                    Spawning.Shot(sim, position, new Vector2(MathF.Cos(a), MathF.Sin(a)), e.Damage * c.BossRingDamage);
                }
                e.State++; e.Timer = 0;
            }
        }
        else if (pattern == 1)
        {
            if (e.Timer < c.BossChargeWarning) // telegraph
            {
                heading = Vector2.Zero;
                e.Charge = direct;
                e.Flash = e.Timer % 0.25f < 0.12f ? 0.05f : 0;
                if (e.Timer < dt * 2) sim.Effect(EffectKind.Warning, position, position + direct * c.BossChargeSpeed * c.BossChargeSeconds, 4, c.BossChargeWarning);
            }
            else if (e.Timer < c.BossChargeWarning + c.BossChargeSeconds) { heading = e.Charge; speed = c.BossChargeSpeed; }
            else { e.State++; e.Timer = 0; }
        }
        else if (e.Timer >= c.BossStrikeCooldown)
        {
            for (int k = 0; k < c.BossStrikes; k++)
            {
                Vector2 at = sim.Player.Position + new Vector2(sim.Rng.Range(-c.BossStrikeSpread, c.BossStrikeSpread), sim.Rng.Range(-c.BossStrikeSpread, c.BossStrikeSpread));
                if (k == 0) at = sim.Player.Position;
                sim.Strikes.Add(new Zone { Position = at, Radius = c.BossStrikeRadius, Life = c.BossStrikeDelay, Damage = e.Damage });
            }
            for (int k = 0; k < c.BossHelpers; k++) Spawning.Around(sim, sim.Content.EnemyIndex("swarm"), position, 30);
            e.State++; e.Timer = 0;
        }
    }
}
