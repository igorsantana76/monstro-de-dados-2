using Raylib_cs;

namespace Game.Engine;

/// <summary>
/// Every letter of the pixel fonts in one small picture, one texel to one virtual pixel, so a letter costs one draw call to raylib.
/// Drawn row by row it cost ten to twenty, and in the browser those calls are interpreted: a fight full of numbers lost its frame rate.
/// </summary>
internal static class PixelSheet
{
    /// <summary>A letter with room for its accent above and its cedilla below.</summary>
    public const int NormalHeight = 11, SmallHeight = 9, MarkStep = 8;
    private const int Side = 256, First = 256; // letters below this are found by their number
    private static readonly Rectangle[] Normal = new Rectangle[First], Small = new Rectangle[First], Digits = new Rectangle[First];
    private const int MoneySide = 5;
    private static readonly string[] Coin = [".kkk.", "kwywk", "kyoyk", "kyyyk", ".kkk."], Crystal = ["..k..", ".ksk.", "ksqpk", ".kqrk.", "..k.."];
    private static readonly Rectangle[] Money = new Rectangle[4]; // coin and crystal, then both without colour
    private const int Marks = 240; // virtual pixels of the strip of marks
    private static Rectangle s_marks;
    private static Texture2D s_texture;
    private static int s_users;

    /// <summary>Call once for each font that will draw; the first one makes the picture.</summary>
    public static void Open()
    {
        if (s_users++ > 0) return;
        Image image = Raylib.GenImageColor(Side, Side, Color.Blank);
        int x = 0, y = 0;
        for (int i = ' ' + 1; i < First; i++)
        {
            char letter = (char)i;
            Normal[i] = Letter(letter, false);
            Small[i] = Letter(letter, true);
            Digits[i] = PixelFont.Shape(letter) is { } rows ? Put(PixelFont.Glyph, PixelFont.Height, (rows, 0)) : default;
        }
        for (int i = 0; i < Money.Length; i++)
        {
            string[] shape = i % 2 == 0 ? Coin : Crystal;
            Money[i] = Put(MoneySide + 1, MoneySide); // one row of the crystal is a texel wider
            for (int row = 0; row < shape.Length; row++)
                for (int col = 0; col < shape[row].Length; col++)
                    if (shape[row][col] is not '.' and var paint) Raylib.ImageDrawPixel(ref image, (int)Money[i].X + col, (int)Money[i].Y + row, Paint(paint, i >= 2));
        }
        s_marks = Put(Marks, 1);
        for (int i = 0; i < Marks; i += MarkStep) Raylib.ImageDrawPixel(ref image, (int)s_marks.X + i, (int)s_marks.Y, Color.White);
        Rectangle white = Put(3, 3);
        Raylib.ImageDrawRectangleRec(ref image, white, Color.White);
        s_texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        if (s_texture.Id == 0) throw new InvalidDataException("cannot make the picture of the letters");
        Raylib.SetTextureFilter(s_texture, TextureFilter.Point);
        // Boxes and bars take their white from here too: with the letters in the same picture, raylib sends them all together.
        Raylib.SetShapesTexture(s_texture, new Rectangle(white.X + 1, white.Y + 1, 1, 1));

        Rectangle Letter(char letter, bool small)
        {
            var (rows, accent, cedilla, _) = PixelGlyphs.Lookup(letter, small);
            return Put(small ? PixelGlyphs.SmallWidth : PixelGlyphs.NormalWidth, small ? SmallHeight : NormalHeight,
                (rows, 2), (accent, 0), (cedilla, 2 + (small ? PixelGlyphs.SmallHeight : PixelGlyphs.NormalHeight)));
        }

        // A free texel around each, so no letter shows a piece of its neighbour.
        Rectangle Put(int width, int height, params (string[]? Rows, int Top)[] parts)
        {
            if (x + width + 1 > Side) (x, y) = (0, y + NormalHeight + 1);
            if (y + height > Side) throw new InvalidDataException("the picture of the letters is full");
            foreach ((string[]? rows, int top) in parts)
                for (int row = 0; row < (rows?.Length ?? 0); row++)
                    for (int col = 0; col < rows![row].Length; col++)
                        if (rows[row][col] is '#' or '1') Raylib.ImageDrawPixel(ref image, x + col, y + top + row, Color.White);
            var place = new Rectangle(x, y, width, height);
            x += width + 1;
            return place;
        }
    }

    public static void Close()
    {
        if (--s_users > 0) return;
        Raylib.SetShapesTexture(default, default); // back to raylib's own
        Raylib.UnloadTexture(s_texture);
    }

    /// <summary>The upright marks of a bar, one every <see cref="MarkStep"/> pixels from x on, in one piece.</summary>
    public static void DrawMarks(int x, int y, int width, int height, Color color)
    {
        for (int done = 0; done < width; done += Marks)
        {
            int part = Math.Min(Marks, width - done);
            Raylib.DrawTexturePro(s_texture, s_marks with { Width = part }, new Rectangle(x + done, y, part, height), System.Numerics.Vector2.Zero, 0, color);
        }
    }

    /// <summary>A letter of the text font, with its top (that of the accent) at y.</summary>
    public static void Draw(char letter, bool small, float x, float y, float unit, Color color) => Draw(Of(small ? Small : Normal, letter), x, y, unit, color);

    /// <summary>A letter of the numbers of the panel; nothing for one it does not have.</summary>
    public static void DrawDigit(char letter, float x, float y, Color color)
    {
        if (letter < First) Draw(Digits[letter], x, y, 1, color);
    }

    /// <summary>The coin or the crystal beside small letters, in its own colours.</summary>
    public static void DrawMoney(char symbol, bool faded, float x, float y, byte alpha) =>
        Draw(Money[(symbol == Game.Engine.Money.Gold ? 0 : 1) + (faded ? 2 : 0)], x, y, 1, new Color((byte)255, (byte)255, (byte)255, alpha));

    private static Color Paint(char c, bool faded) => c == 'k' ? new(20, 16, 31, 255) : faded ? new(130, 130, 130, 255) : c switch
    {
        'w' => new(255, 246, 192, 255), 'y' => new(255, 210, 62, 255), 'o' => new(138, 74, 16, 255),
        's' => new(247, 236, 255, 255), 'q' => new(217, 155, 255, 255), 'p' => new(162, 75, 224, 255), _ => new(90, 31, 122, 255),
    };

    private static Rectangle Of(Rectangle[] places, char letter) => letter < First ? places[letter] : places['?'];

    private static void Draw(Rectangle from, float x, float y, float unit, Color color)
    {
        if (from.Width > 0) Raylib.DrawTexturePro(s_texture, from, new Rectangle(x, y, from.Width * unit, from.Height * unit), System.Numerics.Vector2.Zero, 0, color);
    }
}
