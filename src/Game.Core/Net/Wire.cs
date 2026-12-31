using System.Numerics;

namespace Game.Core.Net;

public enum CommandKind : byte { Choose, Ban, Reroll, Skip, GoOn, Split, Hold }

/// <summary>Something a player asked for besides moving. It travels inside the frames, so everyone does it at the same step.</summary>
public readonly record struct Command(CommandKind Kind, byte Value, byte Serial = 0);

/// <summary>
/// One step of a co-op run as bytes: the number of commands, three bytes per player (direction, strength and buttons,
/// last input used) and four bytes per command (player, kind, value, decision).
/// </summary>
public static class Wire
{
    private const byte RollBit = 16, UltBit = 32, AwayBit = 64;

    /// <summary>Controls as two bytes. Every device plays the packed value, never the original.</summary>
    public static ushort Pack(in InputSnapshot input, bool away = false)
    {
        float length = MathF.Min(1, DetMath.Length(input.Move));
        int strength = (int)DetMath.Round(length * 15);
        int angle = strength == 0 ? 0 : (int)DetMath.Round(DetMath.Atan2(input.Move.Y, input.Move.X) / MathF.Tau * 256) & 255;
        return (ushort)(angle | (strength | (input.Roll ? RollBit : 0) | (input.Ult ? UltBit : 0) | (away ? AwayBit : 0)) << 8);
    }

    public static InputSnapshot Unpack(ushort packed)
    {
        int bits = packed >> 8;
        float a = (packed & 255) * MathF.Tau / 256, strength = (bits & 15) / 15f;
        return new InputSnapshot(new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * strength, (bits & RollBit) != 0, (bits & UltBit) != 0);
    }

    public static bool IsAway(ushort packed) => (packed >> 8 & AwayBit) != 0;

    /// <summary>Two inputs in the time of one: the newer direction, and no button is lost.</summary>
    public static ushort Merge(ushort older, ushort newer) => (ushort)(newer | older & (RollBit | UltBit) << 8);

    /// <summary>The same direction with the buttons released.</summary>
    public static ushort Hold(ushort packed) => (ushort)(packed & ~((RollBit | UltBit) << 8));

    public static byte[] Frame(ReadOnlySpan<ushort> inputs, ReadOnlySpan<byte> used, List<(int Player, Command Command)> commands)
    {
        int count = Math.Min(commands.Count, 255), at = 1;
        var frame = new byte[1 + inputs.Length * 3 + count * 4];
        frame[0] = (byte)count;
        for (int i = 0; i < inputs.Length; i++)
        {
            frame[at++] = (byte)inputs[i];
            frame[at++] = (byte)(inputs[i] >> 8);
            frame[at++] = used[i];
        }
        for (int i = 0; i < count; i++)
        {
            (int player, Command c) = commands[i];
            frame[at++] = (byte)player;
            frame[at++] = (byte)c.Kind;
            frame[at++] = c.Value;
            frame[at++] = c.Serial;
        }
        return frame;
    }

    public static int FrameLength(byte commands, int players) => 1 + players * 3 + commands * 4;

    /// <summary>Plays one frame. Returns the last input of the local player that it used.</summary>
    public static byte Play(Simulation sim, byte[] frame)
    {
        Span<byte> used = stackalloc byte[sim.Players.Length];
        Play(sim, frame, used);
        return used[sim.Local];
    }

    /// <summary>Plays one frame and writes, for each player, the last input number the host used.</summary>
    public static void Play(Simulation sim, byte[] frame, Span<byte> used)
    {
        int players = sim.Players.Length;
        if (frame.Length < 1 + players * 3) throw new InvalidDataException("frame");
        int commands = frame[0];
        if (frame.Length < 1 + players * 3 + commands * 4) throw new InvalidDataException("frame");
        int at = 1 + players * 3;
        for (int i = 0; i < commands; i++, at += 4)
            Apply(sim, frame[at], new Command((CommandKind)frame[at + 1], frame[at + 2], frame[at + 3]));
        Span<InputSnapshot> inputs = stackalloc InputSnapshot[players];
        for (int i = 0; i < players; i++)
        {
            ushort packed = (ushort)(frame[1 + i * 3] | frame[2 + i * 3] << 8);
            inputs[i] = Unpack(packed);
            sim.Players[i].Away = IsAway(packed);
            if (i < used.Length) used[i] = frame[3 + i * 3];
        }
        sim.StepAll(inputs);
    }

    private static void Apply(Simulation sim, int player, Command command)
    {
        if (player >= sim.Players.Length) return;
        sim.Use(player);
        PlayerState p = sim.Player;
        // A choice made while the time ran out must not fall on the cards that came next.
        bool current = p.Decision is not null && (byte)p.DecisionSerial == command.Serial;
        switch (command.Kind)
        {
            case CommandKind.Choose: if (current) sim.Choose(command.Value); break;
            case CommandKind.Ban: if (current) sim.Ban(command.Value); break;
            case CommandKind.Reroll: if (current) sim.Reroll(); break;
            case CommandKind.Skip: if (current) sim.Skip(); break;
            case CommandKind.GoOn: sim.GoOnPlaying(); break;
            case CommandKind.Hold: sim.Hold(player, command.Value != 0); break;
            case CommandKind.Split: sim.SetSplit(player, command.Value != 0); break;
        }
        sim.Use(0);
    }
}
