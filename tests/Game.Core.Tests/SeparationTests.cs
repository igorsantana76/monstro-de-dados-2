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
}
