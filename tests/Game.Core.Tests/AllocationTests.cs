using System.Runtime.CompilerServices;
using Game.Core;

namespace Game.Core.Tests;

[CollectionDefinition("memory", DisableParallelization = true)]
public sealed class MemoryCollection;

/// <summary>After warm-up the workers must not add garbage per frame.</summary>
[Collection("memory")]
public sealed class AllocationTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static long AllocatedPerStep(int threads)
    {
        using Workers workers = threads == 1 ? Workers.None : new Workers(threads);
        using var scene = new LoadScene(Data, Data.Monsters[0], enemies: 300, health: 1000, workers: workers, minSeparationEnemies: 0);
        for (int i = 0; i < 150; i++) scene.Step();
        long before = GC.GetTotalAllocatedBytes(precise: true);
        const int steps = 120;
        for (int i = 0; i < steps; i++) scene.Step();
        return (GC.GetTotalAllocatedBytes(precise: true) - before) / steps;
    }

    [Fact]
    public void WorkersAddNoAllocationPerStepAfterWarmup()
    {
        long single = AllocatedPerStep(1);
        long parallel = AllocatedPerStep(4);
        Assert.True(parallel <= single + 64, $"single {single} B/step, 4 threads {parallel} B/step");
        Assert.True(single < 2048, $"single thread allocated {single} B/step");
    }
}
