namespace SpriteGen;

/// <summary>The controllers of the room on one device, each with the shape, the colors and the places of its own buttons.
/// Every sprite has the same 42x30 cell, whose middle falls between two pixels, so that both halves match pixel by pixel.</summary>
internal static class Pads
{
    private const int W = 42, H = 30;

    /// <summary>The tones of a body: the lit edge, the middle, the shaded edge and the line around.</summary>
    private sealed record Tones(uint Lit, uint Body, uint Shade, uint Line);

    private static readonly Tones Graphite = new(0x8A92B4FF, 0x4A5070FF, 0x343952FF, 0xA8B0D0FF);
    private static readonly Tones Black = new(0x707898FF, 0x363B56FF, 0x262A40FF, 0x98A0C4FF);
    private static readonly Tones White = new(0xFFFFFFFF, 0xDDE2F0FF, 0xA8B0CCFF, 0x5C6486FF);
    private static readonly Tones Blue = new(0x8CE8FFFF, 0x1CB4E8FF, 0x0C7CB4FF, 0x08405CFF);
    private static readonly Tones Red = new(0xFFA89CFF, 0xFF5A50FF, 0xC03434FF, 0x601820FF);
    private static readonly Tones Plain = new(0x5C648CFF, 0x40466AFF, 0x343954FF, 0x5C648CFF);
    private const uint Hole = 0x14162CFF, Rubber = 0x5E6688FF, RubberLit = 0x98A0C4FF;

    public static readonly (string Name, Func<Canvas> Draw)[] All =
    [
        ("pad_xbox", Xbox), ("pad_dualshock", () => PlayStation(Black, light: false)), ("pad_dualsense", () => PlayStation(White, light: true)),
        ("pad_pro", Pro), ("pad_joycons", JoyCons), ("pad_joycon_left", () => JoyConSideways(left: true)), ("pad_joycon_right", () => JoyConSideways(left: false)),
        ("pad_handheld", Handheld), ("pad_other", Other), ("pad_keyboard", Keyboard), ("pad_touch", Touch),
    ];

    private static Canvas Xbox()
    {
        var c = new Canvas(W, H);
        Mirrored(c, 1, [(9, 15), (7, 17), (6, 20), (5, 20), (4, 20), (4, 20), (3, 20), (3, 20), (2, 20), (2, 20), (2, 20), (1, 20), (1, 20), (1, 20), (1, 20), (0, 20), (0, 20), (0, 20),
            (0, 15), (0, 12), (0, 10), (0, 9), (0, 8), (1, 7), (1, 7), (2, 6), (3, 5)]);
        Finish(c, Graphite);
        Stick(c, 8, 6);
        Cross(c, 13, 13, Hole);
        Stick(c, 23, 13);
        Face(c, 27, 5, 0xFFD65AFF, 0x6EB4FFFF, 0xFF6E64FF, 0x78DC78FF);
        c.Fill(19, 4, 4, 4, 0xF4F8FFFF);
        c[19, 4] = c[22, 4] = c[19, 7] = c[22, 7] = Graphite.Lit;
        c.Fill(17, 9, 2, 1, RubberLit);
        c.Fill(23, 9, 2, 1, RubberLit);
        return c;
    }

