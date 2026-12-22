using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Where the on-screen controls sit, in virtual pixels.</summary>
public readonly record struct GamepadLayout(Vector2 Stick, Vector2 Roll, Vector2 Ult, float ButtonRadius, bool Floating);

/// <summary>
/// A virtual gamepad for several fingers at once (stick, roll and ult), taps for menus, and the keyboard:
/// WASD or arrows, space to roll, E or Q for the ult.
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
        public bool Stick, Button, Ignored;
    }

    private readonly Dictionary<int, Finger> _fingers = [];
    private Vector2? _pendingTap;
    private bool _roll, _ult, _mouseHeld;
    private PixelViewport _viewport;

    /// <summary>
    /// Set when the platform delivers pointer events itself through <see cref="Down"/>, <see cref="Drag"/> and
    /// <see cref="Up"/>. raylib's web touch count does not drop when a finger lifts, so the browser does this.
    /// </summary>
    public bool External { get; set; }

    /// <summary>Set while the run is being played; menus have no gamepad.</summary>
    public GamepadLayout? Gamepad { get; set; }

    public bool StickActive { get; private set; }
    public Vector2 StickOrigin { get; private set; }
    public Vector2 StickOffset { get; private set; }

    /// <summary>Where a short, still touch was released, in virtual pixels.</summary>
    public Vector2? Tap { get; private set; }

    /// <summary>Drops any held control. A finger still on the glass must lift before it counts again.</summary>
    public void Clear()
    {
        foreach (Finger f in _fingers.Values) { f.Ignored = true; f.Stick = false; }
        StickActive = _roll = _ult = false;
        Tap = _pendingTap = null;
    }

    /// <summary>A finger or the mouse button went down, in physical pixels.</summary>
    public void Down(int id, Vector2 physical, double now)
    {
        Vector2 at = _viewport.ToVirtual(physical);
        var finger = new Finger { Origin = at, Last = at, DownAt = now };
        _fingers[id] = finger;
        if (Gamepad is not { } pad) return;
        bool wide = _viewport.Wide;
        if (Vector2.Distance(at, pad.Roll) <= pad.ButtonRadius + 4) { _roll = true; finger.Button = true; }
        else if (Vector2.Distance(at, pad.Ult) <= pad.ButtonRadius + 4) { _ult = true; finger.Button = true; }
        else if (!StickActive && (pad.Floating ? at.Y > (wide ? 54 : 70) : Vector2.Distance(at, pad.Stick) <= StickCatch))
        {
            finger.Stick = StickActive = true;
            StickOrigin = pad.Floating ? at : pad.Stick;
            Move(at);
        }
    }

    public void Drag(int id, Vector2 physical)
    {
        if (!_fingers.TryGetValue(id, out Finger? finger) || finger.Ignored) return;
        finger.Last = _viewport.ToVirtual(physical);
        finger.Travel = MathF.Max(finger.Travel, Vector2.Distance(finger.Origin, finger.Last));
        if (finger.Stick) Move(finger.Last);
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
        if (!finger.Ignored && !finger.Button && now - finger.DownAt < TapSeconds && finger.Travel < TapSlop) _pendingTap = finger.Last;
    }

    public InputSnapshot Read(in PixelViewport viewport, double now)
    {
        _viewport = viewport;
        if (!External)
        {
            bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
            if (down && !_mouseHeld) Down(0, Raylib.GetMousePosition(), now);
            else if (down) Drag(0, Raylib.GetMousePosition());
            else if (_mouseHeld) Up(0, now);
            _mouseHeld = down;
        }
        Tap = _pendingTap;
        _pendingTap = null;

        Vector2 move = StickActive ? StickOffset / StickRadius : Vector2.Zero;
        if (move.Length() < DeadZone) move = Vector2.Zero;

        Vector2 keys = new(
            Axis(KeyboardKey.D, KeyboardKey.Right) - Axis(KeyboardKey.A, KeyboardKey.Left),
            Axis(KeyboardKey.S, KeyboardKey.Down) - Axis(KeyboardKey.W, KeyboardKey.Up));
        if (keys != Vector2.Zero) move = Vector2.Normalize(keys);
        bool roll = _roll || Raylib.IsKeyPressed(KeyboardKey.Space);
        bool ult = _ult || Raylib.IsKeyPressed(KeyboardKey.E) || Raylib.IsKeyPressed(KeyboardKey.Q);
        _roll = _ult = false;
        return new InputSnapshot(move, roll, ult);
    }

    private static int Axis(KeyboardKey a, KeyboardKey b) =>
        Raylib.IsKeyDown(a) || Raylib.IsKeyDown(b) ? 1 : 0;
}
