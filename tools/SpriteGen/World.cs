namespace SpriteGen;

/// <summary>Monsters, enemies, structures, pickups and tiles. Ramps run dark to light.</summary>
internal static class World
{
    private const uint Ink = 0x140C24FF, InkLit = 0x34204CFF, White = 0xFFF8E0FF;

    private static readonly uint[] Plum = [0x2A1840FF, 0x40245CFF, 0x5C3478FF, 0x7E4C94FF, 0xA66CACFF];
    private static readonly uint[] Fire = [0x9C2438FF, 0xD84030FF, 0xF87830FF, 0xFFB840FF, 0xFFF098FF];
    private static readonly uint[] Gold = [0x80501CFF, 0xB87820FF, 0xE8A828FF, 0xFFD850FF, 0xFFF8B0FF];
    private static readonly uint[] Teal = [0x10384CFF, 0x185C70FF, 0x208C94FF, 0x40C0B8FF, 0x90ECD8FF];
    private static readonly uint[] Ice = [0x283C78FF, 0x3868B0FF, 0x58A0D8FF, 0x90D4F0FF, 0xE4FCFFFF];
    private static readonly uint[] Snow = [0x58608CFF, 0x8C98C0FF, 0xB8C8E0FF, 0xDCECF8FF, 0xFFFFFFFF];
    private static readonly uint[] Rot = [0x2C3418FF, 0x485420FF, 0x6C7C28FF, 0x98A838FF, 0xC8D868FF];
    private static readonly uint[] Rose = [0x581838FF, 0x8C2450FF, 0xC03868FF, 0xE86488FF, 0xFFA4B0FF];
    private static readonly uint[] Steel = [0x1C2030FF, 0x30384CFF, 0x4C586CFF, 0x747F94FF, 0xA8B4C4FF];
    private static readonly uint[] Moss = [0x102C24FF, 0x1C4830FF, 0x2C6C3CFF, 0x48944CFF, 0x80C468FF];

    /// <summary>Index 0 is the young monster, 1-2 the first evolutions, 3-4 the final ones.</summary>
    public static Canvas Monster(int kind, int form, int frame)
    {
        int size = form == 0 ? 24 : form < 3 ? 28 : 32;
        var c = new Canvas(size, size);
        uint[] hide = kind switch { 0 => Plum, 1 => Teal, 2 => Snow, 3 => Moss, _ => Steel };
        uint[] crest = kind switch { 0 => Fire, 1 => Gold, 2 => Ice, 3 => Gold, _ => Rose };
        if (form == 2) (hide, crest) = (crest, hide);
        if (form == 3) hide = kind switch { 0 => Rose, 1 => Steel, 2 => Ice, 3 => Teal, _ => Plum };
        if (form == 4) { hide = kind switch { 0 => Gold, 1 => Plum, 2 => Steel, 3 => Rose, _ => Snow }; crest = kind == 2 ? Ice : Fire; }
        float s = size / 24f, bob = frame % 2, step = frame == 1 ? 1.5f : frame == 3 ? -1.5f : 0;
        void Ball(float x, float y, float rx, float ry, uint[] ramp) => c.Ball(x * s, y * s, rx * s, ry * s, ramp);

        Ball(4.5f, 14 + bob, 2.6f, 2.8f, crest);
        Ball(9 + step, 20.4f - MathF.Max(0, step), 2.6f, 2, hide);
        Ball(15.5f - step, 20.4f - MathF.Max(0, -step), 2.6f, 2, hide);
        if (kind == 0) { Ball(8.6f, 5.4f + bob, 1.6f, 3, crest); Ball(12.4f, 4.2f + bob, 1.8f, 3.4f, crest); Ball(16.2f, 5.6f + bob, 1.5f, 2.8f, crest); }
        else if (kind == 1) { Ball(7, 5 + bob, 1.3f, 4.6f, crest); Ball(17.4f, 5 + bob, 1.3f, 4.6f, crest); Ball(3, 10 + bob, 2, 1.2f, crest); }
        else if (kind == 2) { Ball(12, 4.6f + bob, 3, 3.6f, crest); Ball(6, 8 + bob, 2, 2.4f, crest); Ball(18.4f, 8 + bob, 2, 2.4f, crest); }
        else if (kind == 3) { Ball(12, 6 + bob, 6, 2.2f, crest); Ball(5, 7 + bob, 2.4f, 2.4f, hide); Ball(19, 7 + bob, 2.4f, 2.4f, hide); }
        else { Ball(12.4f, 3.4f + bob, 1.6f, 1.6f, crest); Ball(12.4f, 6 + bob, 0.8f, 2, Steel); Ball(3.4f, 9 - bob, 2.6f, 1.4f, Snow); Ball(21, 9 - bob, 2.6f, 1.4f, Snow); }
        if (form > 0) { Ball(4.6f, 17 + bob, 2.4f, 1.8f, crest); Ball(20, 16.5f + bob, 2.2f, 1.8f, crest); }
        if (form > 2) { Ball(3.4f, 6 + bob, 2.4f, 2.4f, crest); Ball(20.8f, 6 + bob, 2.4f, 2.4f, crest); }
        Ball(12.4f, 13 + bob, 7.6f, 7, hide);
        Ball(13.6f, 16.6f + bob, 4.4f, 3, kind == 2 ? Ice : Gold);
        c.Outline(Ink, InkLit);
        foreach (int x in new[] { (int)(11 * s), (int)(16 * s) })
        {
            int y = (int)((10 + bob) * s);
            c.Fill(x, y, 2, 4, Ink);
            c[x, y] = White;
            c[x + 1, y + 3] = crest[2];
        }
        return c;
    }

