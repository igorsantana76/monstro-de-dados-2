namespace SpriteGen;

/// <summary>Placeholder art, drawn in code. Ramps run dark to light and shift hue as they go.</summary>
internal static class Sprites
{
    private static readonly uint[] Hide = [0x2A1840FF, 0x40245CFF, 0x5C3478FF, 0x7E4C94FF, 0xA66CACFF];
    private static readonly uint[] Belly = [0x8C4C5CFF, 0xC07868FF, 0xE8A880FF, 0xFAD0A0FF];
    private static readonly uint[] Ember = [0x9C2438FF, 0xD84030FF, 0xF87830FF, 0xFFB840FF, 0xFFF098FF];
    private const uint Dark = 0x140C24FF, DarkLit = 0x34204CFF;

    /// <summary>A round, plum-coloured creature with an ember crest and tail.</summary>
    public static Canvas Monster(int frame)
    {
        var c = new Canvas(24, 24);
        int bob = frame % 2;                        // body dips on every other frame
        float step = frame == 1 ? 1.5f : frame == 3 ? -1.5f : 0;
        float flick = frame % 2 == 0 ? 0 : 0.8f;

        c.Ball(4.5f, 14 + bob - flick, 2.6f, 2.8f, Ember);         // tail flame
        c.Ball(3.6f, 11 + bob - flick, 1.4f, 2.2f, Ember);
        c.Ball(9 + step, 20.4f - MathF.Max(0, step), 2.6f, 2, Hide);
        c.Ball(15.5f - step, 20.4f - MathF.Max(0, -step), 2.6f, 2, Hide);
        c.Ball(8.6f, 5.4f + bob - flick, 1.6f, 3, Ember);          // crest
        c.Ball(12.4f, 4.2f + bob - flick, 1.8f, 3.4f, Ember);
        c.Ball(16.2f, 5.6f + bob - flick, 1.5f, 2.8f, Ember);
        c.Ball(12.4f, 13 + bob, 7.6f, 7, Hide);
        c.Ball(13.6f, 16.6f + bob, 4.4f, 3, Belly);
        c.Outline(Dark, DarkLit);
        foreach (int x in new[] { 11, 16 })                         // eyes look right
        {
            c.Fill(x, 10 + bob, 2, 4, Dark);
            c[x, 10 + bob] = 0xFFF8E0FF;
            c[x + 1, 13 + bob] = 0xF87830FF;
        }
        return c;
    }

    /// <summary>An 8x8 data shard that narrows on its second frame.</summary>
    public static Canvas Mote(int frame, uint[] ramp)
    {
        var c = new Canvas(8, 8);
        int half = frame == 0 ? 2 : 1;
        for (int y = 1; y <= 6; y++)
            for (int x = 4 - half; x < 4 + half; x++)
            {
                float dx = MathF.Abs(x + 0.5f - 4) / half, dy = MathF.Abs(y + 0.5f - 4) / 3;
                if (dx + dy > 1.25f) continue;
                int tone = (x < 4 ? 2 : 0) + (y < 4 ? 1 : 0);
                c[x, y] = ramp[tone];
            }
        return c;
    }

    public static readonly uint[] Cyan = [0x1C5878FF, 0x2C90A8FF, 0x58D0D0FF, 0xC8FFF0FF];
    public static readonly uint[] Violet = [0x5C2C88FF, 0x8848C0FF, 0xC080E8FF, 0xF4D0FFFF];
    public static readonly uint[] Lime = [0x24683CFF, 0x4CA040FF, 0xA0D850FF, 0xF0FFA8FF];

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
