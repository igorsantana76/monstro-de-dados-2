using SpriteGen;

namespace ModelGen;

/// <summary>Colour ramps, dark to light, shifting hue as they go.</summary>
internal static class Ramps
{
    /// <summary>While set, these ramps take the place of others: the same body in other colours.</summary>
    public static Dictionary<string, string>? Dye;

    /// <summary>Tells the pictures (faces) painted with a dye from the others.</summary>
    public static string Tag = "young";

    public static string Dyed(string ramp) => Dye?.GetValueOrDefault(ramp) ?? ramp;

    /// <summary>A material ("pattern:ramp") in the colours of now.</summary>
    public static string Cloth(string material) => material.Split(':') is [var pattern, var ramp] ? pattern + ":" + Dyed(ramp) : material;

    public static readonly Dictionary<string, uint[]> All = new()
    {
        ["plum"] = [0x3A1F5CFF, 0x56307CFF, 0x7646A0FF, 0x9A64BEFF, 0xC48EDCFF],
        ["fire"] = [0x9C2438FF, 0xD84030FF, 0xF87830FF, 0xFFB840FF, 0xFFF098FF],
        ["blood"] = [0x4C0C1EFF, 0x7E1424FF, 0xB4202CFF, 0xE03C38FF, 0xFF8468FF],
        ["ember"] = [0x8C1020FF, 0xC81C28FF, 0xF03430FF, 0xFF6448FF, 0xFFC09CFF],
        ["gold"] = [0x8A541CFF, 0xC08020FF, 0xEDAE2CFF, 0xFFD850FF, 0xFFF8B0FF],
        ["teal"] = [0x10384CFF, 0x1A6478FF, 0x24989CFF, 0x44C8BCFF, 0x9CF2DCFF],
        ["ice"] = [0x283C78FF, 0x3868B0FF, 0x58A0D8FF, 0x90D4F0FF, 0xE4FCFFFF],
        ["snow"] = [0x707CB0FF, 0xA0ACD4FF, 0xC8D6ECFF, 0xE6F2FCFF, 0xFFFFFFFF],
        ["rot"] = [0x34401CFF, 0x546024FF, 0x7C8C2CFF, 0xA8B83CFF, 0xD4E070FF],
        ["rose"] = [0x6A1C40FF, 0x9C2858FF, 0xCC3E70FF, 0xF06C90FF, 0xFFACB8FF],
        ["steel"] = [0x262C40FF, 0x3C465EFF, 0x5A6880FF, 0x8492A8FF, 0xB8C4D4FF],
        ["bone"] = [0x8C6C64FF, 0xB49684FF, 0xD8C2A4FF, 0xF0E2C4FF, 0xFFFAE8FF],
        ["moss"] = [0x14382CFF, 0x20583AFF, 0x327E44FF, 0x52A854FF, 0x90D474FF],
        ["night"] = [0x0E1430FF, 0x1C2650FF, 0x2A3A70FF, 0x3E5492FF, 0x5C78B4FF],
        ["board"] = [0x10283CFF, 0x163650FF, 0x1E4660FF, 0x2A5C72FF, 0x3E8088FF],
        ["peach"] = [0x9A5A4AFF, 0xC47E60FF, 0xE6A67EFF, 0xF8C8A0FF, 0xFFE4C4FF],
        ["dune"] = [0x6C4428FF, 0x946236FF, 0xB88448FF, 0xD8A862FF, 0xF4D08CFF],
        ["ruin"] = [0x4C3430FF, 0x6C4C40FF, 0x906C54FF, 0xB4906CFF, 0xD8B88CFF],
        ["meadow"] = [0x4E7440FF, 0x6B9148FF, 0x8DB054FF, 0xB2CB69FF, 0xDCE596FF],
        ["leaf"] = [0x2E6248FF, 0x43844CFF, 0x66A552FF, 0x94C260FF, 0xC8E07EFF],
        ["autumn"] = [0xB0482CFF, 0xDC6C30FF, 0xF4943CFF, 0xFFBC54FF, 0xFFE088FF],
        ["blossom"] = [0xB05088FF, 0xD878A8FF, 0xF4A0C4FF, 0xFFC4DCFF, 0xFFE8F0FF],
        ["bark"] = [0x54382CFF, 0x74503AFF, 0x966C4AFF, 0xB88C60FF, 0xD8B484FF],
        ["granite"] = [0x646E78FF, 0x828E94FF, 0xA0ACACFF, 0xBEC8C2FF, 0xDEE4D8FF],
        ["earth"] = [0x8A6040FF, 0xA87C50FF, 0xC49A66FF, 0xDAB680FF, 0xEED2A0FF],
        ["water"] = [0x2A78B4FF, 0x3C98CCFF, 0x58B8DEFF, 0x88D6ECFF, 0xD0F6FAFF],
        ["marble"] = [0xA494B4FF, 0xC4B4C8FF, 0xDECED6FF, 0xF2E6E4FF, 0xFFFAF4FF],
        ["sandstone"] = [0x9C7C68FF, 0xBC9A7CFF, 0xD8B894FF, 0xECD2ACFF, 0xFCEACCFF],
        ["ivy"] = [0x1C5C54FF, 0x28786AFF, 0x389A74FF, 0x5CBC82FF, 0x98DEA0FF],
        ["neon"] = [0xB020A0FF, 0xD834B8FF, 0xF858C8FF, 0xFF8CDCFF, 0xFFD0F4FF],
        ["cyan"] = [0x1488C0FF, 0x1CB0DCFF, 0x34D8F0FF, 0x80F0F8FF, 0xD8FFFFFF],
        ["amber"] = [0xD86820FF, 0xF48C28FF, 0xFFB040FF, 0xFFD070FF, 0xFFF0B8FF],
        ["royal"] = [0x44289CFF, 0x5C38BCFF, 0x7C50DCFF, 0xA078F4FF, 0xCCB0FFFF],
        ["bronze"] = [0x7C4C2CFF, 0xA06834FF, 0xC48A40FF, 0xE4B054FF, 0xFCDC90FF],
        ["hull"] = [0x6C7490FF, 0x8A94ACFF, 0xA8B2C4FF, 0xC6CEDAFF, 0xE8EEF4FF],
        ["carbon"] = [0x343850FF, 0x464C68FF, 0x5C6480FF, 0x7A84A0FF, 0xA4AEC4FF],
        ["rust"] = [0x7C3428FF, 0xA04C30FF, 0xC06A3CFF, 0xDC9050FF, 0xF4BC7CFF],
        ["ink"] = [0x0C0A18FF, 0x181428FF, 0x241E3CFF, 0x342C52FF, 0x5A5080FF],
        ["tan"] = [0x7A3E20FF, 0xA85C2CFF, 0xD08440FF, 0xECAC5CFF, 0xFFD898FF],
        ["scarlet"] = [0x6E0C24FF, 0xA81830FF, 0xE02C38FF, 0xFF5048FF, 0xFFA088FF],
        ["cobalt"] = [0x14246CFF, 0x1C409CFF, 0x2A64D0FF, 0x4A8CF4FF, 0x9CCCFFFF],
        ["lilac"] = [0x5C4C94FF, 0x8470C0FF, 0xAC98E4FF, 0xCCBCF8FF, 0xF0E8FFFF],
        ["coral"] = [0x9C3014FF, 0xCC4C1CFF, 0xF47428FF, 0xFF9C48FF, 0xFFD49CFF],
        ["oni"] = [0x5C0C1CFF, 0x901824FF, 0xC42C2CFF, 0xE8503CFF, 0xFF9870FF],
        ["frost"] = [0x26304EFF, 0x364464FF, 0x4A5C7EFF, 0x6C829EFF, 0xA0BCD0FF],
    };
}

