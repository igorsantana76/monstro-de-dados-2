using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Where the on-screen controls sit, in virtual pixels.</summary>
/// <param name="LaidDown">A phone on its side or a computer: only the right half turns the camera.</param>
public readonly record struct GamepadLayout(Vector2 Stick, Vector2 Roll, Vector2 Ult, float ButtonRadius, bool Floating, bool LaidDown = false);

/// <summary>
/// Everything that one person touches: a virtual gamepad for several fingers at once (stick, roll and ult), taps for menus, the keyboard
/// and the mouse, and the controllers. What each key and button does is in the <see cref="InputMap"/> of its device. With the camera behind
/// the hero, a finger on the side without the stick, the mouse or the right stick turns it.
/// </summary>
public sealed class InputReader
{
    public const float StickRadius = 20f; // virtual pixels
    private const float DeadZone = 0.15f;
    private const float TapSlop = 6f;
    private const double TapSeconds = 0.3;
    private const float StickCatch = 46f; // how far from the fixed stick a thumb may land

    private sealed class Finger
    {
        public Vector2 Origin, Last;
        public double DownAt;
        public float Travel;
        public bool Stick, Button, Look, Thumb, Slide, Ignored;
    }

    private readonly Dictionary<int, Finger> _fingers = [];
    private Vector2? _pendingTap;
    private Vector2? _pendingThumb, _slideBegan;
    private bool _roll, _ult;
    private int _mouse, _mouseFresh; // buttons of the mouse that count for the run, and those pressed since the last frame
    private int _mouseSeen; // the same as raylib tells them
    private readonly MapReader _keys = new();
    private readonly List<PadState> _states = [];
    private readonly List<PadReader> _pads = [];
    private readonly bool[] _keyWas = new bool[349];
    private Vector2 _look, _lookMouse, _slide;
    private PixelViewport _viewport;

    /// <summary>
    /// Set when the platform delivers pointer events itself through <see cref="Down"/>, <see cref="Drag"/> and
    /// <see cref="Up"/>. raylib's web touch count does not drop when a finger lifts, so the browser does this.
    /// </summary>
    public bool External { get; set; }

    /// <summary>Where the mouse is, in physical pixels, also with no button down; null after a touch.</summary>
    public Vector2? Hover { get; set; }

    /// <summary>What was used last.</summary>
    public Device Device { get => _used ?? _likely; private set => _used = value; }
    private Device? _used;
    private Device _likely;
    /// <summary>The controller in use, or the last one that was.</summary>
    public PadReader? Pad { get; private set; }
    /// <summary>The controller in use was turned off or unplugged in this frame.</summary>
    public bool PadLost { get; private set; }
    /// <summary>The kind of the last controller seen.</summary>
    public PadKind Kind { get; private set; }
    /// <summary>Every controller connected now, for local co-op seats.</summary>
    public IReadOnlyList<PadReader> Pads => _pads;
    /// <summary>The keyboard, mouse and touch alone, without the controller that drives the single-player hero.</summary>
    public InputSnapshot LocalInput { get; private set; }
    /// <summary>Whether the keyboard, mouse or touch did anything in this frame.</summary>
    public bool MainUsed { get; private set; }
    /// <summary>The first key, mouse button or controller button pressed in this frame, or 0; only looked for while <see cref="Listening"/>.</summary>
    public int Fresh { get; private set; }
    public bool Listening { get; set; }
    /// <summary>What a controller asks of the menus.</summary>
    public MenuPress Menu { get; private set; }
    /// <summary>What the keyboard alone asks of the menus: arrows/WASD, Enter/Space and Esc/Backspace.</summary>
    public MenuPress KeyMenu { get; private set; }
    public bool View { get; private set; }
    public bool Pause { get; private set; }
    /// <summary>How fast a stick or the keys turn the camera, from -1 to 1 for the usual speed.</summary>
    public Vector2 LookPad { get; private set; }
    /// <summary>Only the keyboard arrows/WASD look, for the keyboard seat in split view.</summary>
    public Vector2 KeysLook { get; private set; }

    /// <summary>Whether the mouse may take the stick and the buttons of the screen: only while they are there.</summary>
    public bool StickShown { get; set; } = true;
    public bool ButtonsShown { get; set; } = true;
    /// <summary>Whether a place is on a button of the panel.</summary>
    public Func<Vector2, bool> Over { get; set; } = _ => false;

    /// <summary>What it most likely is, until something is used.</summary>
    public void Expect(bool touch) => _likely = touch ? Device.Touch : Device.Keys;

