using System.Numerics;
using System.Runtime.InteropServices;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class SeparationTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static ulong EnemyStateHash(Simulation sim, out int count)
    {
        ulong hash = 14695981039346656037UL;
        count = 0;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Position> positions = chunk.GetSpan<Position>();
            Span<PreviousPosition> previous = chunk.GetSpan<PreviousPosition>();
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                count++;
                hash = Mix(hash, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref positions[i], 1)));
                hash = Mix(hash, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref previous[i], 1)));
                hash = Mix(hash, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref enemies[i], 1)));
            }
        }
        return hash;
    }

    private static ulong Mix(ulong hash, ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<ulong> words = MemoryMarshal.Cast<byte, ulong>(bytes);
        foreach (ulong value in words)
        {
            hash = (hash ^ value) * 1099511628211UL;
            hash ^= hash >> 32;
        }
        for (int i = words.Length * 8; i < bytes.Length; i++) hash = (hash ^ bytes[i]) * 1099511628211UL;
        return hash;
    }

    private static void AssertSame(Simulation expected, Simulation actual, int step)
    {
        Assert.Equal(expected.Checksum(), actual.Checksum());
        Assert.Equal(expected.Rng.State, actual.Rng.State);
        Assert.Equal(expected.StepCount, actual.StepCount);
        Assert.Equal((expected.Time, expected.TotalTime), (actual.Time, actual.TotalTime));
        Assert.Equal(expected.World.Size, actual.World.Size);
        Assert.Equal((expected.Hits.Count, expected.Effects.Count, expected.Zones.Count, expected.Strikes.Count, expected.Areas.Count),
            (actual.Hits.Count, actual.Effects.Count, actual.Zones.Count, actual.Strikes.Count, actual.Areas.Count));
        for (int p = 0; p < expected.Players.Length; p++)
        {
            PlayerState a = expected.Players[p], b = actual.Players[p];
            Assert.Equal(a.Position, b.Position);
            Assert.Equal(a.Previous, b.Previous);
            Assert.Equal((a.Hp, a.Yaw, a.Bits, a.Xp, a.Level, a.Kills, a.Poses), (b.Hp, b.Yaw, b.Bits, b.Xp, b.Level, b.Kills, b.Poses));
        }
        ulong hashA = EnemyStateHash(expected, out int countA);
        ulong hashB = EnemyStateHash(actual, out int countB);
        Assert.Equal(countA, countB);
        Assert.True(hashA == hashB, $"enemies differ at step {step} ({countA} enemies)");
    }

    [Theory]
    [InlineData(300, 120)]
    [InlineData(1000, 60)]
    public void FullEnemyStateMatchesOneThreadWithOneToEightThreads(int enemies, int steps)
    {
        for (int threads = 1; threads <= 8; threads++)
            Compare(enemies, steps, threads, minSeparationEnemies: null);
    }

    [Theory]
    [InlineData(40, 120, 3)]
    [InlineData(300, 60, 8)]
    public void FullEnemyStateMatchesWithNoMinimumOnSwitch(int enemies, int steps, int threads) =>
        Compare(enemies, steps, threads, minSeparationEnemies: 0);

    private static void Compare(int enemies, int steps, int threads, int? minSeparationEnemies)
    {
        using var reference = new LoadScene(Data, Data.Monsters[0], enemies, 1000, Workers.None, minSeparationEnemies);
        using var workers = threads == 1 ? Workers.None : new Workers(threads, shuffleSeed: threads);
        using var candidate = new LoadScene(Data, Data.Monsters[0], enemies, 1000, workers, minSeparationEnemies);
        for (int step = 1; step <= steps; step++)
        {
            reference.Step();
            candidate.Step();
            AssertSame(reference.Sim, candidate.Sim, step);
        }
    }

    /// <summary>Steps worked out ahead are thrown away when what they looked at changes: the hero hurt, pushed or posing, waves, the boss.</summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    [InlineData(2, 2)]
    public void ARunThatHurtsTheHeroIsTheSameWithSeveralThreads(int map, int threads)
    {
        foreach (MonsterDef monster in new[] { Data.Monsters[map], Data.Monsters.Single(m => m.Id == "marombyte") })
        {
            using var workers = new Workers(threads, shuffleSeed: 5);
            using var one = new Simulation(Data, monster, 21, map: map, difficulty: 1) { Idle = true };
            using var many = new Simulation(Data, monster, 21, map: map, difficulty: 1, workers: workers, minSeparationEnemies: 0) { Idle = true };
            bool hurt = false;
            for (int step = 1; step <= 1200; step++)
            {
                foreach (Simulation sim in new[] { one, many })
                {
                    if (step == 300) sim.CheatSkipTime(sim.RunLength * 0.5f);
                    if (step == 800) sim.CheatBoss();
                    for (int g = 0; g < 9 && sim.Decision is { } asked; g++) { sim.Choose(0); if (sim.Decision == asked) sim.Choose(asked.Cards.Length - 1); }
                    sim.Player.Hp = 100000;
                    sim.Step(default);
                }
                hurt |= one.Player.Hp < 100000;
                AssertSame(one, many, step);
            }
            Assert.True(hurt);
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(200)]
    [InlineData(900)]
    public void ThePushOfTheGridIsTheSumOverTheItemsFound(int count)
    {
        var random = new Random(count);
        var grid = new SpatialGrid();
        for (int i = 0; i < count; i++)
        {
            Vector2 at = new(400 + random.NextSingle() * 300, 400 + random.NextSingle() * 300);
            float radius = 2 + random.NextSingle() * 8;
            grid.Add(default, i % 40 == 7 ? new Body(at, radius, [new Box([0, 0, 24, 40, 30])], 1, random.NextSingle() * 360) : new Body(at, radius));
        }
        grid.FinishBuild();
        Span<int> near = stackalloc int[8];
        for (int i = 0; i < count; i++)
        {
            Vector2 center = grid[i].Position, expected = Vector2.Zero;
            int found = grid.Query(center, 6, near);
            for (int n = 0; n < found; n++)
            {
                Vector2 away = center - grid[near[n]].Position;
                if (away != Vector2.Zero) expected += away / away.Length();
            }
            Vector2 push = grid.Push(center, 6, near.Length);
            Assert.True((expected - push).Length() < 1e-4f, $"{expected} and {push}");
        }
    }
}
