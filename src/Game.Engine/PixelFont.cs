using System.Text;
using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// The 16-bit pixel numbers of the HUD: 3x5 block letters drawn one virtual pixel at a time, with a dark drop shadow.
/// Unlike the smooth TTF lettering, every pixel is a crisp block at any screen scale.
/// </summary>
public static class PixelFont
{
    public const int Height = 5, Glyph = 3, Advance = 4;
    private static readonly Color Shadow = new(8, 6, 20, 235);

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['0'] = ["111", "101", "101", "101", "111"],
        ['1'] = ["010", "110", "010", "010", "111"],
        ['2'] = ["111", "001", "111", "100", "111"],
        ['3'] = ["111", "001", "111", "001", "111"],
        ['4'] = ["101", "101", "111", "001", "001"],
        ['5'] = ["111", "100", "111", "001", "111"],
        ['6'] = ["111", "100", "111", "101", "111"],
        ['7'] = ["111", "001", "010", "010", "010"],
        ['8'] = ["111", "101", "111", "101", "111"],
        ['9'] = ["111", "101", "111", "001", "111"],
        [','] = ["000", "000", "000", "001", "010"],
        ['.'] = ["000", "000", "000", "000", "010"],
        ['/'] = ["001", "001", "010", "100", "100"],
        [':'] = ["000", "010", "000", "010", "000"],
        ['k'] = ["100", "101", "110", "101", "100"],
        ['K'] = ["100", "101", "110", "101", "100"],
        [' '] = ["000", "000", "000", "000", "000"],
    };

    /// <summary>The drawn width in virtual pixels. Every glyph takes three pixels and one pixel of space between them.</summary>
    public static int Width(string text) => text.Length == 0 ? 0 : text.Length * Advance - 1;

    public static void Draw(string text, int x, int y, Color color, ScreenProbe? probe = null)
    {
        if (text.Length == 0) return;
        if (probe is not null) probe.Text.Add((text, new System.Numerics.Vector2(x, y), Width(text) / (float)GameFont.Width(text)));
        Pixels(text, x + 1, y + 1, Shadow);
        Pixels(text, x, y, color);
    }

    private static void Pixels(string text, int x, int y, Color color)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (!Glyphs.TryGetValue(text[i], out string[]? rows)) continue;
            int gx = x + i * Advance;
            for (int row = 0; row < Height; row++)
                for (int col = 0; col < Glyph; col++)
                    if (rows[row][col] == '1') Raylib.DrawRectangle(gx + col, y + row, 1, 1, color);
        }
    }
}