/// <summary>The texture sheet: flat tiling materials by pattern and ramp, plus hand-placed faces.</summary>
internal sealed class Sheet
{
    public const int Side = 1024, Tile = 48;
    public const uint Ink = 0x1A1030FF, White = 0xFFFCF0FF;
    private readonly Canvas _canvas = new(Side, Side);
    private int _x, _y, _shelf;
    public SortedDictionary<string, int[]> Regions { get; } = new(StringComparer.Ordinal);

    /// <summary>Glowing pixels carry half alpha; the shader reads it as "lit from inside".</summary>
    public static uint Glow(uint color) => color & 0xFFFFFF00 | 0x80;

    public string Add(string name, Canvas art)
    {
        if (Regions.ContainsKey(name)) return name;
        // One texel of repeated border, so neighbours never bleed in.
        int w = art.Width + 2, h = art.Height + 2;
        if (_x + w > Side) { _x = 0; _y += _shelf; _shelf = 0; }
        if (_y + h > Side) throw new InvalidOperationException($"{name} does not fit the sheet");
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                _canvas[_x + x, _y + y] = art[Math.Clamp(x - 1, 0, art.Width - 1), Math.Clamp(y - 1, 0, art.Height - 1)];
        Regions[name] = [(_x + 1) * Finer, (_y + 1) * Finer, art.Width * Finer, art.Height * Finer];
        _x += w;
        _shelf = Math.Max(_shelf, h);
        return name;
    }

