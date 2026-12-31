using System.Numerics;
using System.Runtime.InteropServices;
using Game.Core;
using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// The letters of the panel, of the font chosen in Opções > Outros. Outline, drop and shading are painted into one picture when the font or the
/// size of the screen changes; drawing a letter is then a single rectangle of it. The boxes and bars of the panel take their white from the same
/// picture, so raylib sends everything together: in the browser each call is dear (decision 111).
/// </summary>
internal static class GlyphSheet
{
    /// <param name="Size">Of the letters beside those of the others, so that wide fonts fit the same places.</param>
    /// <param name="Pixel">How many pixels the height of a capital has, with hard edges; 0 for smooth letters.</param>
    private sealed record Face(string File, float Size, int Pixel = 0);

    private static readonly Dictionary<LetterFont, Face> Faces = new()
    {
        [LetterFont.Audiowide] = new("Audiowide-Regular.ttf", 0.9f),
        [LetterFont.AudiowidePixel] = new("Audiowide-Regular.ttf", 0.9f, 13),
        [LetterFont.Oxanium] = new("Oxanium-Bold.ttf", 1),
        [LetterFont.RussoOne] = new("RussoOne-Regular.ttf", 0.95f),
        [LetterFont.Tektur] = new("Tektur-SemiBold.ttf", 1),
        [LetterFont.LilitaOne] = new("LilitaOne-Regular.ttf", 1),
    };

    /// <summary>Heights of a capital in virtual pixels, before <see cref="Face.Size"/>: of the text, of the small text and numbers, and of numbers with little room.</summary>
    public const float Normal = 7, Small = 4.9f, Tight = 3.8f;
    /// <summary>The marks of a bar are this many virtual pixels apart.</summary>
    public const int MarkStep = 8;
    private const int First = 256, Side = 2048, Version = 6, LargestTitle = 64, Probe = 200;
    private const float Gap = 0.02f, MoneyRoom = 1.7f, MoneySide = 1.42f; // parts of a capital
    // Without the invisible hyphen (173) and the loose macron (175), which some of the fonts lack.
    private static readonly int[] Codes = [.. Enumerable.Range(' ' + 1, First - ' ' - 1).Where(c => c is < 127 or > 160 and not 173 and not 175)];

    private readonly record struct Glyph(Rectangle From, float X, float Y);
    private sealed record Set(int Cap, bool Flat, Glyph[] Glyphs);

    private static readonly float[] Advance = new float[First], Inset = new float[First]; // parts of a capital
    // Where the ink of each letter is, from its start and from the top of a capital: what the eye sees is narrower than the room of the letter.
    private static readonly (float Left, float Right, float Top, float Bottom)[] Ink = new (float, float, float, float)[First];
    private static Set[] s_sets = [];
    private static Face? s_face;
    private static float s_capital; // height of a capital in a font of size 1
    private static int s_screen = 1, s_built, s_users;
    private static Rectangle s_marks;
    private static int s_marked;
    private static Texture2D s_texture;

    /// <summary>One painted picture. With the screen split, the halves and the whole window have pixels of different sizes in every frame, and painting takes many times longer than a frame.</summary>
    private sealed record Painted(int Screen, Texture2D Texture, Set[] Sets, Rectangle Marks, int Marked, Rectangle White);
    private const int Kept = 2; // sizes of the pixel kept at a time
    private static readonly List<Painted> s_painted = []; // the last one used at the end

    /// <summary>For checks: how many times the letters were painted.</summary>
    public static int Paintings { get; private set; }

    public static void Open() => s_users++;

    public static void Close()
    {
        if (--s_users == 0) Drop();
    }

    private static void Drop()
    {
        while (s_painted.Count > 0) DropOldest();
        (s_texture, s_built) = (default, 0);
    }

    private static void DropOldest()
    {
        Rlgl.DrawRenderBatchActive(); // what waits to be drawn still needs it
        Raylib.SetShapesTexture(default, default); // back to raylib's own
        Raylib.UnloadTexture(s_painted[0].Texture);
        s_painted.RemoveAt(0);
    }

    private static void Take(Painted p)
    {
        s_painted.Remove(p);
        s_painted.Add(p);
        (s_texture, s_sets, s_marks, s_marked, s_built) = (p.Texture, p.Sets, p.Marks, p.Marked, p.Screen);
        Raylib.SetShapesTexture(p.Texture, p.White);
    }

