using System.Globalization;

namespace Game.Core;

/// <summary>The CPU cores this process may use, grouped by physical core: one entry per core with its logical CPUs.</summary>
public sealed class CpuTopology
{
    /// <summary>Logical CPUs of each physical core, sorted; physical cores are sorted by their first logical CPU.</summary>
    public IReadOnlyList<int[]> Cores { get; }
    public int PhysicalCount => Cores.Count;
    public int LogicalCount { get; }

    /// <param name="cores">Logical CPU ids of each physical core; negative or repeated ids are ignored.</param>
    public CpuTopology(IEnumerable<IEnumerable<int>> cores)
    {
        ArgumentNullException.ThrowIfNull(cores);
        var seen = new HashSet<int>();
        var list = new List<int[]>();
        foreach (IEnumerable<int>? core in cores)
        {
            if (core is null) continue;
            var cpus = new List<int>();
            foreach (int cpu in core)
                if (cpu >= 0 && seen.Add(cpu)) cpus.Add(cpu);
            if (cpus.Count == 0) continue;
            cpus.Sort();
            list.Add([.. cpus]);
        }
        list.Sort((a, b) => a[0].CompareTo(b[0]));
        Cores = list;
        LogicalCount = list.Sum(core => core.Length);
    }

    /// <summary>Every usable logical CPU, in increasing order.</summary>
    public int[] AllowedCpus
    {
        get
        {
            var cpus = new List<int>(LogicalCount);
            foreach (int[] core in Cores) cpus.AddRange(core);
            cpus.Sort();
            return [.. cpus];
        }
    }

    /// <summary>Parses the Linux CPU list format, such as "0-1", "0,4" or "0-3,8-9".</summary>
    public static int[] ParseCpuList(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var cpus = new SortedSet<int>();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] ends = part.Split('-', StringSplitOptions.TrimEntries);
            if (ends.Length == 1)
            {
                if (int.TryParse(ends[0], NumberStyles.None, CultureInfo.InvariantCulture, out int one) && one >= 0) cpus.Add(one);
            }
            else if (ends.Length == 2 &&
                int.TryParse(ends[0], NumberStyles.None, CultureInfo.InvariantCulture, out int from) &&
                int.TryParse(ends[1], NumberStyles.None, CultureInfo.InvariantCulture, out int to) &&
                from >= 0 && to >= from && to - from <= 4096)
            {
                for (int cpu = from; cpu <= to; cpu++) cpus.Add(cpu);
            }
        }
        return [.. cpus];
    }
}

/// <summary>Which logical CPU each thread of a workers group uses; the main thread is first.</summary>
public sealed class CoreAssignment
{
    public int MainCpu { get; }
    public int[] WorkerCpus { get; }
    public int Threads => 1 + WorkerCpus.Length;
    public int[] All => [MainCpu, .. WorkerCpus];

    internal CoreAssignment(int mainCpu, int[] workerCpus)
    {
        MainCpu = mainCpu;
        WorkerCpus = workerCpus;
    }
}

/// <summary>Chooses which logical CPU each thread uses, so threads do not share a physical core until they must.</summary>
public static class CpuPlacement
{
    public const int AutomaticMax = 4;

    /// <summary>Automatic total threads with affinity on: one per physical core, from 1 to 4.</summary>
    public static int AutomaticThreads(CpuTopology topology)
    {
        ArgumentNullException.ThrowIfNull(topology);
        return Math.Clamp(topology.PhysicalCount, 1, AutomaticMax);
    }

    /// <summary>
    /// Main thread on the first logical CPU of the first physical core. Workers first take one logical CPU from each
    /// other physical core, then their other logical CPUs, and only at the end the siblings of the main core.
    /// Asking for more threads than usable logical CPUs is capped.
    /// </summary>
    public static CoreAssignment Assign(CpuTopology topology, int threads)
    {
        ArgumentNullException.ThrowIfNull(topology);
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
        if (topology.PhysicalCount == 0) throw new ArgumentException("topology has no cores", nameof(topology));
        int main = topology.Cores[0][0];
        int wanted = Math.Min(threads - 1, topology.LogicalCount - 1);
        var workers = new List<int>(Math.Max(0, wanted));
        int most = topology.Cores.Max(core => core.Length);
        for (int slot = 0; slot < most && workers.Count < wanted; slot++)
            for (int core = 1; core < topology.PhysicalCount && workers.Count < wanted; core++)
                if (slot < topology.Cores[core].Length) workers.Add(topology.Cores[core][slot]);
        for (int slot = 1; slot < topology.Cores[0].Length && workers.Count < wanted; slot++)
            workers.Add(topology.Cores[0][slot]);
        return new CoreAssignment(main, [.. workers]);
    }
}

/// <summary>The operating system half of CPU affinity: which cores exist and pinning a thread to one logical CPU.</summary>
public interface ICpuAffinity
{
    /// <summary>Usable physical cores and their logical CPUs, or null when this platform cannot tell.</summary>
    CpuTopology? Topology();

    /// <summary>Pins the calling thread to one logical CPU; false when the system refused.</summary>
    bool Pin(int logicalCpu);

    /// <summary>The logical CPU the calling thread is running on now, or -1 when unknown.</summary>
    int CurrentCpu();
}
