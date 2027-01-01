using System.Numerics;
using System.Runtime.InteropServices;
using Game.Core;
using Game.Engine;
using Raylib_cs;

namespace Game.Switch;

/// <summary>What the game asks of the console: touch, Joy-Cons and Pro Controllers, and no clipboard.</summary>
internal sealed class SwitchPlatform : Platform
{
    private readonly bool[] _seen = new bool[4];
    private readonly PadKind[] _kinds = new PadKind[4];
    private readonly string[] _names = new string[4];
    private readonly string _size;

    public SwitchPlatform(int width, int height)
    {
        _size = $"{width}x{height}";
    }

    /// <summary>Thread count requested by UserData/stress.txt; null in a normal launch.</summary>
    public int? StressThreads { get; set; }
    /// <summary>Rules beside the drawing, on or off, as asked by UserData/stress.txt; null leaves them on the main thread.</summary>
    public bool? StressAhead { get; set; }
    public override bool? PlaysAheadOverride => StressAhead;
    public override int MaxThreads => 3;
    /// <summary>The pinned raylib-nx reads four slots; local co-op goes up to four people on the console.</summary>
    public override int MaxLocalSeats => 4;
    public override int? ThreadsOverride => StressThreads;
    public override bool AutomaticThreadsByDefault => true;
    public override int AutomaticThreads => Math.Clamp(AllowedCoreCount(), 1, 3);
    // The console saturates one core even with small crowds, so workers start with the first work there.
    public override int? ThreadsMinPoses => 0;
    public override int? ThreadsMinEnemies => 0;
    private readonly SwitchAffinity _affinity = new();
    public override bool PinCoresByDefault => true;
    public override ICpuAffinity? Affinity => _affinity;

