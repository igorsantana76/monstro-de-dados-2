using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Where the on-screen controls sit, in virtual pixels.</summary>
/// <param name="LaidDown">A phone on its side or a computer: only the right half turns the camera.</param>
public readonly record struct GamepadLayout(Vector2 Stick, Vector2 Roll, Vector2 Ult, float ButtonRadius, bool Floating, bool LaidDown = false);

/// <summary>
/// A virtual gamepad for several fingers at once (stick, roll and ult), taps for menus, and the keyboard:
/// WASD or arrows, space to roll, E or Q for the ult. With the camera behind the hero, a finger on the side without the stick or the mouse turns it.
/// </summary>
public sealed class InputReader
{
    public const float StickRadius = 20f; // virtual pixels
    private const float DeadZone = 0.15f;
    private const float TapSlop = 6f;
    private const float ArrowLook = 3; // virtual pixels per frame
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
    private bool _roll, _ult, _mouseHeld;
    private Vector2 _look, _lookMouse, _slide;
    private PixelViewport _viewport;

    /// <summary>
    /// Set when the platform delivers pointer events itself through <see cref="Down"/>, <see cref="Drag"/> and
    /// <see cref="Up"/>. raylib's web touch count does not drop when a finger lifts, so the browser does this.
    /// </summary>
    public bool External { get; set; }

    /// <summary>Set while the run is being played; menus have no gamepad.</summary>
    public GamepadLayout? Gamepad { get; set; }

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
        Tap = _pendingTap = _pendingThumb = _slideBegan = null;
        _look = _lookMouse = _slide = Vector2.Zero;
    }

    /// <summary>A finger or the mouse button went down, in physical pixels.</summary>
    public void Down(int id, Vector2 physical, double now)
    {
        Vector2 at = _viewport.ToVirtual(physical);
        var finger = new Finger { Origin = at, Last = at, DownAt = now };
        _fingers[id] = finger;
        if (Gamepad is not { } pad) { finger.Look = LookMode; return; }
        if (OneHand)
        {
            finger.Thumb = true;
            if (ThumbDown) return;
            (finger.Slide, _slideBegan) = (true, at);
            return;
        }
        bool wide = _viewport.Wide;
        if (Vector2.Distance(at, pad.Roll) <= pad.ButtonRadius + 4) { _roll = true; finger.Button = true; }
        else if (Vector2.Distance(at, pad.Ult) <= pad.ButtonRadius + 4) { _ult = true; finger.Button = true; }
        else if (LookMode && (pad.Floating || pad.LaidDown ? at.X > _viewport.Width / 2f : Vector2.Distance(at, pad.Stick) > StickCatch)) finger.Look = true;
        else if (!StickActive && (pad.Floating ? at.Y > (wide ? 54 : 70) && (!pad.LaidDown || at.X <= _viewport.Width / 2f) : Vector2.Distance(at, pad.Stick) <= StickCatch))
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
    public void Turn(Vector2 by) => _lookMouse += by;

    /// <summary>A button of a held mouse: the left one rolls, the right one casts.</summary>
    public void Click(bool left) { if (left) _roll = true; else _ult = true; }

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

    public InputSnapshot Read(in PixelViewport viewport, double now)
    {
        _viewport = viewport;
        if (!External && MouseHeld)
        {
            Turn(Raylib.GetMouseDelta());
            if (Raylib.IsMouseButtonPressed(MouseButton.Left)) Click(true);
            if (Raylib.IsMouseButtonPressed(MouseButton.Right)) Click(false);
        }
        else if (!External)
        {
            bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
            if (down && !_mouseHeld) Down(0, Raylib.GetMousePosition(), now);
            else if (down) Drag(0, Raylib.GetMousePosition());
            else if (_mouseHeld) Up(0, now);
            _mouseHeld = down;
        }
        Tap = _pendingTap;
        (ThumbTap, Slide, SlideBegan) = (_pendingThumb, _slide, _slideBegan);
        (_pendingTap, _pendingThumb, _slide, _slideBegan) = (null, null, Vector2.Zero, null);
        (Look, LookMouse, _look, _lookMouse) = (_look, _lookMouse, Vector2.Zero, Vector2.Zero);

        Vector2 move = StickActive ? StickOffset / StickRadius : Vector2.Zero;
        if (move.Length() < DeadZone) move = Vector2.Zero;

        Vector2 letters = Keys(KeyboardKey.A, KeyboardKey.D, KeyboardKey.W, KeyboardKey.S), arrows = Keys(KeyboardKey.Left, KeyboardKey.Right, KeyboardKey.Up, KeyboardKey.Down);
        // Behind the hero the arrows turn the camera, for a PC whose browser does not let the mouse be held.
        if (LookMode) Look += arrows * ArrowLook;
        Vector2 keys = LookMode ? letters : Vector2.Clamp(letters + arrows, -Vector2.One, Vector2.One);
        if (keys != Vector2.Zero) move = Vector2.Normalize(keys);
        bool roll = _roll || Raylib.IsKeyPressed(KeyboardKey.Space);
        bool ult = _ult || Raylib.IsKeyPressed(KeyboardKey.E) || Raylib.IsKeyPressed(KeyboardKey.Q);
        _roll = _ult = false;
        return new InputSnapshot(move, roll, ult);
    }

    private static Vector2 Keys(KeyboardKey left, KeyboardKey right, KeyboardKey up, KeyboardKey down) =>
        new(Raylib.IsKeyDown(right) - Raylib.IsKeyDown(left), Raylib.IsKeyDown(down) - Raylib.IsKeyDown(up));
}
