using System.Numerics;

namespace Game.Core.Systems;

public static class PlayerSystem
{
    public static void Run(Simulation sim, in InputSnapshot input)
    {
        PlayerState p = sim.Player;
        Balance balance = sim.Balance;
        const float dt = Simulation.StepSeconds;
        p.AttackAge += dt;
        p.UltAge += dt;
        p.PoseAge += dt;
        p.PoseCooldown = MathF.Max(0, p.PoseCooldown - dt);
        if (p.Monster.CoinSeconds > 0 && (p.CoinTime -= dt) <= 0)
        {
            p.CoinTime += p.Monster.CoinSeconds;
            p.Coin = sim.SpawnRng.NextFloat() < 0.5f ? CoinSide.Human : CoinSide.Machine;
            sim.RecomputeStats();
        }
        p.Flash = MathF.Max(0, p.Flash - dt);
        p.Hp = MathF.Min(sim.MaxHp, p.Hp + (balance.BaseRegen + sim.Stats["regen"]) * dt);
        p.Overclock = MathF.Max(0, p.Overclock - dt);
        p.Proxy = MathF.Max(0, p.Proxy - dt);
        p.Stonks = MathF.Max(0, p.Stonks - dt);
        // The shield refills after a few quiet seconds.
        p.ShieldDelay = MathF.Max(0, p.ShieldDelay - dt);
        if (p.ShieldDelay <= 0) p.Shield = MathF.Min(sim.Stats["shield"], p.Shield + sim.Stats["shield"] * sim.Combat.ShieldRefill * dt);

        bool rolling = p.RollTime > 0;
        Walk(sim, p, input);
        if (!rolling && p.RollTime > 0) Deals.Rolled(sim, p.RollFrom);
        Deals.Pull(sim);

        (int x, int y) = Map.TileOf(p.Position);
        p.ShockWait = MathF.Max(0, p.ShockWait - dt);
        // A shock that would do nothing, right after another blow, waits instead of being lost.
        if (sim.Map[x, y] == Tile.Shock && p.RollTime <= 0 && p.ShockWait <= 0 && p.Invulnerable <= 0)
        {
            p.ShockWait = sim.World_.ShockTick;
            DamageSystem.HurtPlayer(sim, sim.Combat.ShockTileDamage);
        }
    }

