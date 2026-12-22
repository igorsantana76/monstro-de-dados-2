using SpriteGen;

namespace ModelGen;

/// <summary>Colour ramps, dark to light, shifting hue as they go.</summary>
internal static class Ramps
{
    public static readonly Dictionary<string, uint[]> All = new()
    {
        ["plum"] = [0x3A1F5CFF, 0x56307CFF, 0x7646A0FF, 0x9A64BEFF, 0xC48EDCFF],
        ["fire"] = [0x9C2438FF, 0xD84030FF, 0xF87830FF, 0xFFB840FF, 0xFFF098FF],
        ["gold"] = [0x8A541CFF, 0xC08020FF, 0xEDAE2CFF, 0xFFD850FF, 0xFFF8B0FF],
        ["teal"] = [0x10384CFF, 0x1A6478FF, 0x24989CFF, 0x44C8BCFF, 0x9CF2DCFF],
        ["ice"] = [0x283C78FF, 0x3868B0FF, 0x58A0D8FF, 0x90D4F0FF, 0xE4FCFFFF],
        ["snow"] = [0x707CB0FF, 0xA0ACD4FF, 0xC8D6ECFF, 0xE6F2FCFF, 0xFFFFFFFF],
        ["rot"] = [0x34401CFF, 0x546024FF, 0x7C8C2CFF, 0xA8B83CFF, 0xD4E070FF],
        ["rose"] = [0x6A1C40FF, 0x9C2858FF, 0xCC3E70FF, 0xF06C90FF, 0xFFACB8FF],
        ["steel"] = [0x262C40FF, 0x3C465EFF, 0x5A6880FF, 0x8492A8FF, 0xB8C4D4FF],
        ["moss"] = [0x14382CFF, 0x20583AFF, 0x327E44FF, 0x52A854FF, 0x90D474FF],
        ["night"] = [0x0C1026FF, 0x141A3AFF, 0x1E284EFF, 0x2C3C68FF, 0x40588CFF],
        ["board"] = [0x10283CFF, 0x163650FF, 0x1E4660FF, 0x2A5C72FF, 0x3E8088FF],
        ["peach"] = [0x9A5A4AFF, 0xC47E60FF, 0xE6A67EFF, 0xF8C8A0FF, 0xFFE4C4FF],
        ["dune"] = [0x6C4428FF, 0x946236FF, 0xB88448FF, 0xD8A862FF, 0xF4D08CFF],
        ["ruin"] = [0x4C3430FF, 0x6C4C40FF, 0x906C54FF, 0xB4906CFF, 0xD8B88CFF],
        ["frost"] = [0x26304EFF, 0x364464FF, 0x4A5C7EFF, 0x6C829EFF, 0xA0BCD0FF],
    };
}

/// <summary>The pixel-art texture sheet: tiling materials by pattern and ramp, plus hand-placed faces.</summary>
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
        Regions[name] = [_x + 1, _y + 1, art.Width, art.Height];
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

    public void Save(string path) => _canvas.SavePng(path);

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

    private static readonly int[] Bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>Picks a tone from the ramp, dithering between neighbours.</summary>
    private static uint Tone(uint[] ramp, float level, int x, int y)
    {
        float v = Math.Clamp(level, 0, 0.999f) * (ramp.Length - 1);
        int i = (int)v;
        return ramp[v - i > (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16 ? i + 1 : i];
    }

    public static Canvas Pattern(string kind, uint[] r, int w, int h)
    {
        var c = new Canvas(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = Noise(x / 6f, y / 6f, 8, 1), fine = Hash(x, y, 7);
                float level = 0.62f;
                switch (kind)
                {
                    case "skin": level = 0.56f + n * 0.22f + (fine > 0.96f ? 0.16f : 0); break;
                    case "fur": level = 0.5f + n * 0.2f + (Hash(x, y / 3, 3) > 0.72f ? 0.2f : 0); break;
                    case "scale":
                    {
                        int row = y / 4, sx = (x + row % 2 * 3) % 6, sy = y % 4;
                        level = sy == 3 || (sx == 0 && sy > 0) ? 0.3f : sy == 0 && sx is > 1 and < 5 ? 0.86f : 0.6f;
                        break;
                    }
                    case "plate":
                    {
                        int px = x % 16, py = y % 12;
                        level = px == 0 || py == 0 ? 0.86f : px == 15 || py == 11 ? 0.2f : 0.55f + n * 0.08f;
                        if ((px is 2 or 13) && py is 2 or 9 && px is 2 or 13) level = 0.95f;
                        break;
                    }
                    case "vent": level = y % 4 == 0 ? 0.08f : y % 4 == 1 ? 0.8f : 0.52f; break;
                    case "cable":
                    {
                        int s = y % 6;
                        level = s switch { 0 => 0.2f, 1 => 0.7f, 2 => 0.95f, 3 => 0.68f, 4 => 0.48f, _ => 0.3f };
                        if (x % 16 is 0 or 1) level -= 0.3f;
                        break;
                    }
                    case "rope":
                        level = ((x + y) % 6) switch { 0 => 0.2f, 1 => 0.45f, 2 => 0.75f, 3 => 0.9f, 4 => 0.65f, _ => 0.4f };
                        break;
                    case "crystal":
                    {
                        int d = (x * 2 + y) % 22, e = (x - y * 2 + 96) % 26;
                        level = d < 2 ? 1 : d < 9 ? 0.78f : 0.5f;
                        if (e < 5) level += 0.16f;
                        break;
                    }
                    case "cloth": level = 0.5f + n * 0.16f + ((x + y) % 2 == 0 ? 0.06f : -0.04f) + (x % 8 == 0 ? -0.18f : 0); break;
                    case "stone":
                    {
                        int row = y / 10, sx = (x + row % 2 * 12) % 24, sy = y % 10;
                        level = sx == 0 || sy == 9 ? 0.12f : sy == 0 ? 0.88f : 0.46f + Noise(x / 4f, y / 4f, 12, 5) * 0.3f;
                        if (fine > 0.97f) level = 0.2f;
                        break;
                    }
                    case "goo": level = 0.45f + Noise(x / 8f, y / 8f, 6, 9) * 0.5f; break;
                    case "stripe": level = x % 12 < 6 ? 0.8f : 0.25f; break;
                    case "glow": level = 0.62f + n * 0.42f; break;
                    case "lava": level = Noise(x / 5f, y / 5f, 48, 4) is > 0.44f and < 0.58f ? 1.5f : 0.35f + n * 0.2f; break;
                }
                bool lit = kind == "glow";
                uint tone = Tone(r, level, x, y);
                if (kind == "lava" && level > 1) { tone = Tone(Ramps.All["fire"], 0.85f, x, y); lit = true; }
                c[x, y] = lit ? Glow(tone) : tone;
            }
        return c;
    }

    // ---- Faces -------------------------------------------------------------------------------------------------

    /// <summary>A canvas covered with a material, ready for eyes and details.</summary>
    public static Canvas On(string material, int w, int h)
    {
        string[] parts = material.Split(':');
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