    private static Canvas PlayStation(Tones tones, bool light)
    {
        var c = new Canvas(W, H);
        Mirrored(c, 2, [(6, 12), (5, 20), (4, 20), (3, 20), (3, 20), (2, 20), (2, 20), (2, 20), (2, 20), (1, 20), (1, 20), (1, 20), (1, 20), (1, 20), (0, 20), (0, 20),
            (0, 19), (0, 11), (0, 10), (0, 9), (0, 8), (0, 7), (1, 7), (1, 6), (2, 5)]);
        Finish(c, tones);
        uint dark = 0x30354EFF;
        // The newer one has a dark piece in the middle, from the pad down to the sticks.
        if (light) { c.Fill(13, 12, 16, 6, dark); c.Fill(12, 14, 18, 4, dark); }
        c.Fill(15, 3, 12, 7, light ? 0xF4F8FFFF : 0x545B7CFF);
        c[15, 9] = c[26, 9] = light ? dark : tones.Body;
        if (light) { c.Fill(14, 4, 1, 6, 0x48B0FFFF); c.Fill(27, 4, 1, 6, 0x48B0FFFF); }
        else c.Fill(15, 3, 12, 1, 0x48B0FFFF);
        c.Fill(12, 4, 1, 2, light ? 0x5C6486FF : RubberLit);
        c.Fill(29, 4, 1, 2, light ? 0x5C6486FF : RubberLit);
        Cross(c, 7, 6, light ? 0x5C6486FF : Hole);
        Face(c, 28, 5, 0x3CC896FF, 0xF07CC8FF, 0xFF6E64FF, 0x6EA0FFFF);
        Stick(c, 12, 13);
        Stick(c, 24, 13);
        c.Fill(20, 14, 2, 2, light ? 0xF4F8FFFF : RubberLit);
        return c;
    }

    private static Canvas Pro()
    {
        var c = new Canvas(W, H);
        Mirrored(c, 1, [(8, 16), (6, 20), (5, 20), (4, 20), (3, 20), (3, 20), (2, 20), (2, 20), (2, 20), (2, 20), (1, 20), (1, 20), (1, 20), (1, 20), (1, 20), (1, 20), (0, 20), (0, 20),
            (0, 20), (0, 13), (0, 10), (0, 9), (0, 8), (0, 8), (1, 7), (1, 7), (2, 6), (3, 5)]);
        // The grips are of another tone.
        Finish(c, Black);
        for (int y = 15; y < H; y++)
            for (int x = 0; x < 8 - Math.Max(0, 18 - y); x++)
            {
                if (c[x, y] == Black.Body) c[x, y] = 0x565E82FF;
                if (c[W - 1 - x, y] == Black.Body) c[W - 1 - x, y] = 0x565E82FF;
            }
        Stick(c, 8, 6);
        Cross(c, 13, 13, Hole);
        Stick(c, 23, 13);
        Face(c, 27, 5, 0xDDE2F0FF, 0xDDE2F0FF, 0xDDE2F0FF, 0xDDE2F0FF);
        c.Fill(15, 5, 3, 1, 0xDDE2F0FF);
        c.Fill(24, 5, 3, 1, 0xDDE2F0FF);
        c.Fill(25, 4, 1, 3, 0xDDE2F0FF);
        c.Fill(18, 9, 2, 2, RubberLit);
        c.Fill(22, 9, 2, 2, 0xFF6E64FF);
        return c;
    }

    /// <summary>The two halves side by side, off the console.</summary>
    private static Canvas JoyCons()
    {
        var c = new Canvas(W, H);
        Half(c, 8, 1, left: true);
        Half(c, 23, 1, left: false);
        return c;
    }

    /// <summary>One half standing, 11 wide and 28 high, with the rail on the inner side.</summary>
    private static void Half(Canvas c, int x, int y, bool left)
    {
        var one = new Canvas(13, 30);
        int[] cut = [5, 3, 2, 1, 1];
        for (int j = 0; j < 28; j++)
            for (int i = 0; i < 11; i++)
                if (i >= (j < 5 ? cut[j] : j > 22 ? cut[27 - j] : 0)) one[(left ? i : 10 - i) + 1, j + 1] = 1;
        Finish(one, left ? Blue : Red);
        int inner = left ? 11 : 1; // the rail
        one.Fill(inner, 3, 1, 24, 0x30354EFF);
        int at = left ? 3 : 4;
        if (left)
        {
            one.Fill(8, 3, 2, 1, Hole);
            Stick(one, at, 6);
            Face(one, at - 1, 14, Hole, Hole, Hole, Hole);
            one.Fill(8, 24, 2, 2, Hole);
        }
        else
        {
            one.Fill(3, 3, 3, 1, Hole);
            one.Fill(4, 2, 1, 3, Hole);
            Face(one, at - 1, 6, Hole, Hole, Hole, Hole);
            Stick(one, at, 16);
            one.Fill(3, 24, 2, 2, Hole);
        }
        for (int j = 0; j < one.Height; j++)
            for (int i = 0; i < one.Width; i++)
                if (one[i, j] != 0) c[x - 1 + i, y - 1 + j] = one[i, j];
    }

