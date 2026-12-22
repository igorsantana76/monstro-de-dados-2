using System.Numerics;

namespace Game.Core.Systems;

public static class PlayerSystem
{
    public static void Run(Simulation sim, in InputSnapshot input)
    {
        PlayerState p = sim.Player;
        Balance balance = sim.Balance;
        const float dt = Simulation.StepSeconds;
        p.Previous = p.Position;
        p.DashCooldown = MathF.Max(0, p.DashCooldown - dt);
        p.Invulnerable = MathF.Max(0, p.Invulnerable - dt);
        p.Turbo = MathF.Max(0, p.Turbo - dt);
        p.Flash = MathF.Max(0, p.Flash - dt);
        p.Hp = MathF.Min(sim.MaxHp, p.Hp + (balance.BaseRegen + sim.Stats["regen"]) * dt);
        p.Overclock = MathF.Max(0, p.Overclock - dt);
        p.Proxy = MathF.Max(0, p.Proxy - dt);
        p.Stonks = MathF.Max(0, p.Stonks - dt);
        // The shield refills after a few quiet seconds.
        p.ShieldDelay = MathF.Max(0, p.ShieldDelay - dt);
        if (p.ShieldDelay <= 0) p.Shield = MathF.Min(sim.Stats["shield"], p.Shield + sim.Stats["shield"] * sim.Combat.ShieldRefill * dt);

        Vector2 move = input.Move;
        if (move.LengthSquared() > 1) move = Vector2.Normalize(move);
        if (move != Vector2.Zero) p.Facing = Vector2.Normalize(move);
        if (move.X != 0) p.FacingLeft = move.X < 0;
        p.WalkTime = move == Vector2.Zero ? 0 : p.WalkTime + dt * move.Length();

        if (input.Dash && p.DashCooldown <= 0)
        {
            p.DashTime = balance.DashSeconds;
            p.DashCooldown = balance.DashCooldown;
            p.DashDirection = p.Facing;
            p.Invulnerable = MathF.Max(p.Invulnerable, balance.DashSeconds + balance.DashSafetySeconds);
        }

        Vector2 velocity = move * balance.PlayerSpeed * sim.Stats.MoveSpeed * (p.Turbo > 0 ? sim.Drops.TurboSpeed : 1);
        if (p.DashTime > 0)
        {
            p.DashTime -= dt;
            velocity = p.DashDirection * balance.DashSpeed;
        }
        p.Position = sim.Map.Move(p.Position, velocity * dt, balance.PlayerRadius);
        if (sim.ArenaLeft > 0)
        {
            Vector2 out_ = p.Position - sim.ArenaCenter;
            if (out_.Length() > sim.World_.ArenaRadius) p.Position = sim.ArenaCenter + Vector2.Normalize(out_) * sim.World_.ArenaRadius;
        }

        (int x, int y) = Map.TileOf(p.Position);
        if (sim.Map[x, y] == Tile.Shock) DamageSystem.HurtPlayer(sim, sim.Combat.ShockTileDamage);
    }
}
