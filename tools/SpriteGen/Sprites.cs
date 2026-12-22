namespace SpriteGen;

/// <summary>The stick and the buttons of the 2D panel, drawn in code.</summary>
internal static class Sprites
{
    private const uint Dark = 0x140C24FF, DarkLit = 0x34204CFF;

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

    public static Canvas Button(int pressed)
    {
        var c = new Canvas(34, 34);
        for (int y = 0; y < 34; y++)
            for (int x = 0; x < 34; x++)
            {
                float d = MathF.Sqrt((x - 16.5f) * (x - 16.5f) + (y - 16.5f) * (y - 16.5f));
                if (d < 17 && d >= 15) c[x, y] = x + y < 33 ? 0x88D8D8FFu : 0x3C7F8CFFu;
                else if (d < 15) c[x, y] = pressed == 1 || (x + y) % 2 == 0 ? 0x1C4860FFu : 0x141A3CFFu;
            }
        return c;
    }
}