    /// <summary>One half alone, held lying down: the rail with SL and SR above, the stick on the left and the four buttons on the right.</summary>
    private static Canvas JoyConSideways(bool left)
    {
        var c = new Canvas(W, H);
        const int top = 8;
        int[] cut = [0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 4, 6];
        Mirrored(c, top, [.. cut.Select(i => (i, 20))]);
        Finish(c, left ? Blue : Red);
        c.Fill(3, top, 36, 1, 0x30354EFF);
        c.Fill(9, top, 6, 1, RubberLit);
        c.Fill(27, top, 6, 1, RubberLit);
        if (left)
        {
            c.Fill(3, top + 2, 1, 3, Hole); // minus
            Stick(c, 8, top + 4);
            Face(c, 20, top + 3, Hole, Hole, Hole, Hole);
            c.Fill(35, top + 3, 2, 2, Hole); // capture
        }
        else
        {
            c.Fill(5, top + 3, 2, 2, Hole); // home
            Stick(c, 14, top + 4);
            Face(c, 26, top + 3, Hole, Hole, Hole, Hole);
            c.Fill(36, top + 3, 3, 1, Hole); // plus
            c.Fill(37, top + 2, 1, 3, Hole);
        }
        return c;
    }

    /// <summary>The console in the hands, with both halves on it.</summary>
    private static Canvas Handheld()
    {
        var c = new Canvas(W, H);
        const int top = 6, high = 18;
        int[] cut = [3, 2, 1];
        for (int j = 0; j < high; j++)
            for (int i = j < 3 ? cut[j] : j >= high - 3 ? cut[high - 1 - j] : 0; i < 20; i++) c[i + 1, top + j] = c[40 - i, top + j] = 1;
        Finish(c, Black);
        for (int j = top; j < top + high; j++)
            for (int i = 1; i <= 8; i++)
            {
                if (c[i, j] is var a && a != 0) c[i, j] = a == Black.Lit ? Blue.Lit : a == Black.Shade ? Blue.Shade : a == Black.Body ? Blue.Body : a;
                if (c[W - 1 - i, j] is var b && b != 0) c[W - 1 - i, j] = b == Black.Lit ? Red.Lit : b == Black.Shade ? Red.Shade : b == Black.Body ? Red.Body : b;
            }
        c.Fill(10, top + 2, 22, high - 4, 0x1C4860FF);
        for (int j = 0; j < 6; j++) c.Fill(12 + j, top + 10 - j, 2, 1, 0x48A0A8FF); // the light on the glass
        Dot(c, 3, top + 4, 4);
        Small(c, 3, top + 10);
        Small(c, 35, top + 4);
        Dot(c, 35, top + 10, 4);
        return c;

        static void Dot(Canvas c, int x, int y, int side)
        {
            c.Fill(x, y, side, side, Hole);
            c.Fill(x + 1, y + 1, side - 2, side - 2, RubberLit);
        }
        static void Small(Canvas c, int x, int y)
        {
            c.Fill(x + 1, y, 2, 1, Hole);
            c.Fill(x, y + 1, 1, 2, Hole);
            c.Fill(x + 3, y + 1, 1, 2, Hole);
            c.Fill(x + 1, y + 3, 2, 1, Hole);
        }
    }

    /// <summary>A controller of no known make, and the place where nobody is yet: only its shape.</summary>
    private static Canvas Other()
    {
        var c = new Canvas(W, H);
        Mirrored(c, 3, [(7, 14), (5, 20), (4, 20), (3, 20), (2, 20), (2, 20), (1, 20), (1, 20), (1, 20), (1, 20), (0, 20), (0, 20), (0, 20), (0, 20), (0, 20), (0, 13), (0, 10), (0, 9), (0, 8), (1, 7), (2, 6), (3, 5)]);
        Finish(c, Plain);
        Cross(c, 7, 7, Hole);
        Face(c, 28, 6, Hole, Hole, Hole, Hole);
        c.Fill(17, 8, 3, 1, Hole);
        c.Fill(22, 8, 3, 1, Hole);
        Stick(c, 13, 12);
        Stick(c, 23, 12);
        return c;
    }

