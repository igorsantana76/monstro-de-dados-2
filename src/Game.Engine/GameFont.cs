using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// The text of the panel. Glyphs are drawn at the size of the real screen pixels, so they are sharp at any scale, while
/// every measure stays in virtual pixels. One letter always takes the same width.
/// </summary>
public sealed class GameFont(string path) : IDisposable
{
    public const int Advance = 6, LineHeight = 11;
    // Of Share Tech Mono: letter width and height above the baseline, as parts of the loaded size.
    private const float AdvancePart = 0.4795f, BaselinePart = 0.785f;
    private const int Baseline = 9, First = 32, Last = 255;
    private readonly Rectangle[] _places = new Rectangle[Last - First + 1];
    private readonly Vector2[] _offsets = new Vector2[Last - First + 1];
    private Font _font;
    private Texture2D _money;
    private float _scale; // screen pixels per virtual pixel of the letters
    private int _screen; // the same of the panel
    private float _top;

    public ScreenProbe? Probe { get; set; }

    /// <summary>Loads the glyphs for a new number of screen pixels per virtual pixel, larger or smaller than the panel's own by <paramref name="times"/>.</summary>
    public void Fit(int screen, float times = 1)
    {
        float scale = screen * times;
        if (screen == _screen && scale == _scale) return;
        if (_scale != 0) Raylib.UnloadFont(_font);
        else _money = Money.Load();
        (_screen, _scale) = (screen, scale);
        int size = (int)MathF.Round(Advance * scale / AdvancePart);
        int[] letters = [.. Enumerable.Range(First, Last - First + 1).Where(c => c is < 127 or > 160)]; // no control codes
        _font = Raylib.LoadFontEx(path, size, letters, letters.Length);
        if (_font.Texture.Id == 0 || _font.GlyphCount < 150) throw new InvalidDataException($"cannot load the font {path}");
        Raylib.SetTextureFilter(_font.Texture, TextureFilter.Point);
        for (int i = 0; i < _font.GlyphCount; i++)
        {
            unsafe
            {
                int place = _font.Glyphs[i].Value - First;
                if (place < 0 || place >= _places.Length) continue;
                _places[place] = _font.Recs[i];
                _offsets[place] = new Vector2(_font.Glyphs[i].OffsetX, _font.Glyphs[i].OffsetY);
            }
        }
        _top = MathF.Round(Baseline * scale) - MathF.Round(size * BaselinePart);
    }

    public static int Width(ReadOnlySpan<char> text)
    {
        int letters = text.Length;
        foreach (char c in text) if (Money.Is(c)) letters += Money.Letters - 1;
        return letters * Advance - 1;
    }

    /// <param name="flat">Without the shadow, for dark letters on a light ground.</param>
    public void Draw(ReadOnlySpan<char> text, float x, float y, Color color, bool flat = false)
    {
        Probe?.Text.Add((text.ToString(), new Vector2(x, y), _screen > 0 ? _scale / _screen : 1));
        // Shadows first, so no letter is darkened by its neighbour.
        float shadow = MathF.Max(1, MathF.Round(_scale * 0.5f));
        if (!flat) Letters(text, x, y, shadow, new Color((byte)4, (byte)6, (byte)18, color.A));
        Letters(text, x, y, 0, color);
    }

    private void Letters(ReadOnlySpan<char> text, float x, float y, float shift, Color color)
    {
        float left = MathF.Round(x * _screen) + shift, top = MathF.Round(y * _screen) + _top + shift;
        Color? own = null; // of an amount of money
        for (int i = 0, cell = 0; i < text.Length; i++, cell++)
        {
            char letter = text[i];
            if (Money.Is(letter))
            {
                // Out of reach, everything about the price fades.
                bool faded = color.R == Ui.Short.R && color.G == Ui.Short.G && color.B == Ui.Short.B;
                own = shift > 0 || faded ? null : Money.ColorOf(letter) with { A = color.A };
                float side = MathF.Round(Money.Side * _scale) / _screen;
                if (shift == 0)
                    Raylib.DrawTexturePro(_money, Money.Place(letter), new Rectangle((left + MathF.Round(cell * Advance * _scale)) / _screen, MathF.Round(y * _screen) / _screen, side, side),
                        Vector2.Zero, 0, faded ? new Color((byte)130, (byte)130, (byte)130, color.A) : new Color((byte)255, (byte)255, (byte)255, color.A));
                cell += Money.Letters - 1;
                continue;
            }
            if (!Money.Counts(letter)) own = null;
            int index = letter - First;
            if (index <= 0 || index >= _places.Length) continue;
            Rectangle from = _places[index];
            if (from.Width <= 0) continue;
            Raylib.DrawTexturePro(_font.Texture, from, new Rectangle((left + MathF.Round(cell * Advance * _scale) + _offsets[index].X) / _screen,
                (top + _offsets[index].Y) / _screen, from.Width / _screen, from.Height / _screen), Vector2.Zero, 0, own ?? color);
        }
    }

    public void Center(ReadOnlySpan<char> text, float centerX, float y, Color color) => Draw(text, centerX - Width(text) / 2f, y, color);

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

    public void Dispose()
    {
        if (_scale == 0) return;
        Raylib.UnloadFont(_font);
        Raylib.UnloadTexture(_money);
    }
}