    /// <summary>Set while the run is being played; menus have no gamepad.</summary>
    public GamepadLayout? Gamepad { get; set; }

    /// <summary>Set while somebody on this device plays the run, also when the fingers have no gamepad because their own hero is choosing.</summary>
    public bool Playing { get; set; }

    /// <summary>Set while several people share this device: then the keyboard may be of somebody else than the controller.</summary>
    public bool Several { get; set; }

    // Some systems repeat what the controller does as keys of the keyboard or as a mouse. For a moment after its use, those do not take its place.
    private double _padUsed = double.NegativeInfinity;
    private bool _echoes;
    private static bool MayEcho(int key) => (KeyboardKey)key is KeyboardKey.Up or KeyboardKey.Down or KeyboardKey.Left or KeyboardKey.Right
        or KeyboardKey.Enter or KeyboardKey.KpEnter or KeyboardKey.Space or KeyboardKey.Escape or KeyboardKey.Backspace;

    /// <summary>Set while a finger on the side without the stick, or anywhere without a gamepad, turns the camera.</summary>
    public bool LookMode { get; set; }

    /// <summary>Set while the pointer is hidden and held: it only turns the camera, and its buttons roll and cast.</summary>
    public bool MouseHeld { get; set; }

    /// <summary>How far the camera was asked to turn since the last frame: by fingers in virtual pixels, by a held mouse in its own.</summary>
    public Vector2 Look { get; private set; }
    public Vector2 LookMouse { get; private set; }

    /// <summary>Set while one thumb plays: no stick and no buttons to hold, only slides and taps anywhere.</summary>
    public bool OneHand { get; set; }

    /// <summary>One hand: how far the thumb slid since the last frame, where it came down in it, whether it is on the glass and where it tapped, in virtual pixels.</summary>
    public Vector2 Slide { get; private set; }
    public Vector2? SlideBegan { get; private set; }
    public bool ThumbDown => _fingers.Values.Any(f => f.Slide);
    public Vector2? ThumbTap { get; private set; }

    /// <summary>Where the thumb that plays with one hand is, and the finger on the stick.</summary>
    public Vector2? ThumbAt => _fingers.Values.FirstOrDefault(f => f.Slide)?.Last;
    public Vector2? StickFinger => _fingers.Values.FirstOrDefault(f => f.Stick)?.Last;

    public bool StickActive { get; private set; }
    public Vector2 StickOrigin { get; private set; }
    public Vector2 StickOffset { get; private set; }

    /// <summary>Where a short, still touch was released, in virtual pixels.</summary>
    public Vector2? Tap { get; private set; }

    /// <summary>Drops any held control. A finger still on the glass must lift before it counts again.</summary>
    public void Clear()
    {
        foreach (Finger f in _fingers.Values) { f.Ignored = true; f.Stick = f.Slide = false; }
        StickActive = _roll = _ult = false;
        _mouse = _mouseFresh = 0;
        Tap = _pendingTap = _pendingThumb = _slideBegan = null;
        _look = _lookMouse = _slide = Vector2.Zero;
    }

    /// <summary>A finger or the mouse button went down, in physical pixels.</summary>
    public void Down(int id, Vector2 physical, double now, bool mouse = false)
    {
        Device = mouse ? Device.Keys : Device.Touch;
        Vector2 at = _viewport.ToVirtual(physical);
        var finger = new Finger { Origin = at, Last = at, DownAt = now };
        _fingers[id] = finger;
        if (Gamepad is not { } pad) { finger.Look = LookMode; return; }
        // With the screen split, the controls are only in the half of who plays by touch; the other half still takes taps.
        if (at.X < 0 || at.Y < 0 || at.X > _viewport.Width || at.Y > _viewport.Height) return;
        if (OneHand && !mouse)
        {
            finger.Thumb = true;
            if (ThumbDown) return;
            (finger.Slide, _slideBegan) = (true, at);
            return;
        }
        bool wide = _viewport.Wide;
        bool buttons = !mouse || ButtonsShown, stick = !mouse || StickShown;
        if (buttons && Vector2.Distance(at, pad.Roll) <= pad.ButtonRadius + 4) { _roll = true; finger.Button = true; }
        else if (buttons && Vector2.Distance(at, pad.Ult) <= pad.ButtonRadius + 4) { _ult = true; finger.Button = true; }
        else if (LookMode && (pad.Floating || pad.LaidDown ? at.X > _viewport.Width / 2f : Vector2.Distance(at, pad.Stick) > StickCatch)) finger.Look = true;
        else if (stick && !StickActive && (pad.Floating ? at.Y > (wide ? 54 : 70) && (!pad.LaidDown || at.X <= _viewport.Width / 2f) : Vector2.Distance(at, pad.Stick) <= StickCatch))
        {
            finger.Stick = StickActive = true;
            StickOrigin = pad.Floating ? at : pad.Stick;
            Move(at);
        }
    }