    public static Canvas Enemy(string id, int frame)
    {
        int size = id == "tank" ? 20 : id == "bigtank" ? 32 : 16;
        var c = new Canvas(size, size);
        int w = frame % 2;
        switch (id)
        {
            case "chaser": // glitched beetle
                c.Ball(8, 9, 5.5f, 4.5f + w * 0.5f, Rot);
                c.Ball(8, 5.5f, 3, 2.5f, Rot);
                c.Fill(2, 12 + w, 2, 2, Rot[1]); c.Fill(12, 13 - w, 2, 2, Rot[1]); c.Fill(6, 14 - w, 2, 2, Rot[1]);
                break;
            case "swarm": // small bit-fly
                c.Ball(8, 9, 3, 3, Rose);
                c.Ball(4, 6 + w * 2, 2.6f, 1.6f, Snow); c.Ball(12, 6 + w * 2, 2.6f, 1.6f, Snow);
                break;
            case "exploder": // round bomb with a spark
                c.Ball(8, 9.5f, 5.5f, 5.5f, Fire);
                c.Fill(8, 1 + w, 2, 3, Gold[3]); c.Fill(10, 1 + w, 2, 1, White);
                break;
            case "splitter": // two cells stuck together
                c.Ball(5.5f - w * 0.5f, 9, 4.5f, 5, Moss); c.Ball(10.5f + w * 0.5f, 9, 4.5f, 5, Moss);
                break;
            case "shooter": // floating eye turret
                c.Ball(8, 7 + w, 5.5f, 5.5f, Steel);
                c.Ball(8, 7 + w, 2.5f, 2.5f, Rose);
                c.Fill(3, 14, 10, 1, Steel[1]);
                break;
            case "popup": // a nagging window
                c.Fill(2, 3 - w + 1, 12, 11, Snow[3]); c.Fill(2, 3 - w + 1, 12, 3, Ice[1]);
                c.Fill(11, 4 - w + 1, 2, 1, Rose[3]); c.Fill(4, 14, 2, 1 + w, Snow[1]); c.Fill(10, 14, 2, 2 - w, Snow[1]);
                break;
            case "tank": // armoured server
                c.Fill(3, 2 + w, 14, 15, Steel[2]); c.Fill(3, 2 + w, 14, 2, Steel[4]); c.Fill(15, 4 + w, 2, 13, Steel[1]);
                for (int y = 11; y < 16; y += 2) c.Fill(5, y + w, 8, 1, Steel[0]);
                c.Fill(4, 17 + w, 4, 2 - w, Steel[1]); c.Fill(12, 17 + w, 4, 2 - w, Steel[1]);
                break;
            case "bigtank":
                c.Fill(5, 3 + w, 22, 25, Rose[1]); c.Fill(5, 3 + w, 22, 3, Rose[3]); c.Fill(24, 6 + w, 3, 22, Rose[0]);
                for (int y = 18; y < 27; y += 3) c.Fill(8, y + w, 14, 1, Ink);
                c.Fill(6, 28 + w, 7, 3 - w, Rose[0]); c.Fill(19, 28 + w, 7, 3 - w, Rose[0]);
                break;
            case "charger": // horned cargo mule
                c.Ball(8, 10, 6, 4.5f, Gold); c.Ball(8, 6 + w, 3.5f, 3, Gold);
                c.Fill(3, 3 + w, 2, 3, Snow[4]); c.Fill(11, 3 + w, 2, 3, Snow[4]); c.Fill(3, 13, 2, 2 + w, Gold[0]); c.Fill(11, 13, 2, 3 - w, Gold[0]);
                break;
            case "thief": // hooded sneak with a sack
                c.Ball(8, 8 + w, 4.5f, 5, Steel); c.Fill(5, 3 + w, 6, 3, Steel[1]); c.Ball(12, 11 - w, 3, 3, Gold);
                c.Fill(5, 13, 2, 2 + w, Steel[0]); c.Fill(9, 13, 2, 3 - w, Steel[0]);
                break;
            case "rage": // spiky red antivirus
                c.Ball(8, 9, 5, 5, Rose);
                for (int k = 0; k < 8; k++) c.Fill(8 + (int)MathF.Round(MathF.Cos(k * 0.785f + w * 0.4f) * 6), 9 + (int)MathF.Round(MathF.Sin(k * 0.785f + w * 0.4f) * 6), 1, 2, Fire[3]);
                break;
            case "zombie": // cracked old server
                c.Fill(4, 3 + w, 9, 11, Moss[2]); c.Fill(4, 3 + w, 9, 2, Moss[4]); c.Fill(12, 5 + w, 1, 9, Moss[1]);
                c.Fill(6, 11 + w, 5, 1, Ink); c.Fill(8, 5 + w, 1, 3, Ink); c.Fill(4, 14 + w, 3, 2 - w, Moss[0]); c.Fill(10, 14 + w, 3, 2 - w, Moss[0]);
                break;
        }
        c.Outline(Ink, InkLit);
        int eye = id switch { "tank" => 6, "bigtank" => 10, "popup" => 9, "chaser" => 4, _ => 8 };
        if (id != "shooter")
        {
            int left = size / 2 - (id == "swarm" ? 2 : 3);
            foreach (int x in new[] { left, size / 2 + (id == "swarm" ? 1 : 2) })
            {
                c.Fill(x, eye, id == "bigtank" ? 2 : 1, 2, id == "popup" ? Ink : White);
                c[x, eye + 1] = id == "popup" ? Ink : Fire[3];
            }
        }
        return c;
    }

