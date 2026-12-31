using System.Numerics;
using Game.Core;

namespace Game.Engine;

/// <summary>What the person used last. It decides what the screen shows.</summary>
public enum Device { Touch, Keys, Pad }

/// <summary>What is written on the buttons of a controller. The map of buttons is by place and each kind has its own.</summary>
public enum PadKind { Xbox, PlayStation, Nintendo, Other }

/// <summary>Which controller it is, for its picture: two of the same kind can be of different shapes.</summary>
public enum PadLook { ByKind, Xbox, DualShock, DualSense, Pro, JoyCons, JoyConLeft, JoyConRight, Handheld, Other }

/// <summary>One controller now, in the order of the web's standard gamepad: 0 to 3 below, right, left and above; 4 to 7 shoulders and triggers;
/// 8 and 9 select and start; 10 and 11 the sticks pressed; 12 to 15 the cross, up, down, left and right.</summary>
public readonly record struct PadState(int Id, PadKind Kind, uint Buttons, Vector2 Left, Vector2 Right, string Stable = "", PadLook Look = PadLook.ByKind)
{
    /// <summary>From what a controller says of itself.</summary>
    public static PadKind KindOf(string name)
    {
        string low = name.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(low.Contains);
        if (Has("054c", "dualsense", "dualshock", "playstation", "ps3", "ps4", "ps5")) return PadKind.PlayStation;
        if (Has("057e", "nintendo", "joy-con", "pro controller", "switch")) return PadKind.Nintendo;
        return Has("045e", "xbox", "xinput", "x-box") ? PadKind.Xbox : PadKind.Other;
    }

    /// <summary>Which one of its kind, from the same name. The numbers are those that the makers give to each model.</summary>
    public static PadLook LookOf(string name)
    {
        string low = name.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(low.Contains);
        switch (KindOf(name))
        {
            case PadKind.Xbox: return PadLook.Xbox;
            case PadKind.PlayStation: return Has("dualsense", "ps5", "0ce6", "0df2") ? PadLook.DualSense : PadLook.DualShock;
            case PadKind.Nintendo:
                if (Has("handheld")) return PadLook.Handheld;
                if (Has("l/r", "l+r", "dual joy", "200e", "2068")) return PadLook.JoyCons;
                if (Has("(l)", "left", "2006", "2067")) return PadLook.JoyConLeft;
                if (Has("(r)", "right", "2007", "2066")) return PadLook.JoyConRight;
                return Has("joy-con") ? PadLook.JoyCons : PadLook.Pro;
            default: return PadLook.Other;
        }
    }

    /// <summary>The picture to show, also when nobody said which model it is.</summary>
    public PadLook Shape => Look != PadLook.ByKind ? Look : Kind switch { PadKind.Xbox => PadLook.Xbox, PadKind.PlayStation => PadLook.DualShock, PadKind.Nintendo => PadLook.Pro, _ => PadLook.Other };

    /// <summary>One Joy-Con alone, held lying down. The console tells its stick and its buttons as if it stood up:
    /// here they turn with it, so that up is up and the four buttons are where the thumb finds them. Browsers and SDL already do it.</summary>
    public PadState LyingDown()
    {
        if (Look is not (PadLook.JoyConLeft or PadLook.JoyConRight)) return this;
        bool left = Look == PadLook.JoyConLeft;
        // From south, east, west and north of the hand to what the console calls each one.
        ReadOnlySpan<int> from = left ? [14, 13, 12, 15] : [1, 3, 0, 2];
        uint buttons = 0;
        for (int i = 0; i < from.Length; i++) if (Down(from[i])) buttons |= 1u << i;
        if (Down(8) || Down(9)) buttons |= 1u << 9; // the only one of the middle that it has
        if (Down(10) || Down(11)) buttons |= 1u << 10;
        if (Down(left ? 4 : 5)) buttons |= 1u << 4;
        if (Down(left ? 6 : 7)) buttons |= 1u << 5;
        return this with { Buttons = buttons, Left = left ? new(Left.Y, -Left.X) : new(-Right.Y, Right.X), Right = Vector2.Zero };
    }

    /// <summary>The buttons that accept and go back in the menus: below and right, and the other way round on a Nintendo controller, where A is the one on the right.</summary>
    public static int Accept(PadKind kind) => kind == PadKind.Nintendo ? 1 : 0;
    public static int Return(PadKind kind) => 1 - Accept(kind);

    public bool Down(int button) => (Buttons >> button & 1) != 0;

    /// <summary>How far an input is pressed, from 0 to 1.</summary>
    public float Value(int input)
    {
        if (input is >= InputMap.Pad and < InputMap.Pad + 32) return Down(input - InputMap.Pad) ? 1 : 0;
        Vector2 stick = input < InputMap.Stick + 4 ? Left : Right;
        return Math.Clamp(((input - InputMap.Stick) % 4) switch { 0 => -stick.Y, 1 => stick.Y, 2 => -stick.X, _ => stick.X }, 0, 1);
    }

    /// <summary>The sticks without their middle, where a worn one drifts; beyond it the whole way counts.</summary>
    public PadState Rested(float dead)
    {
        Vector2 Rest(Vector2 at) => at.Length() is var far && far <= dead ? Vector2.Zero : at / far * Math.Min(1, (far - dead) / (1 - dead));
        return this with { Left = Rest(Left), Right = Rest(Right) };
    }
}

