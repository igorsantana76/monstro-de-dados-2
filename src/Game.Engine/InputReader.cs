using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Floating joystick (touch or mouse) plus WASD/arrows, read once per frame.</summary>
public sealed class InputReader
{
    public const float StickRadius = 22f; // virtual pixels
    private const float DeadZone = 0.15f;
    private const int Mouse = -1;

    private int _pointerId;
    private bool _ignoreUntilReleased;

    public bool StickActive { get; private set; }
    public Vector2 StickOrigin { get; private set; }
    public Vector2 StickOffset { get; private set; }

    /// <summary>True on the frame a finger or the mouse button goes down.</summary>
    public bool Pressed { get; private set; }

    /// <summary>Drops any held control. A finger still on the glass must lift before it counts again.</summary>
    public void Clear()
    {
        StickActive = false;
        _ignoreUntilReleased = true;
    }

    public InputSnapshot Read(in PixelViewport viewport)
    {
        ReadPointer(viewport);
        Vector2 move = StickActive ? StickOffset / StickRadius : Vector2.Zero;
        if (move.Length() < DeadZone) move = Vector2.Zero;

        Vector2 keys = new(
            Axis(KeyboardKey.D, KeyboardKey.Right) - Axis(KeyboardKey.A, KeyboardKey.Left),
            Axis(KeyboardKey.S, KeyboardKey.Down) - Axis(KeyboardKey.W, KeyboardKey.Up));
        if (keys != Vector2.Zero) move = Vector2.Normalize(keys);
        return new InputSnapshot(move);
    }

    private void ReadPointer(in PixelViewport viewport)
    {
        Pressed = false;
        bool down = TryFindPointer(out int id, out Vector2 physical);
        if (!down)
        {
            StickActive = false;
            _ignoreUntilReleased = false;
            return;
        }
        if (_ignoreUntilReleased) return;

        Vector2 position = viewport.ToVirtual(physical);
        if (!StickActive)
        {
            Pressed = StickActive = true;
            _pointerId = id;
            StickOrigin = position;
        }
        Vector2 offset = position - StickOrigin;
        float length = offset.Length();
        StickOffset = length > StickRadius ? offset * (StickRadius / length) : offset;
    }

    /// <summary>Follows the finger that started the stick; other fingers are ignored.</summary>
    private bool TryFindPointer(out int id, out Vector2 position)
    {
        int count = Raylib.GetTouchPointCount();
        for (int i = 0; i < count; i++)
        {
            id = Raylib.GetTouchPointId(i);
            if (StickActive && id != _pointerId) continue;
            position = Raylib.GetTouchPosition(i);
            return true;
        }
        id = Mouse;
        position = Raylib.GetMousePosition();
        bool wasTouch = StickActive && _pointerId != Mouse;
        return count == 0 && !wasTouch && Raylib.IsMouseButtonDown(MouseButton.Left);
    }

    private static int Axis(KeyboardKey a, KeyboardKey b) =>
        Raylib.IsKeyDown(a) || Raylib.IsKeyDown(b) ? 1 : 0;
}
