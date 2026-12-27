using System.Numerics;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Immediate-mode panels and buttons; a button reports a tap released inside it.</summary>
public sealed class Ui(GameFont font)
{
    /// <summary>The colours of the world on the screen, a little transparent so that it shows through.</summary>
    public static Color Panel { get; private set; } = new(22, 26, 54, 232);
    public static Color Border { get; private set; } = new(60, 127, 140, 255);
    public static readonly Color Bright = new(168, 236, 224, 255);
    public static readonly Color Soft = new(150, 160, 200, 255);
    public static readonly Color Gold = new(255, 216, 80, 255);
    /// <summary>Fichas, the money of a run: their own colour, apart from that of Ouro.</summary>
    public static readonly Color Token = new(112, 184, 255, 255);

    /// <summary>Panels and buttons take the colours of a world.</summary>
    public static void Dress(ThemeDef theme) => (Panel, Border) = (Hex(theme.Panel, 232), Hex(theme.Border, 255));

    private static Color Hex(string hex, byte alpha)
    {
        (float r, float g, float b) = ThemeDef.Color(hex);
        return new Color((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), alpha);
    }

    private readonly List<Rectangle> _areas = [];

    public Vector2? Tap { get; private set; }
    /// <summary>A button took the tap of this frame.</summary>
    public bool Took { get; private set; }

    /// <summary>Starts a frame with the tap that its buttons may take.</summary>
    public void Begin(Vector2? tap)
    {
        (Tap, Took) = (tap, false);
        _areas.Clear();
    }

    /// <summary>A tap anywhere that no button took.</summary>
    public bool TakeTap()
    {
        if (Tap is null) return false;
        (Tap, Took) = (null, true);
        return true;
    }

    /// <summary>Whether this place is on a button of the last frame.</summary>
    public bool Over(Vector2 at) => _areas.Exists(a => Raylib.CheckCollisionPointRec(at, a));

    public ScreenProbe? Probe { get; set; }

    public static void Box(int x, int y, int w, int h, Color fill, Color border)
    {
        Raylib.DrawRectangle(x, y, w, 1, border);
        Raylib.DrawRectangle(x, y + h - 1, w, 1, border);
        Raylib.DrawRectangle(x, y + 1, 1, h - 2, border);
        Raylib.DrawRectangle(x + w - 1, y + 1, 1, h - 2, border);
        Raylib.DrawRectangle(x + 1, y + 1, w - 2, h - 2, fill);
    }

    public bool Hit(int x, int y, int w, int h, string label = "")
    {
        _areas.Add(new Rectangle(x, y, w, h));
        Probe?.Touch.Add((new Rectangle(x, y, w, h), label));
        if (Tap is not { } t || t.X < x || t.Y < y || t.X >= x + w || t.Y >= y + h) return false;
        (Tap, Took) = (null, true); // one tap, one button
        return true;
    }

    public bool Button(int x, int y, int w, int h, string label, Color? border = null)
    {
        Box(x, y, w, h, Panel, border ?? Border);
        font.Center(label, x + w / 2, y + (h - GameFont.LineHeight) / 2, Bright);
        return Hit(x, y, w, h, label);
    }
}
