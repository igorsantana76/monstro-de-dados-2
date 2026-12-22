using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>What a frame put on the panel, in virtual pixels. Kept only while the tests ask for it.</summary>
public sealed class ScreenProbe
{
    public List<(Rectangle Area, string Label)> Touch { get; } = [];
    public List<(string Text, Vector2 At)> Text { get; } = [];
    public List<(Rectangle Area, string Name)> Icons { get; } = [];
    /// <summary>The panel, as a picture.</summary>
    public Texture2D Panel { get; internal set; }
    /// <summary>The 3D scene, as a picture.</summary>
    public Texture2D World { get; internal set; }
    public PixelViewport View { get; internal set; }
    public GamepadLayout? Gamepad { get; internal set; }
    public Scene Scene { get; internal set; }

    /// <summary>Leaves the 3D scene out, which is slow without a graphics card.</summary>
    public bool FlatOnly { get; init; } = true;

    internal void Clear() { Touch.Clear(); Text.Clear(); Icons.Clear(); }
}
