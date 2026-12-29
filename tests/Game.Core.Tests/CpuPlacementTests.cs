using Game.Core;

namespace Game.Core.Tests;

/// <summary>Core placement for the eight topologies asked for, plus parsing and the feature flag.</summary>
public sealed class CpuPlacementTests
{
    // Mirrors the server's sibling pairs: physical core c uses logical CPUs 2c and, with SMT, 2c+1.
    private static CpuTopology Layout(int physical, int logical)
    {
        Assert.True(logical == physical || logical == physical * 2);
        var cores = new List<int[]>();
        for (int core = 0; core < physical; core++)
        {
            int first = core * 2;
            cores.Add(logical == physical ? [first] : [first, first + 1]);
        }
        return new CpuTopology(cores);
    }

    [Theory]
    [InlineData(2, 2, 2)]
    [InlineData(2, 4, 2)]
    [InlineData(4, 4, 4)]
    [InlineData(4, 8, 4)]
    [InlineData(6, 6, 4)]
    [InlineData(6, 12, 4)]
    [InlineData(8, 8, 4)]
    [InlineData(8, 16, 4)]
    public void AutomaticWithAffinityUsesOneThreadPerPhysicalCoreUpToFour(int physical, int logical, int expected)
    {
        CpuTopology topology = Layout(physical, logical);
        Assert.Equal(physical, topology.PhysicalCount);
        Assert.Equal(logical, topology.LogicalCount);
        Assert.Equal(expected, CpuPlacement.AutomaticThreads(topology));

        CoreAssignment plan = CpuPlacement.Assign(topology, expected);
        Assert.Equal(expected, plan.Threads);
        Assert.Equal(topology.Cores[0][0], plan.MainCpu);
        Assert.Equal(expected, plan.All.Distinct().Count());
        Assert.All(plan.All, cpu => Assert.Contains(cpu, topology.AllowedCpus));
        // With automatic threads <= physical cores no worker shares a core, and the main sibling stays free.
        Assert.Equal(expected, plan.All.Select(cpu => CoreOf(topology, cpu)).Distinct().Count());
        if (topology.Cores[0].Length > 1) Assert.DoesNotContain(topology.Cores[0][1], plan.WorkerCpus);
    }

    private static int CoreOf(CpuTopology topology, int cpu)
    {
        for (int i = 0; i < topology.PhysicalCount; i++)
            if (topology.Cores[i].Contains(cpu)) return i;
        return -1;
    }

    [Theory]
    [InlineData(2, 4, 1, new[] { 0 })]
    [InlineData(2, 4, 2, new[] { 0, 2 })]
    [InlineData(2, 4, 3, new[] { 0, 2, 3 })]
    [InlineData(2, 4, 4, new[] { 0, 2, 3, 1 })]
    [InlineData(2, 4, 8, new[] { 0, 2, 3, 1 })] // capped at the 4 usable logical CPUs
    [InlineData(2, 2, 2, new[] { 0, 2 })]
    [InlineData(2, 2, 4, new[] { 0, 2 })]
    [InlineData(4, 4, 4, new[] { 0, 2, 4, 6 })]
    [InlineData(4, 8, 2, new[] { 0, 2 })]
    [InlineData(4, 8, 4, new[] { 0, 2, 4, 6 })]
    [InlineData(4, 8, 6, new[] { 0, 2, 4, 6, 3, 5 })]
    [InlineData(4, 8, 8, new[] { 0, 2, 4, 6, 3, 5, 7, 1 })]
    [InlineData(6, 12, 4, new[] { 0, 2, 4, 6 })]
    [InlineData(8, 8, 4, new[] { 0, 2, 4, 6 })]
    [InlineData(8, 8, 8, new[] { 0, 2, 4, 6, 8, 10, 12, 14 })]
    [InlineData(8, 16, 4, new[] { 0, 2, 4, 6 })]
    [InlineData(8, 16, 8, new[] { 0, 2, 4, 6, 8, 10, 12, 14 })]
    [InlineData(8, 16, 9, new[] { 0, 2, 4, 6, 8, 10, 12, 14, 3 })]
    public void PlacementKeepsMainAloneAndSpreadsAcrossPhysicalCoresFirst(int physical, int logical, int threads, int[] expected)
    {
        CpuTopology topology = Layout(physical, logical);
        CoreAssignment plan = CpuPlacement.Assign(topology, threads);
        Assert.Equal(expected, plan.All);
        Assert.Equal(expected.Length, plan.Threads);
    }

    [Fact]
    public void SwitchThreeCoreTopologyPinsMainZeroAndWorkersOneTwo()
    {
        var topology = new CpuTopology([[0], [1], [2]]);
        Assert.Equal(3, CpuPlacement.AutomaticThreads(topology));
        Assert.Equal([0, 1, 2], CpuPlacement.Assign(topology, 3).All);
        Assert.Equal([0, 1], CpuPlacement.Assign(topology, 2).All);
    }

    [Fact]
    public void AllLogicalCpusAreUsedOnlyBeforeSharingTheMainSibling()
    {
        CpuTopology topology = Layout(8, 16);
        CoreAssignment plan = CpuPlacement.Assign(topology, 16);
        Assert.Equal(16, plan.Threads);
        Assert.Equal(16, plan.All.Distinct().Count());
        Assert.Equal(1, plan.All[^1]); // the main core's sibling goes last
        Assert.Equal(0, plan.MainCpu);
    }

    [Fact]
    public void PlacementIgnoresRepeatedAndNegativeCpuIdsAndSortsCores()
    {
        var topology = new CpuTopology([[4, 5, 4], [-1], [], [0, 1], [2]]);
        Assert.Equal(3, topology.PhysicalCount);
        Assert.Equal(5, topology.LogicalCount);
        Assert.Equal([0, 1, 2, 4, 5], topology.AllowedCpus);
        Assert.Equal([0, 2, 4, 5], CpuPlacement.Assign(topology, 4).All);
    }

    [Fact]
    public void InvalidPlacementInputsThrow()
    {
        CpuTopology topology = Layout(4, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => CpuPlacement.Assign(topology, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CpuPlacement.Assign(topology, -2));
        Assert.Throws<ArgumentException>(() => CpuPlacement.Assign(new CpuTopology([]), 2));
    }

    [Theory]
    [InlineData("0-1", new[] { 0, 1 })]
    [InlineData("0,4", new[] { 0, 4 })]
    [InlineData("0-3,8-9", new[] { 0, 1, 2, 3, 8, 9 })]
    [InlineData(" 0-1 , 1-2 ", new[] { 0, 1, 2 })]
    [InlineData("", new int[0])]
    [InlineData("x,2-1", new int[0])]
    public void LinuxCpuListsAreParsed(string text, int[] expected) => Assert.Equal(expected, CpuTopology.ParseCpuList(text));

    [Fact]
    public void CpuPinningFlagStartsOffAndCanBeTurnedOn()
    {
        string folder = SimulationTests.FindContent();
        var store = new ContentStore(f => File.ReadAllText(Path.Combine(folder, f)));
        Assert.False(store.Load().Graphics.ThreadsPinCores);
        Assert.True(store.Set("graphics.json", "threadsPinCores", "true").Graphics.ThreadsPinCores);
        Assert.False(store.Set("graphics.json", "threadsPinCores", "false").Graphics.ThreadsPinCores);
    }
}
