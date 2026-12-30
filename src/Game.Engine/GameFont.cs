using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// The text of the panel, drawn as a 16-bit bitmap font: 5x7 letters in the usual size, 3x5 in the small one
/// and the same blocks scaled by <c>times</c> for titles and the frame-rate counter. Every letter takes six
/// virtual pixels (four in the small size), the same measures the whole interface was laid out with.
/// </summary>
public sealed class GameFont : IDisposable
{
    public const int Advance = 6, LineHeight = 11;
    public const int SmallAdvance = 4, SmallLineHeight = 8, SmallPixelHeight = 5, NormalPixelHeight = 7;
    private const float SmallFrom = 0.72f;
    private readonly Texture2D _money;
    private float _scale, _times = 1;
    private int _screen;
    private bool _small;

    public ScreenProbe? Probe { get; set; }

    public GameFont(string path)
    {
        _ = path; // the shapes live in PixelGlyphs; the parameter stays so the engine keeps the same construction
        _money = Money.Load();
    }

    /// <summary>Sets the size of the letters for a screen scale (physical pixels per virtual pixel) and a relative size.</summary>
    public void Fit(int screen, float times = 1)
    {
        _screen = screen;
        _times = times;
        _scale = screen * times;
        _small = times <= SmallFrom;
    }

    public static int Width(ReadOnlySpan<char> text) => Cells(text) * Advance - 1;

    private static int Cells(ReadOnlySpan<char> text)
    {
        int cells = 0;
        foreach (char c in text) cells += Money.Is(c) ? Money.Letters : 1;
        return cells;
    }

    /// <summary>The real width in virtual pixels at the size most recently fitted.</summary>
    public float Measure(ReadOnlySpan<char> text)
    {
        int cells = Cells(text);
        if (cells == 0) return 0;
        return _small ? cells * SmallAdvance - 1 : (cells * Advance - 1) * _times;
    }

    private float ReportedTimes(ReadOnlySpan<char> text)
    {
        int width = Width(text);
        return width > 0 && _screen > 0 ? Measure(text) / width : 1;
    }

    /// <param name="flat">Without the shadow, for dark letters on a light ground.</param>
    public void Draw(ReadOnlySpan<char> text, float x, float y, Color color, bool flat = false)
    {
        Probe?.Text.Add((text.ToString(), new Vector2(x, y), ReportedTimes(text)));
        if (text.Length == 0) return;
        float shift = _small ? 1 : MathF.Max(1, MathF.Round(_times));
        // Shadows first, so no letter is darkened by its neighbour.
        if (!flat) Render(text, x + shift, y + shift, new Color((byte)4, (byte)6, (byte)18, color.A), false);
        Render(text, x, y, color, true);
    }

    private void Render(ReadOnlySpan<char> text, float x, float y, Color color, bool glyphs)
    {
        float sx = MathF.Round(x), sy = MathF.Round(y);
        int cell = 0;
        if (_small)
        {
            int start = (int)sx, top = (int)sy + 2;
            foreach (char letter in text)
            {
                if (Money.Is(letter))
                {
                    DrawSmallMoney(letter, start + cell * SmallAdvance + 1, top, color);
                    cell += Money.Letters;
                    continue;
                }
                var (rows, accent, cedilla, _) = PixelGlyphs.Lookup(letter, true);
                int gx = start + cell * SmallAdvance;
                DrawRows(rows, gx, top, 1, color);
                if (accent is not null) DrawRows(accent, gx, (int)sy, 1, color);
                if (cedilla is not null) DrawRows(cedilla, gx, top + PixelGlyphs.SmallHeight, 1, color);
                cell++;
            }
            return;
        }
        float unit = _times;
        foreach (char letter in text)
        {
            if (Money.Is(letter))
            {
                if (glyphs) DrawMoney(letter, sx + cell * Advance * unit, sy + unit, Money.Side * unit, color);
                cell += Money.Letters;
                continue;
            }
            var (rows, accent, cedilla, _) = PixelGlyphs.Lookup(letter, false);
            float gx = sx + cell * Advance * unit;
            DrawRows(rows, gx, sy + 2 * unit, unit, color);
            if (accent is not null) DrawRows(accent, gx, sy, unit, color);
            if (cedilla is not null) DrawRows(cedilla, gx, sy + 9 * unit, unit, color);
            cell++;
        }
    }