    /// <summary>A material by name, "pattern:ramp", painted on first use.</summary>
    public string Material(string name)
    {
        if (Regions.ContainsKey(name)) return name;
        string[] parts = name.Split(':');
        return Add(name, Pattern(parts[0], Ramps.All[parts[1]], Tile, Tile));
    }

    public void Save(string path) => Smooth(_canvas).SavePng(path);

    /// <summary>Every texel becomes this many, so that stairs turn into curves. <see cref="Regions"/> count the finer ones.</summary>
    public const int Finer = 2;

    private static float Hash(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + seed * 974711);
        h = (h ^ h >> 13) * 1274126177;
        return ((h ^ h >> 16) & 0xFFFF) / 65535f;
    }

    /// <summary>Smooth noise that repeats every <paramref name="period"/> cells.</summary>
    private static float Noise(float x, float y, int period, int seed)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        float H(int a, int b) => Hash((a % period + period) % period, (b % period + period) % period, seed);
        float top = H(ix, iy) + (H(ix + 1, iy) - H(ix, iy)) * fx, low = H(ix, iy + 1) + (H(ix + 1, iy + 1) - H(ix, iy + 1)) * fx;
        return top + (low - top) * fy;
    }

    private static uint Mix(uint a, uint b, float t)
    {
        uint o = 0xFF;
        for (int s = 8; s < 32; s += 8) o |= (uint)((a >> s & 255) * (1 - t) + (b >> s & 255) * t) << s;
        return o;
    }

    /// <summary>Flat colour with a few bold marks: the light bands do the rest.</summary>
    public static Canvas Pattern(string kind, uint[] r, int w, int h)
    {
        var c = new Canvas(w, h);
        uint flat = Mix(r[2], r[3], 0.45f), dark = Mix(r[1], r[2], 0.45f), light = Mix(r[3], r[4], 0.35f), deep = r[0];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float n = Noise(x / 6f, y / 6f, 8, 1), slow = Noise(x / 12f, y / 12f, 4, 61);
            uint tone = flat;
            switch (kind)
            {
                case "fur": tone = Noise(x / 2f, y / 6f, 24, 3) > 0.8f ? dark : flat; break;
                case "scale": { int row = y / 6, sx = (x + row % 2 * 5) % 10, sy = y % 6; tone = Hash((x + row % 2 * 5) / 10 % 5, row, 8) > 0.62f && (sy == 4 && sx is > 2 and < 7 || sy == 3 && sx is 2 or 7 && sy == 3) ? dark : flat; break; }
                case "plate": tone = x % 24 == 0 || y % 16 == 0 ? dark : flat; break;
                case "vent": tone = y % 6 < 2 ? deep : flat; break;
                case "cable": tone = y % 6 == 0 ? deep : y % 6 < 3 ? light : flat; break;
                case "rope": tone = (x + y) % 8 < 2 ? dark : flat; break;
                case "crystal": tone = (x * 2 + y) % 44 < 16 ? light : flat; break;
                case "stone": { int row = y / 12, sx = (x + row % 2 * 12) % 24; tone = sx == 0 || y % 12 == 11 ? dark : flat; break; }
                case "rock": tone = slow > 0.66f ? light : slow < 0.3f ? dark : flat; break;
                case "leaf":
                {
                    const int cell = 12, cells = 4;
                    float best = 9, lift = 0;
                    for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    {
                        int cx = x / cell + i, cy = y / cell + j, hx = (cx + cells) % cells, hy = (cy + cells) % cells;
                        float dx = (x - (cx + 0.25f + Hash(hx, hy, 31) * 0.5f) * cell) / cell, dy = (y - (cy + 0.25f + Hash(hx, hy, 32) * 0.5f) * cell) / cell, d = dx * dx + dy * dy;
                        if (d < best) (best, lift) = (d, -dy);
                    }
                    tone = lift > 0.16f ? light : lift < -0.38f ? dark : flat;
                    break;
                }
                case "grass": tone = Hash(x, y / 3, 41) > 0.985f ? light : flat; break;
                case "marble": tone = MathF.Abs(MathF.Sin((x + y * 0.6f) * MathF.Tau / 48 + n * 4)) < 0.05f ? dark : light; break;
                case "flute": tone = x % 6 < 2 ? dark : light; break;
                case "goo": tone = slow > 0.6f ? light : flat; break;
                case "stripe": tone = y % 9 < 2 ? dark : flat; break;
                case "glow": tone = Glow(r[3]); break;
                case "lava": tone = Noise(x / 5f, y / 5f, 48, 4) is > 0.44f and < 0.58f ? Glow(Ramps.All["fire"][3]) : dark; break;
            }
            c[x, y] = tone;
        }
        return c;
    }

    /// <summary>Doubles the sheet and rounds its stairs into curves (Scale2x).</summary>
    public static Canvas Smooth(Canvas a)
    {
        var o = new Canvas(a.Width * 2, a.Height * 2);
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++)
        {
            uint p = a[x, y], up = a[x, y - 1], down = a[x, y + 1], left = a[x - 1, y], right = a[x + 1, y];
            uint e0 = p, e1 = p, e2 = p, e3 = p;
            if (up != down && left != right) { if (left == up) e0 = left; if (up == right) e1 = right; if (left == down) e2 = left; if (down == right) e3 = right; }
            o[x * 2, y * 2] = e0; o[x * 2 + 1, y * 2] = e1; o[x * 2, y * 2 + 1] = e2; o[x * 2 + 1, y * 2 + 1] = e3;
        }
        return o;
    }

    // ---- Faces -------------------------------------------------------------------------------------------------

    /// <summary>A canvas covered with a material, ready for eyes and details.</summary>
    public static Canvas On(string material, int w, int h)
    {
        string[] parts = Ramps.Cloth(material).Split(':');
        Canvas tile = Pattern(parts[0], Ramps.All[parts[1]], Math.Max(w, Tile), Math.Max(h, Tile));
        var c = new Canvas(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[x, y] = tile[x, y];
        return c;
    }

    /// <summary>Friendly eyes for the player's monsters: tall, dark, with a highlight and a coloured iris.</summary>
    public static Canvas CuteFace(string skin, int w, int h, uint[] iris, int mood, bool mouth = true, uint blush = 0xF08090FF)
    {
        Canvas c = On(skin, w, h);
        int gap = w / 4 + 1, top = h * 34 / 100, ew = Math.Max(3, w / 6), eh = Math.Max(5, h * 34 / 100);
        foreach (int side in new[] { -1, 1 })
        {
            int x = w / 2 + side * gap - ew / 2 - (side < 0 ? 0 : (w + 1) % 2);
            c.Fill(x, top, ew, eh, Ink);
            c[x, top] = c[x, top]; // corners stay soft
            c.Fill(x, top + eh - 2, ew, 1, iris[2]);
            c.Fill(x + (ew > 3 ? 1 : 0), top + eh - 1, ew - (ew > 3 ? 2 : 0), 1, iris[3]);
            c.Fill(x, top + 1, Math.Max(1, ew - 2), 2, White);
            c[x + ew - 1, top + eh - 3] = iris[4];
            if (mood > 0) // sterner brows for the evolved forms
                for (int i = 0; i < ew + 2; i++) c.Fill(side < 0 ? x + i - 1 : x + ew - i, top - 3 + i * mood / 2, 1, 2, Ink);
            c.Fill(x + (side < 0 ? -2 : ew), top + eh, 2, 1, blush);
            c.Fill(x + (side < 0 ? -1 : ew - 1), top + eh + 1, 2, 1, blush);
        }
        if (mouth)
        {
            int m = w / 2;
            c.Fill(m - 2, top + eh + 2, 1, 1, Ink); c.Fill(m - 1, top + eh + 3, 3, 1, Ink); c.Fill(m + 2, top + eh + 2, 1, 1, Ink);
        }
        return c;
    }

    /// <summary>The player's monsters: narrow eyes under a heavy brow, sterner as they evolve.</summary>
    public static Canvas HeroFace(string skin, int w, int h, uint[] iris, int mood, bool mouth = true, uint mark = 0)
    {
        Canvas c = On(skin, w, h);
        int ew = Math.Max(3, w * 27 / 100), gap = Math.Max(w / 4, ew / 2 + 1), top = h * 40 / 100;
        foreach (int side in new[] { -1, 1 })
        {
            int inner = w / 2 + side * (gap - ew / 2) - (side < 0 ? 1 : 0);
            for (int i = 0; i < ew; i++)
            {
                int x = inner + side * i, lid = top - i * (2 + mood) / 4; // the brow falls towards the nose
                c.Fill(x, lid - 1, 1, 2, Ink);
                c.Fill(x, lid + 1, 1, top + 3 - lid, i is 1 or 2 ? iris[3] : White);
                if (i is 1 or 2) c[x, top + 1] = Ink;
                c[x, top + 3] = Ink;
            }
            if (mark != 0) for (int i = 0; i < 3; i++) c[inner + side * (ew - 1 - i / 2), top + 4 + i] = mark; // war paint
        }
        if (mouth) c.Fill(w / 2 - 2, top + 6, w % 2 == 0 ? 4 : 5, 1, Ink);
        return c;
    }

    /// <summary>Slanted glowing eyes for corrupted creatures.</summary>
    public static Canvas AngryFace(string skin, int w, int h, uint[] glow, int teeth = 0, int size = 3)
    {
        Canvas c = On(skin, w, h);
        int gap = w / 4, top = h * 36 / 100;
        foreach (int side in new[] { -1, 1 })
            for (int i = -1; i <= size; i++)
                for (int j = -1; j <= size; j++)
                {
                    // Taller at the outer corner, cut off towards the nose.
                    int x = w / 2 + side * (gap - size / 2 + i) - (side > 0 ? (w + 1) % 2 : 0);
                    int cut = size - 1 - i;
                    bool rim = i < 0 || j < 0 || i == size || j == size;
                    if (j < cut * size / (size + 1) - 1) continue;
                    if (rim || j < cut * size / (size + 1)) { c[x, top + j] = Ink; continue; }
                    c[x, top + j] = Glow(j == size - 1 ? glow[3] : glow[4]);
                }
        if (teeth > 0)
        {
            int y = top + size + 3, half = w * teeth / 10;
            c.Fill(w / 2 - half, y, half * 2, 3, Ink);
            for (int x = w / 2 - half + 1; x < w / 2 + half - 1; x += 3) { c.Fill(x, y, 2, 1, White); c.Fill(x + 1, y + 2, 1, 1, White); }
        }
        return c;
    }

    /// <summary>One great eye.</summary>
    public static Canvas GreatEye(string skin, int w, int h, uint[] iris, bool slit, float size = 0.4f, bool mouth = false)
    {
        Canvas c = On(skin, w, h);
        float r = MathF.Min(w, h) * size, cx = w / 2f, cy = h * (mouth ? 0.42f : 0.5f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d = MathF.Sqrt(dx * dx + dy * dy);
                if (d > r + 1.5f) continue;
                if (d > r) c[x, y] = Ink;
                else if (d > r * 0.72f) c[x, y] = d > r * 0.9f && dy > 0 ? 0xD8C8D8FF : White;
                else if (slit ? MathF.Abs(dx) < r * 0.16f && MathF.Abs(dy) < r * 0.6f : d < r * 0.3f) c[x, y] = Ink;
                else c[x, y] = Glow(iris[Math.Clamp((int)(4.4f - d / r * 3.6f + (dy < 0 ? -0.4f : 0.5f)), 0, 4)]);
            }
        c.Fill((int)(cx - r * 0.5f), (int)(cy - r * 0.55f), Math.Max(2, (int)(r / 4)), Math.Max(2, (int)(r / 4)), White);
        if (mouth)
        {
            int y = (int)(cy + r + 4), half = (int)(w * 0.3f);
            c.Fill((int)cx - half, y, half * 2, 6, Ink);
            for (int x = (int)cx - half + 1; x < cx + half - 3; x += 5)
            {
                c.Fill(x, y, 4, 1, White); c.Fill(x + 1, y + 1, 2, 1, White);
                c.Fill(x + 3, y + 5, 3, 1, White); c.Fill(x + 4, y + 4, 1, 1, White);
            }
        }
        return c;
    }
}
