using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>What a frame put on the panel, in virtual pixels. Kept only while the tests ask for it.</summary>
public sealed class ScreenProbe
{
    public List<(Rectangle Area, string Label)> Touch { get; } = [];
    public List<(string Text, Vector2 At, float Times)> Text { get; } = []; // the size of the letters, 1 for the usual one
    public List<(Rectangle Area, string Name)> Icons { get; } = [];
    /// <summary>The boss cards, in virtual pixels.</summary>
    public List<Rectangle> Boxes { get; } = [];
    /// <summary>The life bars drawn by the HUD: full rectangle, base fill and the extra shield fill.</summary>
    public List<(Rectangle Area, Color Color, float Fill, Color ExtraColor, float ExtraFill)> Bars { get; } = [];
    /// <summary>The panel, as a picture.</summary>
    public Texture2D Panel { get; internal set; }
    /// <summary>The 3D scene, as a picture.</summary>
    public Texture2D World { get; internal set; }
    public PixelViewport View { get; internal set; }
    public GamepadLayout? Gamepad { get; internal set; }
    public Scene Scene { get; internal set; }

    /// <summary>Leaves the 3D scene out, which is slow without a graphics card.</summary>
    public bool FlatOnly { get; init; } = true;

    internal void Clear() { Touch.Clear(); Text.Clear(); Icons.Clear(); Boxes.Clear(); Bars.Clear(); }
}
