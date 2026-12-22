using Raylib_cs;

namespace Game.Engine;

/// <summary>Our own capitals-only pixel font, with a one-pixel drop shadow.</summary>
public sealed class BitmapFont(Atlas atlas)
{
    public const int Advance = 6, LineHeight = 11;
    // Must match tools/SpriteGen/Font.cs.
    private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:;!?+-%/()>x'ÁÀÂÃÉÊÍÓÔÕÚÇº$=<_{}[]\"*#&";
    private readonly SpriteInfo _sheet = atlas.Get("font");

    public static int Width(ReadOnlySpan<char> text) => text.Length * Advance - 1;

    public void Draw(ReadOnlySpan<char> text, int x, int y, Color color)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = char.ToUpperInvariant(text[i]);
            // InvariantGlobalization only guarantees ASCII casing.
            if (c is >= 'à' and <= 'ú') c = (char)(c - 32);
            int index = Characters.IndexOf(c);
            if (index < 0 || c == ' ') continue;
            atlas.DrawPart(_sheet, index * Advance, Advance, x + i * Advance + 1, y + 1, Color.Black);
            atlas.DrawPart(_sheet, index * Advance, Advance, x + i * Advance, y, color);
        }
    }

    public void Center(ReadOnlySpan<char> text, int centerX, int y, Color color) => Draw(text, centerX - Width(text) / 2, y, color);

    /// <summary>Breaks on spaces to fit the width. Allocates, so it is meant for menus and cards.</summary>
    public static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (Width(next) <= width || line.Length == 0) line = next;
            else { lines.Add(line); line = word; }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }
}