    [DllImport("libnx", EntryPoint = "svcGetInfo", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcGetInfo(out ulong value, uint id0, uint handle, ulong id1);

    [DllImport("libnx", EntryPoint = "svcGetCurrentProcessorNumber", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint SvcGetCurrentProcessorNumber();

    // svcGetInfo expects CUR_PROCESS_HANDLE for InfoType_CoreMask, not INVALID_HANDLE (0).
    internal const uint CurrentProcessHandle = 0xFFFF8001;

    internal static int[] AllowedCores()
    {
        try
        {
            uint result = SvcGetInfo(out ulong mask, 0, CurrentProcessHandle, 0);
            if (result != 0)
            {
                SwitchLog.Line($"svcGetInfo CoreMask failed: 0x{result:x8}");
                return [];
            }
            var cores = new List<int>();
            for (int i = 0; i < 32; i++) if ((mask & (1UL << i)) != 0) cores.Add(i);
            return [.. cores];
        }
        catch (Exception error)
        {
            SwitchLog.Exception("svcGetInfo CoreMask", error);
            return [];
        }
    }

    private static int AllowedCoreCount()
    {
        int count = AllowedCores().Length;
        return count > 0 ? count : 1;
    }

    public override int CurrentCore()
    {
        try { return (int)SvcGetCurrentProcessorNumber(); }
        catch (Exception) { return -1; }
    }

    public bool Quitting { get; private set; }
    public override string? FilesDirectory => SwitchLog.Root;
    public override bool CanQuit => true;
    public override void Quit() => Quitting = true;
    public override bool HasClipboard => false;
    public override bool ShowsFps => true;
    public override int RefreshRate => 60;
#if SWITCH_QA
    public override bool AllMapsOpen => true;
    public override bool DevTools => true;
#else
    public override bool DevTools => false;
#endif
    public override bool HasFullscreen => false;
    public override bool FitsGraphics => false;
    /// <summary>Média, 60 frames per second and 67% in the hands or 100% on the television (asked for by Igor). Asked for at every frame: the console goes in and out of the dock while the game runs.</summary>
    public override (int Level, int Percent, int Fps)? Preset => (2, Docked ? 100 : 67, 60);
    /// <summary>In the hands the interface is that of a phone on its side; in the dock, that of a PC (asked for by Igor). Read at every use: it changes while the game runs.</summary>
    public override bool Touch { get => !Docked; set { } }
    public override bool Compact { get => Docked; set { } }
    private static bool Docked
    {
        get
        {
            try { return Program.AppletGetOperationMode() == 1; }
            catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException) { return false; }
        }
    }
    public override string About => "Nintendo Switch (raylib-nx)";
    public override string ScreenState => _size;

    // raylib-nx also emulates a keyboard and mouse with the controller; the game reads the controller itself.
    public override bool KeyDown(int key) => false;

    protected override void OnHidePointer(bool on) { }
    public override bool MouseHeld => false;

    public override void ReadPads(List<PadState> into)
    {
        for (int i = 0; i < _seen.Length; i++)
        {
            if (!Raylib.IsGamepadAvailable(i))
            {
                if (_seen[i])
                {
                    _seen[i] = false;
                    SwitchLog.Line($"controller {i} disconnected");
                }
                continue;
            }
            string name = Raylib.GetGamepadName_(i) ?? "";
            if (!_seen[i])
            {
                _seen[i] = true;
                _names[i] = name;
                _kinds[i] = PadKind.Nintendo; // whatever its name, on the console the letters are those of the console
                SwitchLog.Line($"controller {i} connected: \"{name}\" ({_kinds[i]})");
            }
            else if (!string.Equals(_names[i], name, StringComparison.Ordinal))
            {
                // Handheld, detached Joy-Con and Pro Controller can share a slot; refresh the kind when the style changes.
                _names[i] = name;
                _kinds[i] = PadKind.Nintendo; // whatever its name, on the console the letters are those of the console
                SwitchLog.Line($"controller {i} changed: \"{name}\" ({_kinds[i]})");
            }
            uint buttons = ButtonsOf(i);
            Vector2 left = new(Raylib.GetGamepadAxisMovement(i, GamepadAxis.LeftX), Raylib.GetGamepadAxisMovement(i, GamepadAxis.LeftY));
            Vector2 right = new(Raylib.GetGamepadAxisMovement(i, GamepadAxis.RightX), Raylib.GetGamepadAxisMovement(i, GamepadAxis.RightY));
            into.Add(new PadState(i, _kinds[i], buttons, left, right, Look: PadState.LookOf("nintendo " + name)).LyingDown());
        }
    }

    private static uint ButtonsOf(int pad)
    {
        uint buttons = 0;
        void Down(int bit, GamepadButton button) { if (Raylib.IsGamepadButtonDown(pad, button)) buttons |= 1u << bit; }
        Down(0, GamepadButton.RightFaceDown);
        Down(1, GamepadButton.RightFaceRight);
        Down(2, GamepadButton.RightFaceLeft);
        Down(3, GamepadButton.RightFaceUp);
        Down(4, GamepadButton.LeftTrigger1);
        Down(5, GamepadButton.RightTrigger1);
        Down(6, GamepadButton.LeftTrigger2);
        Down(7, GamepadButton.RightTrigger2);
        Down(8, GamepadButton.MiddleLeft);
        Down(9, GamepadButton.MiddleRight);
        Down(10, GamepadButton.LeftThumb);
        Down(11, GamepadButton.RightThumb);
        Down(12, GamepadButton.LeftFaceUp);
        Down(13, GamepadButton.LeftFaceDown);
        Down(14, GamepadButton.LeftFaceLeft);
        Down(15, GamepadButton.LeftFaceRight);
        if (Raylib.GetGamepadAxisMovement(pad, GamepadAxis.LeftTrigger) > 0.5f) buttons |= 1u << 6;
        if (Raylib.GetGamepadAxisMovement(pad, GamepadAxis.RightTrigger) > 0.5f) buttons |= 1u << 7;
        return buttons;
    }

    // Slot i of raylib-nx is the controller i + 1 of the console, whose lights the console itself turns on.
    public override bool PadLights => true;

    [DllImport("libnx", EntryPoint = "hidSwapNpadAssignment", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint HidSwapNpadAssignment(uint one, uint other);

    public override bool SwapPads(int one, int other)
    {
        try
        {
            uint result = HidSwapNpadAssignment((uint)one, (uint)other); // HidNpadIdType_No1 is 0
            SwitchLog.Line($"controllers {one} and {other} swapped: 0x{result:x8}");
            return result == 0;
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
        {
            SwitchLog.Exception("hidSwapNpadAssignment", e);
            return false;
        }
    }

    // raylib-nx has no vibration yet; the game keeps working without it.
    public override void Rumble(int pad, float heavy, float light, float seconds) { }
}