    private static void DrawRows(string[] rows, float x, float y, float unit, Color color)
    {
        for (int row = 0; row < rows.Length; row++)
        {
            string line = rows[row];
            for (int col = 0; col < line.Length;)
            {
                if (line[col] != '#') { col++; continue; }
                int end = col;
                while (end < line.Length && line[end] == '#') end++;
                Raylib.DrawRectangleRec(new Rectangle(x + col * unit, y + row * unit, (end - col) * unit, unit), color);
                col = end;
            }
        }
    }

    private void DrawMoney(char symbol, float x, float y, float side, Color color)
    {
        bool faded = color.R == Ui.Short.R && color.G == Ui.Short.G && color.B == Ui.Short.B;
        Color tint = faded ? new Color((byte)130, (byte)130, (byte)130, color.A) : new Color((byte)255, (byte)255, (byte)255, color.A);
        Raylib.DrawTexturePro(_money, Money.Place(symbol), new Rectangle(x, y, side, side), Vector2.Zero, 0, tint);
    }

    private static readonly string[] CoinSmall =
    [
        ".kkk.", "kwywk", "kyoyk", "kyyyk", ".kkk.",
    ];

    private static readonly string[] CrystalSmall =
    [
        "..k..", ".ksk.", "ksqpk", ".kqrk.", "..k..",
    ];

    private static void DrawSmallMoney(char symbol, int x, int y, Color color)
    {
        bool faded = color.R == Ui.Short.R && color.G == Ui.Short.G && color.B == Ui.Short.B;
        byte alpha = color.A;
        Color Paint(char c) => c switch
        {
            'k' => new Color((byte)20, (byte)16, (byte)31, alpha),
            'w' => new Color((byte)(faded ? 130 : 255), (byte)(faded ? 130 : 246), (byte)(faded ? 130 : 192), alpha),
            'y' or 'o' => new Color((byte)(faded ? 130 : c == 'y' ? 255 : 138), (byte)(faded ? 130 : c == 'y' ? 210 : 74), (byte)(faded ? 130 : c == 'y' ? 62 : 16), alpha),
            's' or 'q' or 'p' or 'r' => new Color(
                (byte)(faded ? 130 : c == 's' ? 247 : c == 'q' ? 217 : c == 'p' ? 162 : 90),
                (byte)(faded ? 130 : c == 's' ? 236 : c == 'q' ? 155 : c == 'p' ? 75 : 31),
                (byte)(faded ? 130 : c == 's' ? 255 : c == 'q' ? 255 : c == 'p' ? 224 : 122), alpha),
            _ => new Color((byte)0, (byte)0, (byte)0, (byte)0),
        };
        string[] shape = symbol == Money.Gold ? CoinSmall : CrystalSmall;
        for (int row = 0; row < shape.Length; row++)
            for (int col = 0; col < shape[row].Length; col++)
                if (shape[row][col] is not '.' and var c) Raylib.DrawRectangle(x + col, y + row, 1, 1, Paint(c));
    }

    public void Center(ReadOnlySpan<char> text, float centerX, float y, Color color) => Draw(text, centerX - Measure(text) / 2f, y, color);

    /// <summary>The start of a text that is too long for the width.</summary>
    public static string Clip(string text, int width) => Width(text) <= width ? text : text[..Math.Max(1, (width + 1) / Advance - 2)] + "..";

    /// <summary>Breaks on spaces to fit the width, and where the text itself does. Allocates, so it is meant for menus and cards.</summary>
    public static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        if (text.Contains('\n'))
        {
            foreach (string part in text.Split('\n')) lines.AddRange(Wrap(part, width));
            return lines;
        }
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

    /// <summary>Same wrap, measuring with this font's fitted size (used by the small pixel letters).</summary>
    public List<string> Wrap(ReadOnlySpan<char> text, float width)
    {
        var lines = new List<string>();
        string all = text.ToString();
        if (all.Contains('\n'))
        {
            foreach (string part in all.Split('\n')) lines.AddRange(Wrap(part, width));
            return lines;
        }
        string line = "";
        foreach (string word in all.Split(' '))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (Measure(next) <= width || line.Length == 0) line = next;
            else { lines.Add(line); line = word; }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    public void Dispose() => Raylib.UnloadTexture(_money);
}