/// <summary>What one person asked for in a frame, whatever the device.</summary>
/// <param name="Used">Something of the device was pressed or moved.</param>
public readonly record struct Asked(Vector2 Move, Vector2 Look, bool Roll, bool Ult, bool View, bool Pause, bool Used);

/// <summary>Turns the keys or the buttons of one person into what they ask for. Several people at once have one each.</summary>
public sealed class MapReader
{
    private readonly int[] _down = new int[InputMap.Actions];
    private double _since;
    private bool _spent = true;

    /// <param name="value">How far an input is pressed.</param>
    /// <param name="playing">False in the menus: what is held there must be let go before it rolls or casts.</param>
    public Asked Read(Func<int, float> value, InputMap map, bool pad, double now, float hold, bool playing)
    {
        Span<float> far = stackalloc float[InputMap.Actions];
        Span<bool> pressed = stackalloc bool[InputMap.Actions];
        bool used = false;
        for (int a = 0; a < InputMap.Actions; a++)
        {
            int down = 0;
            foreach (int input in map.Of((Act)a, pad))
            {
                float each = value(input);
                far[a] = MathF.Max(far[a], each);
                if (each > 0.5f) down++;
            }
            pressed[a] = down > _down[a];
            _down[a] = down;
            used |= pressed[a] || far[a] > 0.3f;
        }
        bool held = _down[(int)Act.Both] > 0, roll = pressed[(int)Act.Roll], ult = pressed[(int)Act.Ult];
        if (pressed[(int)Act.Both]) (_since, _spent) = (now, false);
        if (!playing) (_spent, roll, ult) = (true, false, false);
        if (!_spent && held && now - _since >= hold) (ult, _spent) = (true, true);
        if (!_spent && !held) (roll, _spent) = (true, true);

        Vector2 move = new(far[(int)Act.Right] - far[(int)Act.Left], far[(int)Act.Down] - far[(int)Act.Up]);
        if (move.Length() > 1) move = Vector2.Normalize(move);
        Vector2 look = new(far[(int)Act.LookRight] - far[(int)Act.LookLeft], far[(int)Act.LookDown] - far[(int)Act.LookUp]);
        if (look.Length() > 1) look = Vector2.Normalize(look);
        if (map.Invert) look.Y = -look.Y;
        return new Asked(move, look * (map.Speed / 100f), roll, ult, pressed[(int)Act.View], pressed[(int)Act.Pause], used);
    }
}

/// <summary>What a controller asks of a menu: a step of the highlight, to accept, to go back, and a page to the sides.</summary>
public readonly record struct MenuPress(Vector2 Step, bool Confirm, bool Back, int Page);

/// <summary>One controller, read for the run and for the menus.</summary>
public sealed class PadReader
{
    private readonly MapReader _map = new();
    private uint _was = uint.MaxValue; // what is already down when it appears does not count
    private Vector2 _way;
    private double _next;

