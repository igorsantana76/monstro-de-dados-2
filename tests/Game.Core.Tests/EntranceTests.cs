using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: time to get away before a boss is there. It used to appear on top of whoever called it.</summary>
public class EntranceTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    public static TheoryData<int, int> Everywhere
    {
        get
        {
            var all = new TheoryData<int, int>();
            for (int map = 0; map < Data.Maps.Length; map++)
                for (int difficulty = 0; difficulty < Data.Difficulties.Length; difficulty++) all.Add(map, difficulty);
            return all;
        }
    }

    /// <summary>A quiet run, called from the portal as a player does.</summary>
    private static Simulation Called(int map, int difficulty, int players = 1, Content? content = null)
    {
        content ??= Data;
        var sim = new Simulation(content, [.. Enumerable.Range(0, players).Select(i => new Entrant(content.Monsters[i], new RunRules()))], 5, map, difficulty);
        SpawnSystem.CallBoss(sim, sim.Player.Position);
        return sim;
    }

    private static void Step(Simulation sim, Vector2 move = default)
    {
        foreach (PlayerState p in sim.Players)
        {
            p.PendingLevels = p.Xp = 0;
            p.Powers.Clear();
        }
        sim.Decision = null;
        sim.StepAll([.. sim.Players.Select(_ => new InputSnapshot(move, false, false))]);
    }

    [Fact]
    public void Each_map_has_an_entrance_of_its_own() =>
        Assert.Equal(Data.Maps.Length, Data.Maps.Where(m => m.EntranceSeconds >= 3).Select(m => m.Entrance).Distinct().Count());

    [Theory]
    [MemberData(nameof(Everywhere))]
    public void Nobody_is_hurt_by_a_boss_that_is_coming_in(int map, int difficulty)
    {
        using Simulation sim = Called(map, difficulty);
        MapDef area = Data.Maps[map];
        int both = Data.Difficulties[difficulty] is { Boss1: not 0, Boss2: not 0 } ? 2 : 1;
        Assert.Equal((both, 0, both), (sim.Entrance!.Bosses.Count, sim.Bosses.Count, sim.BossesLeft));
        float clock = sim.FormatStart - sim.Time, life = sim.Player.Hp;
        int waited = 0;
        // The player does nothing at all, right where the boss lands.
        while (sim.Bosses.Count == 0) { Step(sim); waited++; }
        Assert.InRange(waited / 60f, area.EntranceSeconds - 0.1f, area.EntranceSeconds + 0.1f);
        for (int i = 0; i < (int)(Data.Combat.BossEntranceRoar * 60) - 2; i++) Step(sim);
        Assert.Equal(life, sim.Player.Hp);
        Assert.Empty(sim.Areas);
        Vector2 boss = sim.World.Get<Position>(sim.Bosses[0]).Value;
        Assert.Equal(sim.Entrance.Bosses[0].At, boss);
        // Thrown out, unless a wall is in the way.
        Assert.True(Vector2.Distance(sim.Player.Position, boss) > Data.Enemies[sim.Entrance.Bosses[0].Type].Radius + Data.Balance.PlayerRadius);
        if (both == 2)
        {
            while (sim.Bosses.Count == 1) { Step(sim); waited++; }
            Assert.True(sim.Entrance.Bosses[1].Land - sim.Entrance.Bosses[0].Land >= 1);
        }
        // The clock stood still the whole time, and goes on after.
        Assert.False(EntranceSystem.Waiting(sim));
        Assert.InRange(sim.WaitedForBoss, sim.Entrance.Last - 0.05f, sim.Entrance.Last + 0.05f);
        Assert.Equal(sim.Time - sim.WaitedForBoss, clock > 0 ? sim.FormatStart - sim.WaitedForBoss - (sim.FormatStart - sim.Time) : 0, 0.05f);
        sim.Immortal = true; // standing still under the bosses would end the run
        clock = sim.FormatStart - sim.Time;
        for (int i = 0; i < 60; i++) Step(sim);
        Assert.Equal(clock - 1, sim.FormatStart - sim.Time, 0.02f);
    }

    [Fact]
    public void There_is_time_to_walk_out_of_the_circle()
    {
        // Slow to notice, on sand, without a roll.
        float speed = Data.Balance.PlayerSpeed * Data.World.SandSpeed;
        Assert.All(Data.Maps, m => Assert.True((m.EntranceSeconds - 1) * speed > Data.Combat.BossEntranceSafe + 36, m.Id));
    }

    [Fact]
    public void Common_enemies_run_from_it_and_no_more_come()
    {
        using Simulation sim = Called(0, 0);
        int type = Data.EnemyIndex(Data.Maps[0].Miniboss);
        SpawnSystem.SpawnNear(sim, type, miniboss: false);
        sim.Commands.Playback(sim.World);
        Step(sim);
        (int count, float near) = Swarm(sim);
        Assert.True(count > 0);
        for (int i = 0; i < 90; i++) Step(sim);
        (int later, float far) = Swarm(sim);
        Assert.True(later <= count);
        Assert.True(far > near + 30, $"{near} to {far}");

        static (int, float) Swarm(Simulation sim)
        {
            int count = 0;
            float sum = 0;
            foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
                foreach (Position p in chunk.GetSpan<Position>()[..chunk.Count]) { count++; sum += Vector2.Distance(p.Value, sim.Entrance!.At); }
            return (count, sum / Math.Max(1, count));
        }
    }

    [Fact]
    public void Everybody_in_a_group_sees_the_same_entrance()
    {
        using Simulation one = Called(1, 2, players: 3), other = Called(1, 2, players: 3);
        for (int i = 0; i < 60 * 10; i++)
        {
            Step(one, new Vector2(i % 90 < 45 ? 1 : -1, 0));
            Step(other, new Vector2(i % 90 < 45 ? 1 : -1, 0));
            Assert.Equal(one.Checksum(), other.Checksum());
        }
        Assert.Equal(2, one.Bosses.Count);
        // One that waits longer is another run, and is noticed.
        other.Entrance!.Age += 1;
        Assert.NotEqual(one.Checksum(), other.Checksum());
    }

    [Fact]
    public void A_map_without_a_wait_has_its_boss_at_once()
    {
        Content quick = Content.Load(SimulationTests.FindContent());
        quick.Maps[0] = quick.Maps[0] with { EntranceSeconds = 0 };
        using Simulation sim = Called(0, 2, content: quick);
        Assert.Null(sim.Entrance);
        Assert.Equal(2, sim.Bosses.Count);
    }
}
