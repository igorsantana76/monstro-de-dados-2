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
        PixelSheet.Open();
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
            int start = (int)sx;
            foreach (char letter in text)
            {
                if (Money.Is(letter))
                {
                    PixelSheet.DrawMoney(letter, Faded(color), start + cell * SmallAdvance + 1, (int)sy + 2, color.A);
                    cell += Money.Letters;
                    continue;
                }
                PixelSheet.Draw(letter, true, start + cell * SmallAdvance, (int)sy, 1, color);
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
            PixelSheet.Draw(letter, false, sx + cell * Advance * unit, sy, unit, color);
            cell++;
        }
    }

    /// <summary>A price out of reach: its drawing loses the colour too.</summary>
    private static bool Faded(Color color) => color.R == Ui.Short.R && color.G == Ui.Short.G && color.B == Ui.Short.B;

    private void DrawMoney(char symbol, float x, float y, float side, Color color)
    {
        Color tint = Faded(color) ? new Color((byte)130, (byte)130, (byte)130, color.A) : new Color((byte)255, (byte)255, (byte)255, color.A);
        Raylib.DrawTexturePro(_money, Money.Place(symbol), new Rectangle(x, y, side, side), Vector2.Zero, 0, tint);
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

    public void Dispose()
    {
        Raylib.UnloadTexture(_money);
        PixelSheet.Close();
    }
}