    public PadState State { get; private set; }
    /// <summary>Seen in this frame.</summary>
    public bool Present { get; set; }
    public Asked Asked { get; private set; }
    public MenuPress Menu { get; private set; }
    /// <summary>The first input pressed in this frame, or 0: for choosing buttons.</summary>
    public int Fresh { get; private set; }
    /// <summary>A button went down in this frame.</summary>
    public bool Pressed(int button) => State.Down(button) && (_was >> button & 1) == 0;
    /// <summary>The pad appeared already holding a button: a press on a newly connected controller counts once.</summary>
    public bool StartedPressed { get; private set; }

    private uint _before = uint.MaxValue;
    private int _tilted = -1;
    private bool _first = true;

    public void Read(PadState raw, InputMap map, Controls c, double now, bool playing)
    {
        _was = _before;
        PadState s = State = raw.Rested(map.DeadZone > 0 ? map.DeadZone / 100f : c.PadDeadZone);
        _before = s.Buttons;
        Asked = _map.Read(s.Value, map, true, now, c.HoldForUlt, playing);
        // Start always pauses, whatever was changed.
        if (Pressed(9)) Asked = Asked with { Pause = true, Used = true };

        Vector2 way = new((s.Down(15) ? 1 : 0) - (s.Down(14) ? 1 : 0), (s.Down(13) ? 1 : 0) - (s.Down(12) ? 1 : 0));
        if (way == Vector2.Zero && s.Left.Length() > 0.5f)
            way = MathF.Abs(s.Left.X) > MathF.Abs(s.Left.Y) ? new(MathF.Sign(s.Left.X), 0) : new(0, MathF.Sign(s.Left.Y));
        if (way.X != 0) way.Y = 0;
        Vector2 step = Vector2.Zero;
        if (way != _way) { step = way; _next = now + c.PadRepeatFirst; }
        else if (way != Vector2.Zero && now >= _next) { step = way; _next = now + c.PadRepeat; }
        _way = way;
        Menu = new MenuPress(step, Pressed(PadState.Accept(s.Kind)), Pressed(PadState.Return(s.Kind)), Pressed(4) ? -1 : Pressed(5) ? 1 : 0);
        // A browser shows a controller only when one of its buttons is pressed: that press does nothing else, but it counts as use.
        bool any = _first ? s.Buttons != 0 : (s.Buttons & ~_was) != 0;
        StartedPressed = _first && s.Buttons != 0;
        _first = false;
        Asked = Asked with { Used = Asked.Used || any };

        Fresh = 0;
        for (int b = 0; b < 32; b++) if (Pressed(b)) { Fresh = InputMap.Pad + b; break; }
        int tilted = -1;
        for (int a = 0; a < 8; a++) if (raw.Value(InputMap.Stick + a) > 0.7f) tilted = a;
        if (Fresh == 0 && tilted >= 0 && _tilted < 0) Fresh = InputMap.Stick + tilted;
        if (tilted >= 0 || raw.Left.Length() < 0.3f && raw.Right.Length() < 0.3f) _tilted = tilted;
    }
}

/// <summary>Plays one vibration at a time, pulse by pulse, on a controller, or whole on a phone. Behind them another may go on and grow; it waits while one of them plays.</summary>
public sealed class Vibrator
{
    private readonly Dictionary<string, double> _last = [];
    private VibrationDef? _now;
    private int _pulse;
    private double _next;
    private float _strength;
    private int _pad;

    // The one behind: its strength now, and the time between two pulses where only pulses can be made.
    private (float Heavy, float Light, float Every, int Pad)? _behind, _felt;
    private double _nextBehind;
    private float _shortest;
    /// <summary>Seconds that a controller keeps a strength when nothing renews it, so that a stopped game never leaves it running.</summary>
    private const float Kept = 0.3f;


    /// <summary>For automated checks: the last one that was played.</summary>
    public string Last { get; private set; } = "";
    public Action<string>? Played { get; set; }

