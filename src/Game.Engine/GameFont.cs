using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>The text of the panel, in virtual pixels: the usual size, the small one, and any other for titles. The letters come from <see cref="GlyphSheet"/>.</summary>
public sealed class GameFont : IDisposable
{
    public const int LineHeight = 11, SmallLineHeight = 8, SmallPixelHeight = 5;
    private const float SmallFrom = 0.72f;
    private readonly Texture2D _money;
    private float _times = 1;
    private int _screen = 1;
    private bool _small;

    public ScreenProbe? Probe { get; set; }

    public GameFont()
    {
        _money = Money.Load();
        GlyphSheet.Open();
    }

    /// <summary>Sets the size of the letters for a screen scale (physical pixels per virtual pixel) and a relative size.</summary>
    public void Fit(int screen, float times = 1) => (_screen, _times, _small) = (screen, times, times is <= SmallFrom and > 0.5f);

    private float Tall => _small ? GlyphSheet.Small : GlyphSheet.Normal * _times;

    /// <summary>The width in the usual size, in whole virtual pixels.</summary>
    public static int Width(ReadOnlySpan<char> text) => (int)MathF.Ceiling(GlyphSheet.Width(text, GlyphSheet.Normal));

    /// <summary>The real width in virtual pixels at the size most recently fitted.</summary>
    public float Measure(ReadOnlySpan<char> text) => GlyphSheet.Width(text, Tall);

    /// <param name="flat">Without outline and shading, for dark letters on a light ground.</param>
    public void Draw(ReadOnlySpan<char> text, float x, float y, Color color, bool flat = false)
    {
        Probe?.Text.Add((text.ToString(), new Vector2(x, y), Width(text) is > 0 and var width ? Measure(text) / width : 1));
        if (text.Length > 0) GlyphSheet.Draw(text, x, y + 2 * (_small ? 1 : _times), Tall, _screen, color, flat, _money);
    }

    /// <summary>Written smaller when it is wider than the room.</summary>
    public void CenterWithin(ReadOnlySpan<char> text, float centerX, float y, float room, Color color)
    {
        (int screen, float times) = (_screen, _times);
        float wide = Measure(text), less = MathF.Min(1, room / MathF.Max(1, wide));
        if (less < 1) Fit(screen, times * less);
        Center(text, centerX, y + LineHeight * (1 - less) / 2, color);
        Fit(screen, times);
    }

    public void Center(ReadOnlySpan<char> text, float centerX, float y, Color color) => Draw(text, centerX - Measure(text) / 2f, y, color);

    /// <summary>The start of a text that is too long for the width.</summary>
    public static string Clip(string text, int width) => Clip(text, width, GlyphSheet.Normal);

    /// <summary>The same at the size most recently fitted.</summary>
    public string ClipFitted(string text, float width) => Clip(text, width, Tall);

    private static string Clip(string text, float width, float height)
    {
        if (GlyphSheet.Width(text, height) <= width) return text;
        float room = width - GlyphSheet.Width("..", height);
        int length = text.Length;
        while (length > 1 && GlyphSheet.Width(text.AsSpan(0, length), height) > room) length--;
        return text[..length].TrimEnd() + "..";
    }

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
        GlyphSheet.Close();
    }
}
