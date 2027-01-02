using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class MarombyteTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static Simulation Start(ulong seed = 7)
    {
        var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == "marombyte"), seed) { Immortal = true };
        sim.Player.Xp = -99999; // no cards in the middle of a test
        return sim;
    }

    /// <summary>A sturdy enemy that stays put.</summary>
    private static Entity Put(Simulation sim, Vector2 at, float hp = 100000, string id = "tank")
    {
        Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex(id), false);
        (e.Hp, e.MaxHp, e.Speed, e.Damage) = (hp, hp, 0, 0);
        return sim.World.Create(new Position { Value = at }, new PreviousPosition { Value = at }, e);
    }

    private static void Run(Simulation sim, float seconds, bool ult = false)
    {
        for (int i = 0; i < seconds * 60; i++) sim.Step(new InputSnapshot { Ult = ult && i == 0 });
    }

    [Fact]
    public void Only_the_blade_cuts_and_the_wounds_close()
    {
        using Simulation sim = Start();
        Entity rim = Put(sim, sim.Player.Position + new Vector2(25, 0)), inside = Put(sim, sim.Player.Position + new Vector2(8, 0));
        sim.Player.Invulnerable = 1e9f; // the dummy inside touches the hero; do not let it push the hero while measuring the blade
        Run(sim, 1);
        Assert.Equal(1, sim.World.Get<Enemy>(rim).Cuts);
        Assert.Equal(0, sim.World.Get<Enemy>(inside).Cuts);
        Run(sim, 10);
        Assert.Equal(Data.Combat.CutMax, sim.World.Get<Enemy>(rim).Cuts);
        Assert.True(sim.World.Get<Enemy>(rim).Hp < sim.World.Get<Enemy>(inside).Hp);
        sim.Player.Powers.Clear();
        Run(sim, 5);
        Assert.Equal(0, sim.World.Get<Enemy>(rim).Cuts);
        float hp = sim.World.Get<Enemy>(rim).Hp;
        Run(sim, 2);
        Assert.Equal(hp, sim.World.Get<Enemy>(rim).Hp);
    }

    [Fact]
    public void The_pose_blocks_stuns_and_makes_stronger()
    {
        using Simulation sim = Start();
        sim.Immortal = false;
        Entity near = Put(sim, sim.Player.Position + new Vector2(40, 0)), boss = Put(sim, sim.Player.Position + new Vector2(0, 55), id: Data.Enemies.First(e => e.Behavior == "boss").Id);
        sim.Step(default);
        float hp = sim.Player.Hp, damage = sim.Stats.Damage;
        DamageSystem.HurtPlayer(sim, 50);
        Assert.Equal(hp, sim.Player.Hp);
        Assert.Equal(damage + Data.Combat.PoseDamage, sim.Stats.Damage, 4);
        Assert.Equal(Data.Combat.PoseStun, sim.World.Get<Enemy>(near).Stun);
        Assert.Equal(0, sim.World.Get<Enemy>(boss).Stun);
        sim.Player.Invulnerable = 0;
        DamageSystem.HurtPlayer(sim, 50);
        Assert.True(sim.Player.Hp < hp);
    }

    [Fact]
    public void The_coin_starts_after_its_time_and_shows_both_sides()
    {
        using Simulation sim = Start();
        Run(sim, Data.Monsters[^1].CoinSeconds - 0.5f);
        Assert.Equal(CoinSide.None, sim.Player.Coin);
        void RunRefusing(float seconds)
        {
            for (int i = 0; i < seconds * 60; i++)
            {
                if (sim.Decision is { } decision)
                {
                    int leave = Array.FindIndex(decision.Cards, c => c.Kind is CardKind.Leave or CardKind.Stay);
                    if (leave >= 0) sim.Choose(leave); else sim.Answer();
                }
                sim.Step(default);
            }
        }
        var seen = new HashSet<CoinSide>();
        for (int i = 0; i < 60 && seen.Count < 2; i++)
        {
            RunRefusing(12);
            seen.Add(sim.Player.Coin);
            Assert.Equal(sim.Player.Coin == CoinSide.Machine, sim.Stats["area"] > 0);
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void The_special_leaps_on_who_bleeds_and_a_kill_is_worth_another()
    {
        using Simulation sim = Start();
        Vector2 start = sim.Player.Position;
        sim.Player.Powers.Clear();
        sim.Player.UltRank = 1;
        Entity close = Put(sim, start + new Vector2(30, 0)), bleeding = Put(sim, start + new Vector2(0, 90));
        sim.World.Get<Enemy>(bleeding).Cuts = 5;
        sim.World.Get<Enemy>(bleeding).CutTime = 99;
        Run(sim, 0.5f, ult: true);
        float far = Vector2.Distance(sim.Player.Position, sim.World.Get<Position>(bleeding).Value);
        Assert.InRange(far, 0, 25);
        Assert.True(sim.World.Get<Enemy>(bleeding).Hp <= 100000 - Data.Ults[^1].Damage * 2 + 1);
        Assert.Equal(100000, sim.World.Get<Enemy>(close).Hp);
        Run(sim, 2);
        Assert.Equal(0, sim.Player.UltTime);

        sim.Player.UltCooldown = 0;
        foreach (Entity e in new[] { close, bleeding }) sim.World.Get<Enemy>(e).Hp = 5;
        for (int i = 0; i < 12; i++) Put(sim, sim.Player.Position + new Vector2(MathF.Cos(i), MathF.Sin(i)) * (50 + i * 2), hp: 5);
        Run(sim, 0.05f, ult: true);
        int leaps = 1 + sim.Player.Leaps;
        Assert.Equal(Data.Ults[^1].Count, leaps);
        Run(sim, 4);
        Assert.InRange(sim.Player.LeapsWon, 1, Data.Combat.LeapExtra);
        Assert.Equal(0, sim.Player.UltTime);
    }

    [Fact]
    public void Leap_invulnerability_is_short_and_cooldown_is_one_minute()
    {
        using Simulation sim = Start();
        Vector2 start = sim.Player.Position;
        sim.Player.Powers.Clear();
        sim.Player.UltRank = 1;
        Put(sim, start + new Vector2(30, 0));
        Run(sim, 0.05f, ult: true);
        Assert.Equal(60f, sim.Ult.Cooldown);
        Assert.True(sim.Player.Invulnerable <= sim.Ult.LeapInvulnerable + 0.02f, $"invulnerable {sim.Player.Invulnerable}");
        Assert.Equal(0.05f, sim.Ult.SecondsPerKill);
    }

    [Fact]
    public void Without_a_target_the_special_stays_charged()
    {
        using Simulation sim = Start();
        sim.Player.UltRank = 1;
        Run(sim, 0.1f, ult: true);
        Assert.True(UltSystem.Ready(sim));
    }

    [Fact]
    public void The_autopilot_does_not_leap_while_charging_an_objective()
    {
        using var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == "marombyte"), 3, null, 0, 1) { Idle = true, Immortal = true };
        sim.Player.TotalLevel = 10;
        Structure node = sim.Map.Structures.First(s => s.Kind == StructureKind.Node);
        foreach (Structure s in sim.Map.Structures) if (s != node) s.Used = true;
        sim.Player.Position = sim.Player.Previous = node.Position + new Vector2(2, 0);
        sim.Player.UltRank = 1;
        sim.Player.UltCooldown = 0;
        sim.CheatBoss(now: true);
        Assert.True(UltSystem.Ready(sim));
        for (int i = 0; i < 40; i++) Assert.False(sim.Autopilot.Steer(sim).Ult);
    }

    [Fact]
    public void No_leap_ends_in_a_wall()
    {
        int landed = 0;
        for (ulong seed = 0; seed < 30; seed++)
        {
            using Simulation sim = Start(seed);
            var rng = new Random((int)seed);
            sim.Player.UltRank = 1;
            for (int i = 0; i < 40; i++) Put(sim, sim.Player.Position + new Vector2(rng.Next(-120, 120), rng.Next(-120, 120)));
            for (int cast = 0; cast < 4; cast++)
            {
                sim.Player.UltCooldown = 0;
                Run(sim, 0.02f, ult: true);
                while (sim.Player.UltTime > 0)
                {
                    sim.Step(default);
                    if (sim.Player.LeapTime > 0) continue;
                    Assert.False(sim.Map.Blocked(sim.Player.Position, Data.Balance.PlayerRadius), $"seed {seed}");
                    landed++;
                }
            }
        }
        Assert.True(landed > 100);
    }
}