    private static Canvas Keyboard()
    {
        var c = new Canvas(W, H);
        Mirrored(c, 7, [(1, 20), .. Enumerable.Repeat((0, 20), 14), (1, 20)]);
        Finish(c, Black);
        for (int row = 0; row < 3; row++)
            for (int key = 0; key < 9; key++)
                if (row != 2 || key is 0 or 8) c.Fill(4 + key * 4, 9 + row * 4, 2, 3, 0xDDE2F0FF);
        c.Fill(8, 17, 26, 3, 0xDDE2F0FF);
        // W, A, S and D, which are what moves.
        c.Fill(12, 9, 2, 3, 0xFFD65AFF);
        c.Fill(8, 13, 2, 3, 0xFFD65AFF);
        c.Fill(12, 13, 2, 3, 0xFFD65AFF);
        c.Fill(16, 13, 2, 3, 0xFFD65AFF);
        return c;
    }

    private static Canvas Touch()
    {
        var c = new Canvas(W, H);
        Mirrored(c, 5, [(2, 20), (1, 20), .. Enumerable.Repeat((0, 20), 16), (1, 20), (2, 20)]);
        Finish(c, Black);
        c.Fill(5, 7, 32, 16, 0x1C4860FF);
        for (int side = 0; side < 2; side++)
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    float d = MathF.Sqrt((x - 3.5f) * (x - 3.5f) + (y - 3.5f) * (y - 3.5f));
                    if (side == 0 ? d is < 4.2f and > 2.9f || d < 1.6f : d < 3.8f && (x + y) % 2 == 0 || d is < 4.2f and > 2.9f) c[(side == 0 ? 8 : 26) + x, 12 + y] = 0x88D8D8FF;
                }
        return c;
    }

    /// <summary>A body given by its left half: where each row starts and where it ends, 20 being the middle. The right half is the same one, mirrored.</summary>
    private static void Mirrored(Canvas c, int top, (int From, int To)[] rows)
    {
        for (int y = 0; y < rows.Length; y++)
            for (int x = rows[y].From; x < rows[y].To; x++) c[x + 1, y + top] = c[W - 2 - x, y + top] = 1;
    }

    /// <summary>Light above, shade below and a line around what is still a flat shape.</summary>
    private static void Finish(Canvas c, Tones tones)
    {
        for (int y = 0; y < c.Height; y++)
            for (int x = 0; x < c.Width; x++)
                if (c[x, y] == 1) c[x, y] = c[x, y - 1] == 0 ? tones.Lit : c[x, y + 1] == 0 ? tones.Shade : tones.Body;
        c.Outline(tones.Line, tones.Line);
    }

    private static void Stick(Canvas c, int x, int y)
    {
        c.Fill(x + 1, y, 4, 6, Hole);
        c.Fill(x, y + 1, 6, 4, Hole);
        c.Fill(x + 1, y + 1, 4, 4, Rubber);
        c.Fill(x + 2, y + 1, 2, 1, RubberLit);
        c.Fill(x + 1, y + 2, 1, 2, RubberLit);
    }

    private static void Cross(Canvas c, int x, int y, uint color)
    {
        c.Fill(x + 2, y, 2, 6, color);
        c.Fill(x, y + 2, 6, 2, color);
    }

    /// <summary>The four buttons, 2x2 each, in a square of 8.</summary>
    private static void Face(Canvas c, int x, int y, uint above, uint left, uint right, uint below)
    {
        c.Fill(x + 3, y, 2, 2, above);
        c.Fill(x, y + 3, 2, 2, left);
        c.Fill(x + 6, y + 3, 2, 2, right);
        c.Fill(x + 3, y + 6, 2, 2, below);
    }
}
