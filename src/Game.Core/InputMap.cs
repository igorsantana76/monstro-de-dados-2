namespace Game.Core;

/// <summary>What a key or a button can be asked to do. <see cref="Both"/> rolls when tapped and casts the ult when held.</summary>
public enum Act { Up, Down, Left, Right, Roll, Ult, Both, View, LookUp, LookDown, LookLeft, LookRight, Pause }

/// <summary>
/// Which inputs do what, for the keyboard and mouse or for one kind of controller. Only what the person changed is kept, so that new
/// defaults reach everybody else. An input is a number: a key of raylib, or one of the constants here.
/// </summary>
public sealed class InputMap
{
    /// <summary>Mouse buttons: left, right, middle and the two on the side.</summary>
    public const int Mouse = 1000;
    /// <summary>Controller buttons in the order of the web's standard gamepad: by place, whatever is written on them.</summary>
    public const int Pad = 2000;
    /// <summary>Controller sticks: four directions of the left one, then of the right one, each up, down, left and right.</summary>
    public const int Stick = 2100;
    public const int Slots = 3, Actions = (int)Act.Pause + 1;

    private static readonly int[][] s_keys = [[87, 265], [83, 264], [65, 263], [68, 262], [81, Mouse + 1], [82, Mouse], [32], [67], [], [], [], [], [80]];
    private static readonly int[][] s_pad =
    [
        [Stick, Pad + 12], [Stick + 1, Pad + 13], [Stick + 2, Pad + 14], [Stick + 3, Pad + 15], [Pad, Pad + 1], [Pad + 2, Pad + 3], [],
        [Pad + 11], [Stick + 4], [Stick + 5], [Stick + 6], [Stick + 7], [],
    ];

    /// <summary>The actions that were changed, by name.</summary>
    public Dictionary<string, int[]> Changed { get; set; } = [];
    /// <summary>How fast the camera turns, in percent of the usual.</summary>
    public int Speed { get; set; } = 100;
    /// <summary>Pushing up looks down.</summary>
    public bool Invert { get; set; }
    /// <summary>How far a stick goes before it counts, in percent; 0 follows content/controls.json.</summary>
    public int DeadZone { get; set; }

    public int[] Of(Act act, bool pad) => Changed.TryGetValue(act.ToString(), out int[]? own) ? own : (pad ? s_pad : s_keys)[(int)act];

    /// <summary>
    /// Puts an input in one of the places of an action. The same input again empties the place. One that another action uses changes
    /// places with what was here. Returns that other action.
    /// </summary>
    public Act? Set(Act act, int slot, int input, bool pad)
    {
        List<int> mine = [.. Of(act, pad)];
        int old = slot < mine.Count ? mine[slot] : 0;
        if (old == input) { mine.RemoveAt(slot); Changed[act.ToString()] = [.. mine]; return null; }
        // Twice in the same action: the two places change with each other.
        int here = mine.IndexOf(input);
        if (here >= 0) { if (old != 0) mine[here] = old; else mine.RemoveAt(here); }
        Act? other = null;
        if (here < 0)
            foreach (Act each in Enum.GetValues<Act>())
            {
                if (each == act || Array.IndexOf(Of(each, pad), input) is not (>= 0 and int at)) continue;
                List<int> theirs = [.. Of(each, pad)];
                if (old != 0) theirs[at] = old; else theirs.RemoveAt(at);
                Changed[each.ToString()] = [.. theirs];
                other = each;
            }
        if (old != 0) mine[slot] = input; else mine.Add(input);
        Changed[act.ToString()] = [.. mine.Take(Slots)];
        return other;
    }

    internal void Mend()
    {
        Changed = (Changed ?? []).Where(c => c.Value is not null && Enum.TryParse(c.Key, out Act act) && Enum.IsDefined(act)).ToDictionary(c => c.Key, c => c.Value.Take(Slots).ToArray());
        Speed = Math.Clamp(Speed, 25, 300);
        DeadZone = Math.Clamp(DeadZone, 0, 60);
    }
}

/// <summary>How strong the vibration is; the numbers of each are in content/controls.json.</summary>
public enum VibrationLevel { Normal, Low, VeryLow, Off }

/// <summary>One of the five vibrations: pulses in a row, each with its seconds and the strength of the heavy and of the light motor.</summary>
public sealed record VibrationDef(string Id, float[] Seconds, float[] Heavy, float[] Light, float Rest, float Gap)
{
    /// <summary>From the one that gives way to all the others to the one that none interrupts.</summary>
    public static readonly string[] Used = ["touch", "hit", "alert", "prize", "blast"];
}
