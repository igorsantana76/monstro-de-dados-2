using System.Runtime.InteropServices;
using Game.Core;

namespace Game.Engine;

/// <summary>
/// CPU topology and affinity of the desktop systems. Linux honors the process CPU mask (taskset, containers);
/// Windows uses processor groups for machines with more than 64 logical CPUs. Other systems report no topology.
/// </summary>
public sealed class OsCpuAffinity : ICpuAffinity
{
    public CpuTopology? Topology() => OperatingSystem.IsLinux() ? LinuxTopology() : OperatingSystem.IsWindows() ? WindowsTopology() : null;

    public bool Pin(int logicalCpu)
    {
        if (logicalCpu < 0) return false;
        if (OperatingSystem.IsLinux()) return LinuxPin(logicalCpu);
        if (OperatingSystem.IsWindows()) return WindowsPin(logicalCpu);
        return false;
    }

    public int CurrentCpu()
    {
        try
        {
            if (OperatingSystem.IsLinux()) return LinuxCurrentCpu();
            if (OperatingSystem.IsWindows()) return WindowsCurrentCpu();
        }
        catch (Exception) { }
        return -1;
    }

    // ---- Linux ---------------------------------------------------------------------------------------------------

    private const int LinuxMaskBytes = 128; // glibc cpu_set_t: 1024 logical CPUs

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_getaffinity(int pid, nuint cpusetsize, [Out] byte[] mask);

    [DllImport("libc", SetLastError = true)]
    private static extern int sched_setaffinity(int pid, nuint cpusetsize, [In] byte[] mask);

    [DllImport("libc")]
    private static extern int sched_getcpu();

    private static CpuTopology? LinuxTopology()
    {
        var mask = new byte[LinuxMaskBytes];
        if (sched_getaffinity(0, (nuint)mask.Length, mask) != 0) return null;
        var allowed = new List<int>();
        for (int cpu = 0; cpu < mask.Length * 8; cpu++)
            if ((mask[cpu >> 3] & (1 << (cpu & 7))) != 0) allowed.Add(cpu);
        if (allowed.Count == 0) return null;
        var allowedSet = allowed.ToHashSet();
        var groups = new Dictionary<string, int[]>();
        foreach (int cpu in allowed)
        {
            int[] siblings;
            try
            {
                string path = $"/sys/devices/system/cpu/cpu{cpu}/topology/thread_siblings_list";
                siblings = [.. CpuTopology.ParseCpuList(File.ReadAllText(path)).Where(allowedSet.Contains)];
            }
            catch (Exception)
            {
                siblings = [];
            }
            if (siblings.Length == 0) siblings = [cpu];
            string key = string.Join(',', siblings);
            groups.TryAdd(key, siblings);
        }
        return groups.Count == 0 ? null : new CpuTopology(groups.Values);
    }

    private static bool LinuxPin(int logicalCpu)
    {
        if (logicalCpu >= LinuxMaskBytes * 8) return false;
        var mask = new byte[LinuxMaskBytes];
        mask[logicalCpu >> 3] = (byte)(1 << (logicalCpu & 7));
        return sched_setaffinity(0, (nuint)mask.Length, mask) == 0;
    }

    private static int LinuxCurrentCpu() => sched_getcpu();

    // ---- Windows -------------------------------------------------------------------------------------------------

    private const int RelationProcessorCore = 0;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref uint returnedLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessAffinityMask(IntPtr process, out nuint processMask, out nuint systemMask);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [StructLayout(LayoutKind.Sequential)]
    private struct GroupAffinity
    {
        public nuint Mask;
        public ushort Group;
        public ushort Reserved0, Reserved1, Reserved2;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetThreadGroupAffinity(IntPtr thread, ref GroupAffinity affinity, out GroupAffinity previous);

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessorNumber
    {
        public ushort Group;
        public byte Number;
        public byte Reserved;
    }

    [DllImport("kernel32.dll")]
    private static extern void GetCurrentProcessorNumberEx(out ProcessorNumber number);

    private static CpuTopology? WindowsTopology()
    {
        if (!GetProcessAffinityMask(GetCurrentProcess(), out nuint processMask, out _) || processMask == 0) return null;
        int group = 0;
        try
        {
            GetCurrentProcessorNumberEx(out ProcessorNumber now);
            group = now.Group;
        }
        catch (Exception) { }
        uint length = 0;
        GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref length);
        if (length == 0) return null;
        IntPtr buffer = Marshal.AllocHGlobal((int)length);
        try
        {
            if (!GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref length)) return null;
            var cores = new List<int[]>();
            int ptrSize = IntPtr.Size, bits = ptrSize * 8, entrySize = ptrSize + 8; // GROUP_AFFINITY
            int at = 0;
            while (at + 8 <= length)
            {
                int relationship = Marshal.ReadInt32(buffer, at);
                int size = Marshal.ReadInt32(buffer, at + 4);
                if (size < 40 || at + size > length) break;
                if (relationship == RelationProcessorCore)
                {
                    int count = Marshal.ReadInt16(buffer, at + 30);
                    var cpus = new List<int>();
                    for (int k = 0; k < count; k++)
                    {
                        int entry = at + 32 + k * entrySize;
                        ulong mask = ptrSize == 8 ? (ulong)Marshal.ReadInt64(buffer, entry) : (uint)Marshal.ReadInt32(buffer, entry);
                        int atGroup = Marshal.ReadInt16(buffer, entry + ptrSize);
                        if (atGroup != group) continue;
                        for (int bit = 0; bit < bits; bit++)
                            if ((mask & (1UL << bit)) != 0 && ((ulong)processMask & (1UL << bit)) != 0)
                                cpus.Add(atGroup * 64 + bit);
                    }
                    if (cpus.Count > 0) cores.Add([.. cpus]);
                }
                at += size;
            }
            return cores.Count == 0 ? null : new CpuTopology(cores);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static bool WindowsPin(int logicalCpu)
    {
        int group = logicalCpu / 64, bit = logicalCpu % 64;
        if (bit >= IntPtr.Size * 8) return false;
        var affinity = new GroupAffinity { Mask = (nuint)(1UL << bit), Group = (ushort)group };
        return SetThreadGroupAffinity(GetCurrentThread(), ref affinity, out _);
    }

    private static int WindowsCurrentCpu()
    {
        GetCurrentProcessorNumberEx(out ProcessorNumber number);
        return number.Group * 64 + number.Number;
    }
}
