using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>Brings the bosses in, each at its time, and clears the floor under them.</summary>
public static class EntranceSystem
{
    /// <summary>What has been called and is not here yet stops the clock of the run.</summary>
    public static bool Waiting(Simulation sim) => sim.Entrance is { Waiting: true };

    public static void Run(Simulation sim)
    {
        if (sim.Entrance is not { } entrance) return;
        entrance.Age += Simulation.StepSeconds;
        if (!entrance.Waiting) return;
        sim.WaitedForBoss += Simulation.StepSeconds;
        if (sim.FormatStart < float.MaxValue) sim.FormatStart += Simulation.StepSeconds;
        while (entrance.Waiting && entrance.Age >= entrance.Bosses[entrance.Landed].Land)
        {
            Coming next = entrance.Bosses[entrance.Landed++];
            Enemy boss = Make(sim, next.Type);
            boss.Calm = sim.Combat.BossEntranceRoar;
            // Its body has been on show, so it does not fade in.
            boss.Age = 9;
            sim.UseNearest(next.At);
            Vector2 look = sim.Player.Position - next.At;
            boss.Yaw = boss.PreviousYaw = MathF.Atan2(look.X, look.Y);
            sim.Bosses.Add(sim.World.Create(new Position { Value = next.At }, new PreviousPosition { Value = next.At }, boss));
            // Whoever is still in the circle is thrown out of it, unhurt.
            foreach (PlayerState p in sim.Players)
            {
                Vector2 away = p.Position - next.At;
                float far = away.Length(), safe = sim.Combat.BossEntranceSafe;
                if (!p.Downed && far < safe) p.Shove = (far > 0.1f ? away / far : Vector2.UnitY) * (safe - far);
            }
        }
    }

    public static Enemy Make(Simulation sim, int type)
    {
        Enemy boss = Spawning.Make(sim, type);
        boss.Hp = boss.MaxHp = boss.MaxHp * sim.Difficulty.BossHp * (1 + sim.World_.PirateBossHp * sim.Pirated);
        return boss;
    }
}
