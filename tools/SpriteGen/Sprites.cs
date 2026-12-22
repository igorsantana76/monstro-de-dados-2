namespace SpriteGen;

/// <summary>Placeholder art, drawn in code. Ramps run dark to light and shift hue as they go.</summary>
internal static class Sprites
{
    private const uint Dark = 0x140C24FF, DarkLit = 0x34204CFF;


    /// <summary>A dark circuit-board tile; variants add traces and a chip.</summary>
    public static Canvas Floor(int variant)
    {
        const uint shade = 0x0E1230FF, basic = 0x141A3CFF, lit = 0x1C264CFF, trace = 0x24406CFF, glow = 0x347890FF;
        var c = new Canvas(16, 16);
        c.Fill(0, 0, 16, 16, basic);
        c.Fill(0, 0, 16, 1, lit);
        c.Fill(0, 0, 1, 16, lit);
        c.Fill(0, 15, 16, 1, shade);
        c.Fill(15, 0, 1, 16, shade);
        switch (variant)
        {
            case 1:
                c.Fill(0, 7, 9, 1, trace);
                c.Fill(8, 7, 1, 9, trace);
                c.Fill(7, 6, 3, 3, trace);
                c[8, 7] = glow;
                break;
            case 2:
                c.Fill(4, 4, 8, 8, shade);
                c.Fill(4, 4, 8, 1, trace);
                c.Fill(4, 4, 1, 8, trace);
                for (int i = 5; i < 12; i += 2) { c[i, 2] = trace; c[i, 13] = trace; }
                c[6, 6] = glow;
                break;
            case 3:
                for (int i = 0; i < 16; i++)                        // dithered worn patch
                    for (int j = 0; j < 16; j++)
                        if ((i + j) % 2 == 0 && Math.Abs(i - 8) + Math.Abs(j - 8) < 6) c[i, j] = lit;
                break;
        }
        return c;
    }

    public static Canvas StickBase()
    {
        var c = new Canvas(48, 48);
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
            {
                float d = MathF.Sqrt((x - 23.5f) * (x - 23.5f) + (y - 23.5f) * (y - 23.5f));
                if (d < 24 && d >= 22) c[x, y] = x + y < 47 ? 0x88D8D8FF : 0x3C7F8CFF;
                else if (d < 22 && x % 2 == 0 && y % 2 == 0) c[x, y] = 0x3C7F8CFF; // dither, not alpha
            }
        return c;
    }

    public static Canvas StickKnob()
    {
        var c = new Canvas(20, 20);
        c.Ball(10, 10, 8.6f, 8.6f, [0x1C4860FF, 0x2C7088FF, 0x48A0A8FF, 0x88D8D0FF, 0xD8FFF0FF]);
        c.Outline(Dark, DarkLit);
        return c;
    }
}