    public void Drag(int id, Vector2 physical)
    {
        if (!_fingers.TryGetValue(id, out Finger? finger) || finger.Ignored) return;
        Vector2 before = finger.Last;
        finger.Last = _viewport.ToVirtual(physical);
        if (finger.Look) _look += finger.Last - before;
        if (finger.Slide) _slide += finger.Last - before;
        finger.Travel = MathF.Max(finger.Travel, Vector2.Distance(finger.Origin, finger.Last));
        if (finger.Stick) Move(finger.Last);
    }

    /// <summary>A held mouse moved, in its own pixels.</summary>
    public void Turn(Vector2 by)
    {
        _lookMouse += by;
        Moved(by);
    }

    /// <summary>The mouse moved, held or not. A knock on the table is not enough to leave the controller.</summary>
    public void Moved(Vector2 by)
    {
        if (Device == Device.Pad && by.Length() > 2 && !_echoes) Device = Device.Keys;
    }

    /// <summary>A button of the mouse, by the numbers of raylib: 0 left, 1 right, 2 middle. Call it after <see cref="Down"/>.</summary>
    public void Button(int button, bool down, Vector2 physical)
    {
        if (!down) { _mouse &= ~(1 << button); return; }
        if (Listening) Fresh = InputMap.Mouse + button;
        Device = Device.Keys;
        // Loose, the left one is also for the panel, for the controls on the screen, and for dragging the camera until the mouse is held.
        bool counts = MouseHeld || Gamepad is not null && !Over(_viewport.ToVirtual(physical))
            && (button != 0 || !LookMode && !_fingers.Values.Any(f => f.Stick || f.Button));
        if (!counts) return;
        _mouse |= 1 << button;
        _mouseFresh |= 1 << button;
    }

    private void Move(Vector2 at)
    {
        Vector2 offset = at - StickOrigin;
        float length = offset.Length();
        StickOffset = length > StickRadius ? offset * (StickRadius / length) : offset;
    }

    public void Up(int id, double now)
    {
        if (!_fingers.Remove(id, out Finger? finger)) return;
        if (finger.Stick) { StickActive = false; StickOffset = Vector2.Zero; }
        if (!finger.Ignored && !finger.Button && now - finger.DownAt < TapSeconds && finger.Travel < TapSlop)
        {
            _pendingTap = finger.Last;
            if (finger.Thumb) _pendingThumb = finger.Last;
        }
    }

    /// <summary>The mouse as raylib tells it, where the host sends no events.</summary>
    private void Poll(bool touch, double now)
    {
        Vector2 at = Raylib.GetMousePosition(), by = Raylib.GetMouseDelta();
        if (MouseHeld) Turn(by); else Moved(by);
        Hover = touch || MouseHeld ? null : at;
        for (int b = 0; b < 5; b++)
        {
            bool down = Raylib.IsMouseButtonDown((MouseButton)b), was = (_mouseSeen >> b & 1) != 0;
            if (b == 0 && !MouseHeld)
            {
                if (down && !was) Down(0, at, now, !touch);
                else if (down) Drag(0, at);
            }
            if (b == 0 && was && !down) Up(0, now);
            if (down != was && !touch) Button(b, down, at);
            _mouseSeen = down ? _mouseSeen | 1 << b : _mouseSeen & ~(1 << b);
        }
    }

    private void ReadPads(Platform platform, Profile profile, Controls c, double now)
    {
        PadLost = false;
        _states.Clear();
        platform.ReadPads(_states);
        foreach (PadReader pad in _pads) pad.Present = false;
        foreach (PadState state in _states)
        {
            PadReader? pad = _pads.Find(p => p.State.Id == state.Id);
            if (pad is null) _pads.Add(pad = new PadReader());
            pad.Present = true;
            pad.Read(state, profile.Map(state.Kind.ToString()), c, now, Playing);
            if (pad.Asked.Used) (Pad, Device, Kind, _padUsed) = (pad, Device.Pad, state.Kind, now);
        }
        if (Pad is { Present: false })
        {
            PadLost = Device == Device.Pad;
            if (PadLost) Device = platform.Touch ? Device.Touch : Device.Keys;
            Pad = null;
        }
        _pads.RemoveAll(p => !p.Present);
    }

