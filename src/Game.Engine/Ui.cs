using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Immediate-mode panels and buttons; a button reports a tap released inside it.</summary>
public sealed class Ui(GameFont font)
{
    public static readonly Color Panel = new(22, 26, 54, 255);
    public static readonly Color Border = new(60, 127, 140, 255);
    public static readonly Color Bright = new(168, 236, 224, 255);
    public static readonly Color Soft = new(150, 160, 200, 255);
    public static readonly Color Gold = new(255, 216, 80, 255);

    private readonly List<Rectangle> _areas = [];

    public Vector2? Tap { get; private set; }

    /// <summary>Starts a frame with the tap that its buttons may take.</summary>
    public void Begin(Vector2? tap)
    {
        Tap = tap;
        _areas.Clear();
    }

    /// <summary>Whether this place is on a button of the last frame.</summary>
    public bool Over(Vector2 at) => _areas.Exists(a => Raylib.CheckCollisionPointRec(at, a));

    public ScreenProbe? Probe { get; set; }

    public static void Box(int x, int y, int w, int h, Color fill, Color border)
    {
        Raylib.DrawRectangle(x, y, w, h, border);
        Raylib.DrawRectangle(x + 1, y + 1, w - 2, h - 2, fill);
    }

    public bool Hit(int x, int y, int w, int h, string label = "")
    {
        _areas.Add(new Rectangle(x, y, w, h));
        Probe?.Touch.Add((new Rectangle(x, y, w, h), label));
        if (Tap is not { } t || t.X < x || t.Y < y || t.X >= x + w || t.Y >= y + h) return false;
        Tap = null; // one tap, one button
        return true;
    }

    public bool Button(int x, int y, int w, int h, string label, Color? border = null)
    {
        Box(x, y, w, h, Panel, border ?? Border);
        font.Center(label, x + w / 2, y + (h - GameFont.LineHeight) / 2, Bright);
        return Hit(x, y, w, h, label);
    }
}