    /// <summary>Raiz Mestra: a tree of cables with one glowing eye.</summary>
    public static Canvas Boss(int frame)
    {
        var c = new Canvas(64, 64);
        int w = frame % 2;
        foreach (int i in new[] { 0, 1, 2, 3, 4 })
        {
            float x = 8 + i * 12;
            for (int k = 0; k < 8; k++) c.Ball(x + (i - 2) * k * 0.6f, 44 + k * 2.2f + ((i + w) % 2), 3.4f - k * 0.2f, 3, Moss);
            for (int k = 0; k < 6; k++) c.Ball(32 + (i - 2) * (6 + k * 1.8f), 24 - k * 3.4f + w, 3, 3, Moss);
            c.Ball(32 + (i - 2) * 16.4f, 5 + w, 3, 3, Fire);
        }
        c.Ball(32, 34, 19, 19, Moss);
        c.Outline(Ink, InkLit);
        c.Ball(32, 31, 9, 8 - w, Gold);
        c.Ball(32, 31, 3, 6 - w, Fire);
        c.Fill(22, 43, 20, 2, Ink);
        for (int x = 23; x < 41; x += 4) c.Fill(x, 45, 2, 2, White);
        return c;
    }

    /// <summary>The other five bosses, 64x64 like Raiz Mestra.</summary>
    public static Canvas Boss(string id, int frame)
    {
        var c = new Canvas(64, 64);
        int w = frame % 2;
        switch (id)
        {
            case "thorn": // a red, spined version of the cable tree
                for (int i = 0; i < 12; i++)
                {
                    float a = i * MathF.Tau / 12 + w * 0.1f;
                    for (int k = 0; k < 6; k++) c.Ball(32 + MathF.Cos(a) * (16 + k * 2.6f), 33 + MathF.Sin(a) * (14 + k * 2.4f), 3.4f - k * 0.45f, 3.4f - k * 0.45f, Rose);
                }
                c.Ball(32, 33, 18, 17, Moss); break;
            case "pharaoh": // a server in a striped headdress
                c.Fill(8, 8 + w, 48, 14, Gold[2]); c.Fill(6, 20 + w, 12, 30, Gold[2]); c.Fill(46, 20 + w, 12, 30, Gold[2]);
                for (int y = 12; y < 48; y += 7) { c.Fill(8, y + w, 10, 3, Ice[1]); c.Fill(46, y + w, 10, 3, Ice[1]); }
                c.Fill(18, 18 + w, 28, 40, Steel[2]); c.Fill(18, 18 + w, 28, 3, Steel[4]);
                for (int y = 44; y < 56; y += 4) c.Fill(22, y + w, 20, 1, Steel[0]);
                c.Fill(29, 3 + w, 6, 8, Gold[3]); break;
            case "worm": // segments curling up out of the sand
                for (int k = 6; k >= 0; k--) c.Ball(14 + k * 6 - (k % 2 == 0 ? w : -w), 52 - MathF.Sin(k * 0.55f) * 30, 7 + (6 - k) * 0.5f, 7 + (6 - k) * 0.5f, Gold);
                c.Ball(17, 46 + w, 13, 12, Gold); break;
            case "zero": // a frozen processor with pins
                for (int i = 14; i < 52; i += 6) { c.Fill(i, 4, 3, 56, Snow[1]); c.Fill(4, i, 56, 3, Snow[1]); }
                c.Fill(12, 12, 40, 40, Ice[2]); c.Fill(12, 12, 40, 4, Ice[4]); c.Fill(48, 16, 4, 36, Ice[0]);
                c.Ball(20 + w, 54, 4, 6, Ice); c.Ball(44 - w, 54, 4, 7, Ice); break;
            default: // cooler: a big angry fan
                c.Fill(6, 6, 52, 52, Steel[2]); c.Fill(6, 6, 52, 4, Steel[4]); c.Fill(54, 10, 4, 48, Steel[0]);
                c.Ball(32, 32, 22, 22, Steel);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathF.Tau / 6 + w * 0.52f;
                    for (int k = 2; k < 8; k++) c.Ball(32 + MathF.Cos(a + k * 0.09f) * k * 2.6f, 32 + MathF.Sin(a + k * 0.09f) * k * 2.6f, 2.6f, 2.6f, Ice);
                }
                break;
        }
        c.Outline(Ink, InkLit);
        c.Ball(32, 32, 9, 8 - w, id == "zero" ? Snow : Gold);
        c.Ball(32, 32, 3, 6 - w, id == "zero" ? Ice : Fire);
        c.Fill(24, 43, 16, 2, Ink);
        for (int x = 25; x < 39; x += 4) c.Fill(x, 45, 2, 2, White);
        return c;
    }

    /// <summary>Objective targets: a dead network node, a backup disk and a guardian's sigil.</summary>
    public static Canvas Objective(int kind, int frame)
    {
        var c = new Canvas(24, 24);
        int w = frame % 2;
        if (kind == 0)
        {
            c.Fill(5, 12, 14, 9, Steel[2]); c.Fill(5, 12, 14, 2, Steel[4]); c.Fill(11, 4, 2, 9, Steel[3]);
            c.Ball(12, 5, 3.5f, 3.5f, w == 0 ? Rose : Fire);
            c.Fill(7, 16, 2, 2, Gold[3]); c.Fill(11, 16, 2, 2, Steel[0]); c.Fill(15, 16, 2, 2, Steel[0]);
        }
        else if (kind == 1)
        {
            c.Fill(5, 5 + w, 14, 14, Teal[2]); c.Fill(5, 5 + w, 14, 2, Teal[4]); c.Fill(8, 5 + w, 8, 5, Snow[3]); c.Fill(13, 6 + w, 2, 3, Steel[1]);
            c.Fill(7, 12 + w, 10, 7, Snow[4]); c.Fill(9, 14 + w, 6, 1, Teal[1]); c.Fill(9, 16 + w, 6, 1, Teal[1]);
        }
        else
        {
            c.Ball(12, 12, 9, 9, Plum); c.Ball(12, 12, 5 - w, 5 - w, Rose); c.Fill(11, 1 + w, 2, 4, Gold[3]); c.Fill(11, 19 - w, 2, 4, Gold[3]);
            c.Fill(1 + w, 11, 4, 2, Gold[3]); c.Fill(19 - w, 11, 4, 2, Gold[3]);
        }
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Sand(int variant)
    {
        var c = new Canvas(16, 16);
        c.Fill(0, 0, 16, 16, 0x6C5030FF);
        for (int i = 0; i < 18; i++)
        {
            int x = (i * 7 + variant * 5) % 16, y = (i * 11 + variant * 3) % 16;
            c[x, y] = i % 3 == 0 ? 0x9C7C48FFu : 0x54381FFFu;
        }
        c.Fill(2 + variant * 3, 5 + variant, 6, 1, 0x8C6C3CFF);
        return c;
    }

    public static Canvas IceTile()
    {
        var c = new Canvas(16, 16);
        c.Fill(0, 0, 16, 16, 0x3868A0FF);
        c.Fill(0, 0, 16, 1, 0x90D4F0FF); c.Fill(0, 0, 1, 16, 0x58A0D8FF);
        for (int i = 3; i < 9; i++) c[i, 11 - i] = 0xE4FCFFFF;
        for (int i = 9; i < 13; i++) c[i, 22 - i] = 0x90D4F0FF;
        return c;
    }

    public static Canvas Fan(int frame)
    {
        var c = new Canvas(16, 16);
        c.Fill(0, 0, 16, 16, 0x1C2030FF);
        c.Fill(1, 1, 14, 14, 0x30384CFF);
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.PI / 2 + frame * MathF.PI / 6;
            for (int r = 1; r < 7; r++) c.Fill(7 + (int)MathF.Round(MathF.Cos(a + r * 0.12f) * r), 7 + (int)MathF.Round(MathF.Sin(a + r * 0.12f) * r), 2, 2, 0x747F94FF);
        }
        c.Fill(7, 7, 2, 2, 0xA8B4C4FF);
        return c;
    }

    public static Canvas Boomerang(int frame)
    {
        var c = new Canvas(10, 10);
        if (frame % 2 == 0) { c.Fill(2, 2, 6, 2, Gold[3]); c.Fill(2, 2, 2, 6, Gold[2]); }
        else { c.Fill(2, 6, 6, 2, Gold[3]); c.Fill(6, 2, 2, 6, Gold[2]); }
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Saw(int frame)
    {
        var c = new Canvas(16, 16);
        c.Ball(8, 8, 5.5f, 5.5f, Steel);
        for (int i = 0; i < 8; i++) { float a = i * 0.785f + frame * 0.39f; c.Fill(7 + (int)MathF.Round(MathF.Cos(a) * 6), 7 + (int)MathF.Round(MathF.Sin(a) * 6), 2, 2, Snow[3]); }
        c.Fill(7, 7, 2, 2, Fire[3]);
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Drone(int frame)
    {
        var c = new Canvas(12, 12);
        c.Ball(6, 7, 3.5f, 3, Steel); c.Fill(1, 2 + frame % 2, 4, 1, Snow[3]); c.Fill(7, 3 - frame % 2, 4, 1, Snow[3]); c.Fill(5, 6, 2, 2, Rose[3]);
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Mine(int frame)
    {
        var c = new Canvas(10, 10);
        c.Ball(5, 6, 3.5f, 2.8f, Moss); c.Fill(4, 2, 2, 2, frame % 2 == 0 ? Fire[3] : Fire[1]);
        c.Outline(Ink, InkLit);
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

    public static Canvas Tower(int kind, int frame)
    {
        var c = new Canvas(24, 32);
        uint[] ramp = kind switch { 0 => Teal, 1 => Gold, 2 => Ice, 3 => Moss, 4 => Rose, _ => Fire };
        c.Fill(10, 10, 4, 19, Steel[2]); c.Fill(10, 10, 1, 19, Steel[4]);
        for (int y = 14; y < 28; y += 4) c.Fill(7, y, 10, 1, Steel[3]);
        c.Fill(5, 28, 14, 3, Steel[1]); c.Fill(5, 28, 14, 1, Steel[3]);
        c.Ball(12, 7, 5, 5, ramp);
        c.Outline(Ink, InkLit);
        int r = 2 + frame * 2;
        foreach (int side in new[] { -1, 1 })
            for (int i = -r / 2; i <= r / 2; i++) c[12 + side * (6 + r / 2) - (Math.Abs(i) > r / 4 ? side : 0), 7 + i] = ramp[3];
        return c;
    }

    /// <summary>A photocopier with a sliding light.</summary>
    public static Canvas Copier(int frame)
    {
        var c = new Canvas(20, 18);
        c.Fill(2, 6, 16, 10, Snow[1]); c.Fill(2, 6, 16, 2, Snow[3]); c.Fill(4, 2, 12, 4, Steel[2]);
        c.Fill(4 + frame * 8, 3, 4, 2, Teal[4]); c.Fill(5, 11, 10, 2, Steel[0]); c.Fill(6, 12, 8, 3, White);
        c.Outline(Ink, InkLit);
        return c;
    }

    /// <summary>A hooded figure selling modules.</summary>
    public static Canvas Contact(int frame)
    {
        var c = new Canvas(18, 20);
        c.Ball(9, 13, 7, 7, Steel);
        c.Ball(9, 7, 6, 6, Steel);
        c.Ball(9, 8, 3.5f, 3.5f, [Ink, Ink]);
        c.Outline(Ink, InkLit);
        c.Fill(7, 8, 1, 1 + frame, Gold[3]); c.Fill(10, 8, 1, 1 + frame, Gold[3]);
        return c;
    }

    public static Canvas Zip()
    {
        var c = new Canvas(16, 16);
        c.Fill(2, 3, 6, 2, Gold[3]); c.Fill(2, 5, 12, 9, Gold[2]); c.Fill(2, 5, 12, 2, Gold[3]); c.Fill(2, 12, 12, 2, Gold[1]);
        for (int y = 5; y < 13; y += 2) { c[7, y] = Steel[0]; c[8, y + 1] = Steel[4]; }
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Cache()
    {
        var c = new Canvas(12, 12);
        c.Fill(3, 3, 6, 8, Steel[2]); c.Fill(2, 2, 8, 2, Steel[3]); c.Fill(4, 5, 1, 5, Steel[1]); c.Fill(7, 5, 1, 5, Steel[1]);
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Portal(int frame)
    {
        var c = new Canvas(32, 32);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = x - 15.5f, dy = (y - 15.5f) * 1.4f, d = MathF.Sqrt(dx * dx + dy * dy);
                if (d > 15) continue;
                int band = ((int)(d / 2.5f) + 4 - frame) % 4;
                c[x, y] = d > 13 ? Ice[3] : Plum[1 + band];
            }
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Pickup(string id, int frame)
    {
        var c = new Canvas(10, 10);
        int w = frame % 2;
        switch (id)
        {
            case "xp": c.Fill(4, 2, 2, 6, Teal[4]); c.Fill(3, 3 + w, 4, 4 - w * 2, Teal[3]); break;
            case "bits": c.Ball(5, 5, 3.5f - w, 3.5f, Gold); break;
            case "heal": c.Fill(4, 2, 2, 6, Rose[4]); c.Fill(2, 4, 6, 2, Rose[4]); break;
            case "magnet": c.Fill(2, 2, 6, 3, Rose[2]); c.Fill(2, 5, 2, 3, Snow[3]); c.Fill(6, 5, 2, 3, Snow[3]); break;
            case "bomb": c.Ball(5, 6, 3.5f, 3.5f, Steel); c.Fill(6, 1 + w, 2, 2, Fire[3]); break;
            case "freeze": c.Fill(4, 1, 2, 8, Ice[4]); c.Fill(1, 4, 8, 2, Ice[4]); c.Fill(3, 3, 4, 4, Ice[3]); break;
            case "overclock": c.Ball(5, 5, 3.5f, 3.5f, Fire); c.Fill(4, 2, 2, 4, White); c.Fill(4, 7, 2, 1 + w, White); break;
            case "proxy": c.Fill(2, 2, 6, 4, Teal[3]); c.Fill(3, 6, 4, 2, Teal[2]); c.Fill(4, 8, 2, 1, Teal[1]); c.Fill(4, 3 + w, 2, 2, White); break;
            case "stonks": c.Ball(5, 5, 4, 4, Moss); c.Fill(4, 2 + w, 2, 6, Gold[4]); break;
            case "turbo": for (int y = 1; y < 9; y++) c.Fill(y < 5 ? 6 - y / 2 : 8 - y / 2 - 1, y, 3, 1, Gold[3]); break;
        }
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Shot(bool hostile, int frame)
    {
        var c = new Canvas(8, 8);
        c.Ball(4, 4, 3 - frame * 0.5f, 3 - frame * 0.5f, hostile ? Rose : Gold);
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Orb(int frame)
    {
        var c = new Canvas(10, 10);
        c.Fill(4, 1 + frame, 2, 8 - frame * 2, Ice[4]); c.Fill(2 + frame, 4, 6 - frame * 2, 2, Ice[3]);
        c.Ball(5, 5, 2.5f, 2.5f, Ice);
        c.Outline(Ink, InkLit);
        return c;
    }

    public static Canvas Cable()
    {
        var c = new Canvas(16, 16);
        c.Fill(0, 0, 16, 16, Steel[0]);
        c.Fill(0, 0, 16, 11, Moss[1]);
        for (int y = 1; y < 10; y += 3) { c.Fill(0, y, 16, 2, Moss[2]); c.Fill(0, y, 16, 1, Moss[3]); }
        c.Fill(3, 0, 2, 11, Steel[3]); c.Fill(11, 0, 2, 11, Steel[2]);
        c.Fill(0, 11, 16, 1, Ink);
        return c;
    }

    public static Canvas Shock(int frame)
    {
        var c = Sprites.Floor(0);
        for (int i = 2; i < 14; i++)
        {
            int y = 8 + ((i + frame * 2) % 4 < 2 ? -2 : 1);
            c[i, y] = Gold[3]; c[i, y + 1] = Gold[1];
        }
        return c;
    }

    public static Canvas Crown()
    {
        var c = new Canvas(8, 6);
        c.Fill(1, 3, 6, 2, Gold[3]); c[1, 1] = Gold[3]; c[1, 2] = Gold[3]; c[3, 2] = Gold[4]; c[4, 2] = Gold[4]; c[6, 1] = Gold[3]; c[6, 2] = Gold[3];
        return c;
    }
}
