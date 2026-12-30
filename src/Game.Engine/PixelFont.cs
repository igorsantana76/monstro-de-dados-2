using Raylib_cs;

namespace Game.Engine;

/// <summary>The numbers of the panel: life, bosses and clock.</summary>
public static class PixelFont
{
    public const int Height = 5;

    /// <summary>The drawn width in virtual pixels.</summary>
    public static int Width(string text) => (int)MathF.Ceiling(GlyphSheet.Width(text, GlyphSheet.Small));

    /// <summary>Ends at <paramref name="right"/>, and is written smaller where there is less room than it needs.</summary>
    public static void DrawBefore(string text, int right, int y, int room, int screen, Color color, ScreenProbe? probe = null)
    {
        float height = GlyphSheet.Small, width = GlyphSheet.Width(text, height);
        if (width > room)
        {
            height = GlyphSheet.Tight;
            width = GlyphSheet.Width(text, height);
            if (width > room) (height, width) = (height * room / width, room);
        }
        probe?.Text.Add((text, new System.Numerics.Vector2(right - width, y), width / GameFont.Width(text)));
        GlyphSheet.Draw(text, right - width, y + (Height - height) / 2, height, screen, color, false, default);
    }

    public static void Draw(string text, int x, int y, int screen, Color color, ScreenProbe? probe = null) => DrawBefore(text, x + Width(text), y, Width(text), screen, color, probe);
}
