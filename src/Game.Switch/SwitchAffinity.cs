using System.Runtime.InteropServices;
using Game.Core;

namespace Game.Switch;

/// <summary>Pins threads to the Switch cores the console allows (normally cores 0, 1 and 2).</summary>
internal sealed class SwitchAffinity : ICpuAffinity
{
    private const uint CurrentThreadHandle = 0xFFFF8000;

    [DllImport("libnx", EntryPoint = "svcSetThreadCoreMask", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcSetThreadCoreMask(uint handle, int preferredCore, uint affinityMask);

    [DllImport("libnx", EntryPoint = "svcGetCurrentProcessorNumber", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcGetCurrentProcessorNumber();

    public CpuTopology? Topology()
    {
        int[] cores = SwitchPlatform.AllowedCores();
        if (cores.Length == 0) return null;
        return new CpuTopology(cores.Select(core => new[] { core }));
    }

    public bool Pin(int logicalCpu)
    {
        if (logicalCpu < 0 || logicalCpu >= 32) return false;
        try
        {
            uint result = SvcSetThreadCoreMask(CurrentThreadHandle, logicalCpu, 1u << logicalCpu);
            if (result != 0)
            {
                SwitchLog.Line($"svcSetThreadCoreMask core {logicalCpu} failed: 0x{result:x8}");
                return false;
            }
            return true;
        }
        catch (Exception error)
        {
            SwitchLog.Exception("svcSetThreadCoreMask", error);
            return false;
        }
    }

    public int CurrentCpu()
    {
        try { return (int)SvcGetCurrentProcessorNumber(); }
        catch (Exception) { return -1; }
    }
}