    /// <param name="pad">The controller, or -1 for the phone itself.</param>
    /// <param name="strength">From 0 to 1, for the level that the person chose.</param>
    public void Play(VibrationDef def, float strength, double now, Platform platform, int pad, float shortest)
    {
        if (strength <= 0 || _last.TryGetValue(def.Id, out double last) && now >= last && now - last < def.Gap) return;
        // A weaker one never cuts a stronger one.
        if (_now is { } busy && Array.IndexOf(VibrationDef.Used, def.Id) < Array.IndexOf(VibrationDef.Used, busy.Id)) return;
        _last[def.Id] = now;
        Last = def.Id;
        Played?.Invoke(def.Id);
        (_now, _pulse, _next, _strength, _pad, _felt) = (def, 0, now, strength, pad, null);
        if (pad >= 0) { Update(now, platform); return; }
        // Where only the time can be chosen, a weaker pulse is a shorter one.
        var pulses = new List<(int, int)>();
        for (int i = 0; i < def.Seconds.Length; i++)
        {
            float power = strength * MathF.Max(def.Heavy[i], def.Light[i]);
            float on = power <= 0 ? 0 : platform.PhoneHasStrength ? def.Seconds[i] : MathF.Min(def.Seconds[i], MathF.Max(shortest, def.Seconds[i] * power)), off = def.Seconds[i] - on + def.Rest;
            pulses.Add(((int)MathF.Round(on * 1000), Math.Clamp((int)MathF.Round(power * 255), 1, 255)));
            if (i < def.Seconds.Length - 1 && off > 0.001f) pulses.Add(((int)MathF.Round(off * 1000), 0));
        }
        platform.VibratePhone(pulses);
        (_pulse, _next) = (def.Seconds.Length, now + def.Seconds.Sum() + def.Rest * (def.Seconds.Length - 1));
    }

    /// <summary>Sets the one behind for this frame, or none.</summary>
    /// <param name="part">How far it has grown, from 0 to 1.</param>
    /// <param name="strength">From 0 to 1, for the level that the person chose.</param>
    public void Behind(VibrationDef? def, float part, float strength, int pad, float shortest)
    {
        _shortest = shortest;
        _behind = def is null || strength <= 0 ? null : (Grown(def.Heavy) * strength, Grown(def.Light) * strength, Grown(def.Seconds), pad);
        float Grown(float[] ends) => ends[0] + (ends[^1] - ends[0]) * Math.Clamp(part, 0, 1);
    }

    /// <summary>For automated checks: the strength of the one behind.</summary>
    public float Under => _behind is { } b ? MathF.Max(b.Heavy, b.Light) : 0;

    /// <summary>Once per frame.</summary>
    public void Update(double now, Platform platform)
    {
        if (_now is null) UpdateBehind(now, platform);
        if (_now is not { } def || now < _next) return;
        if (_pulse >= def.Seconds.Length) { _now = null; UpdateBehind(now, platform); return; }
        platform.Rumble(_pad, def.Heavy[_pulse] * _strength, def.Light[_pulse] * _strength, def.Seconds[_pulse]);
        _next = now + def.Seconds[_pulse++] + def.Rest;
    }

    private void UpdateBehind(double now, Platform platform)
    {
        if (_behind is not { } b)
        {
            if (_felt is { } was) { if (was.Pad >= 0) platform.Rumble(was.Pad, 0, 0, 0); else platform.VibratePhone([]); }
            _felt = null;
            return;
        }
        if (b.Pad >= 0)
        {
            if (_felt is { } f && f.Pad == b.Pad && now < _nextBehind && MathF.Abs(f.Heavy - b.Heavy) < 0.02f && MathF.Abs(f.Light - b.Light) < 0.02f) return;
            platform.Rumble(b.Pad, b.Heavy, b.Light, Kept);
            (_felt, _nextBehind) = (b, now + Kept / 2);
            return;
        }
        // Where only the time can be chosen it grows as pulses that are longer and closer together.
        if (_felt is not null && now < _nextBehind) return;
        float power = MathF.Max(b.Heavy, b.Light), on = platform.PhoneHasStrength ? b.Every * 0.7f : MathF.Max(_shortest, b.Every * power * 0.7f);
        platform.VibratePhone([((int)MathF.Round(on * 1000), Math.Clamp((int)MathF.Round(power * 255), 1, 255))]);
        (_felt, _nextBehind) = (b, now + b.Every);
    }

    public void Stop(Platform platform)
    {
        _behind = null;
        UpdateBehind(0, platform);
        if (_now is not null && _pad >= 0) platform.Rumble(_pad, 0, 0, 0);
        else if (_now is not null) platform.VibratePhone([]);
        _now = null;
    }
}