    public InputSnapshot Read(in PixelViewport viewport, double now, Platform platform, Profile profile, Controls c)
    {
        _viewport = viewport;
        _echoes = !Several && now - _padUsed < c.PadEcho;
        if (!External) Poll(platform.Touch, now);
        InputMap map = profile.Map(KeysMap);
        int mouse = _mouse | _mouseFresh;
        _mouseFresh = 0;
        bool own = false; // something that is not only the controller again
        float Far(int input)
        {
            bool down = input >= InputMap.Mouse ? (mouse >> (input - InputMap.Mouse) & 1) != 0 : platform.KeyDown(input);
            own |= down && !(_echoes && MayEcho(input));
            return down ? 1 : 0;
        }
        Asked keys = _keys.Read(Far, map, false, now, c.HoldForUlt, Playing);
        bool escape = platform.KeyDown((int)KeyboardKey.Escape), leave = escape && !_keyWas[(int)KeyboardKey.Escape];
        if (keys.Used && own || leave && !_echoes) Device = Device.Keys;
        bool FreshKey(int key) => key >= 32 && key < _keyWas.Length && platform.KeyDown(key) && !_keyWas[key] && !(_echoes && MayEcho(key));
        Vector2 keyStep = Vector2.Zero;
        if (!Listening)
        {
            bool Any(Act act)
            {
                foreach (int input in map.Of(act, false))
                    if (input < InputMap.Mouse && FreshKey(input)) return true;
                return false;
            }
            if (Any(Act.Up)) keyStep.Y -= 1;
            if (Any(Act.Down)) keyStep.Y += 1;
            if (Any(Act.Left)) keyStep.X -= 1;
            if (Any(Act.Right)) keyStep.X += 1;
        }
        KeyMenu = new MenuPress(keyStep, !Listening && (FreshKey((int)KeyboardKey.Enter) || FreshKey(335) || FreshKey((int)KeyboardKey.Space)),
            !Listening && (FreshKey((int)KeyboardKey.Escape) || FreshKey((int)KeyboardKey.Backspace)), 0);
        if (KeyMenu != default) Device = Device.Keys;
        if (Listening)
            for (int k = 32; k < _keyWas.Length; k++)
                if (platform.KeyDown(k) && !_keyWas[k]) Fresh = k;
        for (int k = 32; k < _keyWas.Length; k++) _keyWas[k] = platform.KeyDown(k);
        ReadPads(platform, profile, c, now);
        Asked pad = Pad?.Asked ?? default;
        if (Listening && Pad is { Fresh: > 0 } fresh) Fresh = fresh.Fresh;
        Menu = Device == Device.Pad && Pad is { } held ? held.Menu : default;
        View = keys.View || pad.View;
        Pause = keys.Pause || pad.Pause || leave;
        LookPad = keys.Look + pad.Look;
        KeysLook = keys.Look;

        Tap = _pendingTap;
        (ThumbTap, Slide, SlideBegan) = (_pendingThumb, _slide, _slideBegan);
        (_pendingTap, _pendingThumb, _slide, _slideBegan) = (null, null, Vector2.Zero, null);
        (Look, LookMouse, _look, _lookMouse) = (_look, _lookMouse, Vector2.Zero, Vector2.Zero);

        Vector2 move = StickActive ? StickOffset / StickRadius : Vector2.Zero;
        if (move.Length() < DeadZone) move = Vector2.Zero;
        if (keys.Move != Vector2.Zero) move = keys.Move;
        bool localRoll = _roll || keys.Roll, localUlt = _ult || keys.Ult;
        LocalInput = new InputSnapshot(move, localRoll, localUlt);
        MainUsed = keys.Used || StickActive || localRoll || localUlt || Tap is not null;
        if (pad.Move != Vector2.Zero) move = pad.Move;
        bool roll = localRoll || pad.Roll;
        bool ult = localUlt || pad.Ult;
        _roll = _ult = false;
        return new InputSnapshot(move, roll, ult);
    }

    /// <summary>The name in the save of what was changed on the keyboard and the mouse.</summary>
    public const string KeysMap = "Keys";

    /// <summary>Asks for the next key or button; those already down must be let go first.</summary>
    public void Listen(Platform platform)
    {
        (Listening, Fresh) = (true, 0);
        for (int k = 32; k < _keyWas.Length; k++) _keyWas[k] = platform.KeyDown(k);
    }

    /// <summary>What was pressed while listening, taken once.</summary>
    public int TakeFresh()
    {
        (int fresh, Fresh) = (Fresh, 0);
        if (fresh != 0) Listening = false;
        return fresh;
    }
}