    /// <summary>Every measure changes with it, so it is called before anything of the frame is laid out.</summary>
    public static void Choose(LetterFont font)
    {
        Face face = Faces.GetValueOrDefault(font) ?? Faces[LetterFont.Audiowide];
        if (face == s_face) return;
        Drop();
        s_face = face;
        Font f = Load(Probe, out float capital, out float top);
        s_capital = capital / Probe;
        Array.Clear(Inset);
        unsafe
        {
            for (int i = 0; i < f.GlyphCount; i++)
            {
                GlyphInfo info = f.Glyphs[i];
                Advance[info.Value] = info.AdvanceX / capital + Gap;
                (int left, int right, int up, int down) = Edges(info.Image);
                Ink[info.Value] = ((info.OffsetX + left) / capital, (info.OffsetX + right) / capital, (info.OffsetY + up - top) / capital, (info.OffsetY + down - top) / capital);
            }
        }
        Raylib.UnloadFont(f);
        Advance[' '] = 0.5f;
        // Numbers that change must not dance.
        float widest = Advance.AsSpan('0', 10).ToArray().Max();
        for (char c = '0'; c <= '9'; c++)
        {
            // A 1 is so narrow in some fonts that the full width would leave a hole beside it.
            float room = c == '1' ? (widest + Advance[c]) / 2 : widest;
            (Inset[c], Advance[c]) = ((room - Advance[c]) / 2, room);
        }
    }

    private static unsafe Font Load(int size, out float capital, out float top)
    {
        string path = "assets/fonts/" + s_face!.File;
        Font f = Raylib.LoadFontEx(path, size, Codes, Codes.Length);
        if (f.Texture.Id == 0 || f.GlyphCount != Codes.Length) throw new InvalidDataException($"cannot load the font {path}");
        int at = Array.IndexOf(Codes, 'H');
        // The room that raylib leaves around a letter is not part of it.
        (int from, int to) = Rows(f.Glyphs[at].Image);
        (capital, top) = (to - from, f.Glyphs[at].OffsetY + from);
        return f;
    }

    private static unsafe byte Cover(in Image image, int x, int y) =>
        x < 0 || y < 0 || x >= image.Width || y >= image.Height ? (byte)0
        : image.Format == PixelFormat.UncompressedGrayAlpha ? ((byte*)image.Data)[(y * image.Width + x) * 2 + 1] : ((byte*)image.Data)[y * image.Width + x];

    private static (int From, int To) Rows(in Image image)
    {
        int from = image.Height, to = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (Cover(image, x, y) > 100) (from, to) = (Math.Min(from, y), Math.Max(to, y + 1));
        return (from, to);
    }