    /// <summary>
    /// The part of a step that answers to the controls. It changes only this player's motion, so a co-op guest can
    /// also run it on a copy to see their own moves before the host confirms them.
    /// </summary>
    public static void Walk(Simulation sim, PlayerState p, in InputSnapshot input)
    {
        Balance balance = sim.Balance;
        const float dt = Simulation.StepSeconds;
        p.Previous = p.Position;
        p.PreviousYaw = p.Yaw;
        p.RollCooldown = MathF.Max(0, p.RollCooldown - dt);
        p.Invulnerable = MathF.Max(0, p.Invulnerable - dt);
        p.Turbo = MathF.Max(0, p.Turbo - dt);
        Vector2 move = input.Move;
        if (move.LengthSquared() > 1) move = DetMath.Normalize(move);
        if (move != Vector2.Zero && p.LeapTime <= 0) p.Facing = DetMath.Normalize(move);
        if (move.X != 0) p.FacingLeft = move.X < 0;
        p.Yaw = Angles.Turn(p.Yaw, DetMath.Atan2(p.Facing.X, p.Facing.Y), balance.PlayerTurnSpeed * dt);
        p.WalkTime = move == Vector2.Zero ? 0 : p.WalkTime + dt * DetMath.Length(move);

        WorldConfig world = sim.World_;
        if (input.Roll && p.LeapTime <= 0 && p.RollCooldown <= 0 && p.RollTime <= 0)
        {
            p.RollTime = balance.RollSeconds;
            p.RollCooldown = balance.RollCooldown;
            p.RollFrom = p.Position;
            p.RollTo = RollTarget(sim.Map, p.Position, p.Facing, balance);
            p.Invulnerable = MathF.Max(p.Invulnerable, balance.RollSafetySeconds);
            // A roll throws the whole body at once: it never waits for the turn, nor leaves one to finish.
            p.Yaw = DetMath.Atan2(p.Facing.X, p.Facing.Y);
        }

        (int tx, int ty) = Map.TileOf(p.Position);
        Tile under = sim.Map[tx, ty];
        Vector2 velocity = move * balance.PlayerSpeed * p.Stats.MoveSpeed * (p.Turbo > 0 ? sim.Drops.TurboSpeed : 1) * (sim.Event?.PlayerSpeed ?? 1);
        // Whoever rolls or leaps passes over the ivy.
        velocity *= p.Mire.Pace(under == Tile.Sand && p.RollTime <= 0 && p.LeapTime <= 0, world);
        if (move != Vector2.Zero) velocity *= TurnPace(p, balance);
        if (p.LeapTime > 0)
        {
            // In the air: the place to land was checked at the start.
            p.LeapTime = MathF.Max(0, p.LeapTime - dt);
            float done = 1 - p.LeapTime / p.LeapSeconds;
            p.Position = DetMath.Lerp(p.LeapFrom, p.LeapTo, done * done * (3 - 2 * done));
            p.Slide = Vector2.Zero;
        }
        else if (p.RollTime > 0)
        {
            // A roll ignores walls on the way: where it ends was checked when it started.
            p.RollTime -= dt;
            p.Position = DetMath.Lerp(p.RollFrom, p.RollTo, 1 - MathF.Max(0, p.RollTime) / balance.RollSeconds);
            p.Slide = Vector2.Zero;
        }
        else
        {
            // On ice the monster keeps sliding and turns slowly.
            p.Slide = under == Tile.Ice ? DetMath.Lerp(p.Slide, velocity, MathF.Min(1, world.IceGrip * dt)) : velocity;
            Vector2 push = under == Tile.Fan ? Map.FanDirection(tx, ty) * world.FanPush : Vector2.Zero;
            p.Position = sim.Map.Move(p.Position, (p.Slide + push) * dt, balance.PlayerRadius);
            if (p.Shove != Vector2.Zero)
            {
                Vector2 part = DetMath.Length(p.Shove) < 1 ? p.Shove : p.Shove * MathF.Min(1, dt * 9);
                p.Position = sim.Map.Move(p.Position, part, balance.PlayerRadius);
                p.Shove -= part;
            }
            if (p.KnockLeft > 0)
            {
                // Thrown back by a blow, at an even pace; walls stop it, and it slides along them.
                float share = MathF.Min(1, dt / p.KnockLeft);
                p.Position = sim.Map.Move(p.Position, p.Knock * share, balance.PlayerRadius);
                p.Knock *= 1 - share;
                p.KnockLeft = MathF.Max(0, p.KnockLeft - dt);
            }
        }
        if (sim.ArenaLeft > 0 && p.Trapped)
        {
            Vector2 out_ = p.Position - sim.ArenaCenter;
            if (DetMath.Length(out_) > sim.World_.ArenaRadius) p.Position = sim.ArenaCenter + DetMath.Normalize(out_) * sim.World_.ArenaRadius;
        }
    }

    /// <summary>
    /// The weight of the body: how much of the speed is there while it still turns to where the player wants to go.
    /// All of it for a gentle curve, almost none for a sharp turn until the body comes round.
    /// </summary>
    private static float TurnPace(PlayerState p, Balance balance)
    {
        float off = MathF.Abs(Angles.Difference(p.Yaw, DetMath.Atan2(p.Facing.X, p.Facing.Y))) * 180 / MathF.PI;
        if (off <= balance.TurnFreeAngle) return 1;
        float sharp = (off - balance.TurnFreeAngle) / MathF.Max(1, balance.TurnStopAngle - balance.TurnFreeAngle);
        return 1 + (balance.TurnPace - 1) * MathF.Min(1, sharp);
    }

    /// <summary>
    /// Where a roll lands: the furthest free spot along the way, going through any wall no thicker than the limit.
    /// </summary>
    public static Vector2 RollTarget(Map map, Vector2 from, Vector2 direction, Balance balance)
    {
        const float step = 1;
        float radius = balance.PlayerRadius, wall = 0;
        Vector2 landing = from;
        // Past the full distance the roll goes on only to get out of a wall it is inside.
        for (float d = step; d <= balance.RollDistance + balance.RollWallPixels + radius * 2; d += step)
        {
            Vector2 at = from + direction * d;
            if (map.Solid(at))
            {
                if ((wall += step) > balance.RollWallPixels) break;
                continue;
            }
            wall = 0;
            if (map.Blocked(at, radius)) continue;
            bool past = d > balance.RollDistance;
            bool stuck = DetMath.Distance(landing, from) < balance.RollDistance - radius * 2 - 1;
            if (past && !stuck) break;
            landing = at;
            if (past) break;
        }
        return landing;
    }
}
