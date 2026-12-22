using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Floating joystick (touch or mouse), taps and WASD/arrows, read once per frame.</summary>
public sealed class InputReader
{
    public const float StickRadius = 20f; // virtual pixels
    private const float DeadZone = 0.15f;
    private const float TapSlop = 6f;
    private const double TapSeconds = 0.3;

    private bool _ignoreUntilReleased, _held;
    private Vector2 _last;
    private Vector2? _pendingTap;
    private double _downAt;
    private float _travel;
    private PixelViewport _viewport;

    /// <summary>
    /// Set when the platform delivers pointer events itself through <see cref="Down"/>, <see cref="Drag"/> and
    /// <see cref="Up"/>. raylib's web touch count does not drop when a finger lifts, so the browser does this.
    /// </summary>
    public bool External { get; set; }

    public bool StickActive { get; private set; }
    public Vector2 StickOrigin { get; private set; }
    public Vector2 StickOffset { get; private set; }

    /// <summary>Where a short, still touch was released, in virtual pixels.</summary>
    public Vector2? Tap { get; private set; }

    /// <summary>Drops any held control. A finger still on the glass must lift before it counts again.</summary>
    public void Clear()
    {
        _ignoreUntilReleased = _held;
        StickActive = false;
        Tap = _pendingTap = null;
    }

    /// <summary>A finger or the mouse button went down, in physical pixels.</summary>
    public void Down(Vector2 physical, double now)
    {
        _held = true;
        if (_ignoreUntilReleased) return;
        StickActive = true;
        StickOrigin = _last = _viewport.ToVirtual(physical);
        StickOffset = Vector2.Zero;
        _downAt = now;
        _travel = 0;
    }

    public void Drag(Vector2 physical)
    {
        if (!StickActive) return;
        _last = _viewport.ToVirtual(physical);
        Vector2 offset = _last - StickOrigin;
        float length = offset.Length();
        _travel = MathF.Max(_travel, length);
        StickOffset = length > StickRadius ? offset * (StickRadius / length) : offset;
    }

    public void Up(double now)
    {
        if (StickActive && now - _downAt < TapSeconds && _travel < TapSlop) _pendingTap = _last;
        StickActive = _held = _ignoreUntilReleased = false;
    }

    public InputSnapshot Read(in PixelViewport viewport, double now)
    {
        _viewport = viewport;
        if (!External)
        {
            bool down = Raylib.IsMouseButtonDown(MouseButton.Left);
            if (down && !_held) Down(Raylib.GetMousePosition(), now);
            else if (down) Drag(Raylib.GetMousePosition());
            else if (_held) Up(now);
        }
        Tap = _pendingTap;
        _pendingTap = null;

        Vector2 move = StickActive ? StickOffset / StickRadius : Vector2.Zero;
        if (move.Length() < DeadZone) move = Vector2.Zero;

        Vector2 keys = new(
            Axis(KeyboardKey.D, KeyboardKey.Right) - Axis(KeyboardKey.A, KeyboardKey.Left),
            Axis(KeyboardKey.S, KeyboardKey.Down) - Axis(KeyboardKey.W, KeyboardKey.Up));
        if (keys != Vector2.Zero) move = Vector2.Normalize(keys);
        return new InputSnapshot(move, Raylib.IsKeyPressed(KeyboardKey.Space));
    }

    private static int Axis(KeyboardKey a, KeyboardKey b) =>
        Raylib.IsKeyDown(a) || Raylib.IsKeyDown(b) ? 1 : 0;
}