    /// <summary>The box of what is painted in a picture. Every second pixel is enough at the size of the measuring.</summary>
    private static (int Left, int Right, int Top, int Bottom) Edges(in Image image)
    {
        (int left, int right, int top, int bottom) = (image.Width, 0, image.Height, 0);
        for (int y = 0; y < image.Height; y += 2)
            for (int x = 0; x < image.Width; x += 2)
                if (Cover(image, x, y) > 100) (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x + 1), Math.Min(top, y), Math.Max(bottom, y + 1));
        return right > 0 ? (left, right, top, bottom) : default;
    }

    /// <summary>Screen pixels in one virtual pixel.</summary>
    public static void Fit(int screen) => s_screen = Math.Max(1, screen);

    private static void Ready()
    {
        if (s_built == s_screen && s_texture.Id != 0) return;
        if (s_face is null) Choose(LetterFont.Audiowide);
        if (s_painted.Find(p => p.Screen == s_screen) is { } ready) { Take(ready); return; }
        while (s_painted.Count >= Kept) DropOldest();
        Paintings++;
        var pixels = new Sheet();
        int Of(float cap) => Math.Max(5, (int)MathF.Round(cap * s_face!.Size * s_screen));
        int[] caps = [.. new[] { Of(Tight), Of(Small), Of(Normal), Math.Max(Of(Normal), Math.Min(LargestTitle, Of(Normal * 2))) }.Distinct().Order()];
        Set[] sets = [.. caps.Select(c => Paint(pixels, c, false)), Paint(pixels, Version, true), Paint(pixels, Of(Small), true)];
        // Upright marks, three rows high so that the smooth sampling finds nothing above and below them.
        int marked = (Side - 2) / (MarkStep * s_screen) * MarkStep;
        (int x, int y) = pixels.Put(marked * s_screen, 3);
        for (int row = 0; row < 3; row++)
            for (int mark = 0; mark < marked; mark += MarkStep)
                for (int i = 0; i < s_screen; i++) pixels.Set(x + mark * s_screen + i, y + row, 255, 255);
        var marks = new Rectangle(x, y + 1, marked * s_screen, 1);
        (x, y) = pixels.Put(3, 3);
        for (int i = 0; i < 9; i++) pixels.Set(x + i % 3, y + i / 3, 255, 255);
        Take(new Painted(s_screen, pixels.Send(), sets, marks, marked, new Rectangle(x + 1, y + 1, 1, 1)));
    }

    private static unsafe Set Paint(Sheet sheet, int cap, bool flat)
    {
        // Pixelated letters are painted small, with hard edges, and each of their pixels becomes a square.
        int block = s_face!.Pixel > 0 ? Math.Max(1, (int)MathF.Round(cap / (float)s_face.Pixel)) : 1;
        bool hard = s_face.Pixel > 0;
        float height = cap / (float)block;
        Font f = Load(Math.Max(5, (int)MathF.Round(height / s_capital)), out _, out float top);
        int line = flat ? 0 : Math.Max(1, (int)MathF.Round(height * 0.085f)), drop = line;
        List<(int X, int Y)> around = [];
        for (int i = 0; i < 12 && line > 0; i++)
        {
            float a = i * MathF.Tau / 12;
            around.Add(((int)MathF.Round(MathF.Cos(a) * line), (int)MathF.Round(MathF.Sin(a) * line)));
        }
        if (line > 0) around.AddRange([(0, line + drop), (line, line + drop), (-line, line + drop)]);
        (int X, int Y)[] ink = [.. around.Distinct()];
        var glyphs = new Glyph[First];
        for (int i = 0; i < f.GlyphCount; i++)
        {
            GlyphInfo info = f.Glyphs[i];
            Image image = info.Image;
            int w = image.Width + 2 * line, h = image.Height + 2 * line + drop;
            (int left, int up) = sheet.Put(w * block, h * block);
            for (int y = 0; y < h; y++)
            {
                // Light from above: the lower half darkens, in two steps where the edges are hard.
                float down = Math.Clamp((info.OffsetY - top + y - line) / height, 0, 1);
                float shade = flat ? 1 : hard ? down < 0.5f ? 1 : down < 0.78f ? 0.87f : 0.74f : 1 - 0.3f * Math.Clamp((down - 0.45f) / 0.55f, 0, 1);
                for (int x = 0; x < w; x++)
                {
                    int face = Reach(x - line, y - line), dark = face;
                    foreach ((int ax, int ay) in ink)
                    {
                        if (dark == 255) break;
                        dark = Math.Max(dark, Reach(x - line - ax, y - line - ay));
                    }
                    if (dark == 0) continue;
                    byte grey = (byte)(255 * shade * face / dark);
                    for (int b = 0; b < block * block; b++) sheet.Set(left + x * block + b % block, up + y * block + b / block, grey, (byte)dark);
                }
            }
            glyphs[info.Value] = new Glyph(new Rectangle(left, up, w * block, h * block), (info.OffsetX - line) * block, (info.OffsetY - top - line) * block);

            int Reach(int x, int y)
            {
                byte cover = Cover(image, x, y);
                return !hard ? cover : cover > 110 ? 255 : 0;
            }
        }
        Raylib.UnloadFont(f);
        return new Set(cap, flat, glyphs);
    }

    /// <summary>Grey and opacity of each point, filled in rows from the top.</summary>
    private sealed class Sheet
    {
        private byte[] _data = new byte[Side * 256 * 2];
        private int _x, _y, _row;

        public (int X, int Y) Put(int width, int height)
        {
            // A free pixel around each, or the smooth sampling would show a piece of its neighbour.
            if (_x + width + 1 > Side) (_x, _y, _row) = (0, _y + _row, 0);
            (int, int) place = (_x, _y);
            _x += width + 1;
            _row = Math.Max(_row, height + 1);
            while ((_y + _row) * Side * 2 > _data.Length) Array.Resize(ref _data, _data.Length * 2); // heights stay powers of two, as WebGL 1 likes
            return place;
        }

        public void Set(int x, int y, byte grey, byte alpha)
        {
            int at = (y * Side + x) * 2;
            (_data[at], _data[at + 1]) = (grey, alpha);
        }

        public unsafe Texture2D Send()
        {
            fixed (byte* data = _data)
            {
                var image = new Image { Data = data, Width = Side, Height = _data.Length / 2 / Side, Mipmaps = 1, Format = PixelFormat.UncompressedGrayAlpha };
                Texture2D texture = Raylib.LoadTextureFromImage(image);
                if (texture.Id == 0) throw new InvalidDataException("cannot make the picture of the letters");
                Raylib.SetTextureFilter(texture, TextureFilter.Bilinear);
                Raylib.SetTextureWrap(texture, TextureWrap.Clamp);
                return texture;
            }
        }
    }

    private static char Known(char c) => c < First && Advance[c] > 0 ? c : '?';

    /// <summary>In virtual pixels, for a height such as <see cref="Normal"/>.</summary>
    public static float Width(ReadOnlySpan<char> text, float height)
    {
        if (s_face is null) Choose(LetterFont.Audiowide);
        float parts = 0;
        foreach (char c in text) parts += Money.Is(c) ? MoneyRoom : Advance[Known(c)];
        return parts * height * s_face!.Size;
    }

    /// <summary>The middle of what is seen of a text: how far from its start, and how far below the middle of a capital, which is 0 for words and the real middle for signs such as "..." and "+".</summary>
    public static (float X, float Y) Middle(ReadOnlySpan<char> text, float height)
    {
        (float left, float right) = Seen(text, height);
        float cap = height * s_face!.Size, top = 9, bottom = -9;
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c) || Money.Is(c)) return ((left + right) / 2, 0);
            if (c != ' ') (top, bottom) = (MathF.Min(top, Ink[Known(c)].Top), MathF.Max(bottom, Ink[Known(c)].Bottom));
        }
        return ((left + right) / 2, bottom < top ? 0 : ((top + bottom) / 2 - 0.5f) * cap);
    }

    /// <summary>Where the ink of a text starts and ends, from where it is written.</summary>
    public static (float Left, float Right) Seen(ReadOnlySpan<char> text, float height)
    {
        float wide = Width(text, height), cap = height * s_face!.Size;
        if (text.Length == 0) return default;
        char first = Known(text[0]), last = Known(text[^1]);
        return (Money.Is(text[0]) || first == ' ' ? 0 : (Inset[first] + Ink[first].Left) * cap,
            Money.Is(text[^1]) || last == ' ' ? wide : wide - (Advance[last] - Inset[last] - Ink[last].Right) * cap);
    }

    /// <param name="y">The top of a capital of the full height; one of a smaller font stands in the middle of it.</param>
    /// <param name="screen">Screen pixels in one virtual pixel, where it is drawn.</param>
    /// <param name="flat">Without outline and shading, for dark letters on a light ground.</param>
    public static void Draw(ReadOnlySpan<char> text, float x, float y, float height, int screen, Color color, bool flat, Texture2D money)
    {
        Ready();
        float cap = height * s_face!.Size * screen;
        Set set = Pick(cap, flat);
        float part = MathF.Abs(cap - set.Cap) <= 0.75f ? 1 : cap / set.Cap;
        float at = MathF.Round(x * screen), up = MathF.Round(y * screen + (height * screen - cap) / 2);
        bool faded = color.R == Ui.Short.R && color.G == Ui.Short.G && color.B == Ui.Short.B; // a price out of reach
        foreach (char raw in text)
        {
            if (Money.Is(raw))
            {
                float side = MathF.Round(cap * MoneySide);
                byte light = faded ? (byte)130 : (byte)255;
                Raylib.DrawTexturePro(money, Money.Place(raw), new Rectangle(MathF.Round(at) / screen, MathF.Round(up - (side - cap) / 2) / screen, side / screen, side / screen), Vector2.Zero, 0, new Color(light, light, light, color.A));
                at += MoneyRoom * cap;
                continue;
            }
            char letter = Known(raw);
            Glyph glyph = set.Glyphs[letter];
            if (letter != ' ' && glyph.From.Width > 0)
                Raylib.DrawTexturePro(s_texture, glyph.From, new Rectangle((MathF.Round(at + Inset[letter] * cap) + glyph.X * part) / screen, (up + glyph.Y * part) / screen,
                    glyph.From.Width * part / screen, glyph.From.Height * part / screen), Vector2.Zero, 0, color);
            at += Advance[letter] * cap;
        }
    }

    /// <summary>The painted size nearest to this one, or else the next larger.</summary>
    private static Set Pick(float cap, bool flat)
    {
        Set? best = null;
        foreach (Set set in s_sets)
            if (set.Flat == flat && (best is null || (set.Cap + 0.75f >= cap ? best.Cap + 0.75f < cap || set.Cap < best.Cap : best.Cap + 0.75f < cap && set.Cap > best.Cap))) best = set;
        return best!;
    }

    /// <summary>The upright marks of a bar, one every <see cref="MarkStep"/> virtual pixels from x on, in one piece.</summary>
    public static void DrawMarks(int x, int y, int width, int height, Color color)
    {
        Ready();
        for (int done = 0; done < width; done += s_marked)
        {
            int part = Math.Min(s_marked, width - done);
            Raylib.DrawTexturePro(s_texture, s_marks with { Width = part * s_screen }, new Rectangle(x + done, y, part, height), Vector2.Zero, 0, color);
        }
    }
}
