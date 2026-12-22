using SpriteGen;

namespace IconGen;

/// <summary>Signed distance to the edge of a shape: negative inside. Pixels, y down.</summary>
internal delegate float Form(float x, float y);

/// <summary>The shapes that icons are made of.</summary>
internal static class Forms
{
    private const float Degree = MathF.PI / 180;

    public static Form Ball(float cx, float cy, float r) => (x, y) => MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

    public static Form Oval(float cx, float cy, float rx, float ry) => (x, y) =>
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return (MathF.Sqrt(dx * dx + dy * dy) - 1) * MathF.Min(rx, ry);
    };

    /// <param name="hw">Half the width.</param>
    /// <param name="hh">Half the height.</param>
    public static Form Box(float cx, float cy, float hw, float hh, float round = 0, float turn = 0)
    {
        float c = MathF.Cos(turn * Degree), s = MathF.Sin(turn * Degree);
        return (x, y) =>
        {
            float dx = x - cx, dy = y - cy, u = MathF.Abs(dx * c + dy * s) - hw + round, v = MathF.Abs(dy * c - dx * s) - hh + round;
            return MathF.Sqrt(MathF.Max(u, 0) * MathF.Max(u, 0) + MathF.Max(v, 0) * MathF.Max(v, 0)) + MathF.Min(MathF.Max(u, v), 0) - round;
        };
    }

    /// <summary>A thick line with round ends.</summary>
    public static Form Line(float ax, float ay, float bx, float by, float r) => (x, y) => Segment(x, y, ax, ay, bx, by) - r;

    /// <summary>Thick lines from point to point: x, y, x, y...</summary>
    public static Form Path(float r, params float[] p) => (x, y) =>
    {
        float best = float.MaxValue;
        for (int i = 0; i + 3 < p.Length; i += 2) best = MathF.Min(best, Segment(x, y, p[i], p[i + 1], p[i + 2], p[i + 3]));
        return best - r;
    };

    public static Form Poly(params float[] p) => (x, y) =>
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
        {
            best = MathF.Min(best, Segment(x, y, p[j], p[j + 1], p[i], p[i + 1]));
            if (p[i + 1] > y != p[j + 1] > y && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i]) inside = !inside;
        }
        return inside ? -best : best;
    };

    /// <summary>Part of a ring, from one angle to a larger one: 0 is right, 90 is down.</summary>
    public static Form Arc(float cx, float cy, float r, float half, float from = 0, float to = 360) => (x, y) =>
    {
        float a = MathF.Atan2(y - cy, x - cx) / Degree;
        while (a < from) a += 360;
        if (a <= to) return MathF.Abs(MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) - half;
        float End(float t) => MathF.Sqrt(MathF.Pow(x - cx - r * MathF.Cos(t * Degree), 2) + MathF.Pow(y - cy - r * MathF.Sin(t * Degree), 2));
        return MathF.Min(End(from), End(to)) - half;
    };

    public static Form Star(float cx, float cy, float outer, float inner, int points, float turn = -90)
    {
        var p = new float[points * 4];
        for (int i = 0; i < points * 2; i++)
        {
            float a = (turn + i * 180f / points) * Degree, r = i % 2 == 0 ? outer : inner;
            (p[i * 2], p[i * 2 + 1]) = (cx + r * MathF.Cos(a), cy + r * MathF.Sin(a));
        }
        return Poly(p);
    }

    public static Form Gear(float cx, float cy, float r, int teeth, float tooth = 2)
    {
        Form[] all = [Ball(cx, cy, r), .. Enumerable.Range(0, teeth).Select(i =>
        {
            float a = i * 360f / teeth;
            return Box(cx + r * MathF.Cos(a * Degree), cy + r * MathF.Sin(a * Degree), tooth, tooth * 0.8f, 0.3f, a);
        })];
        return Join(all);
    }

    public static Form Heart(float cx, float cy, float s) => Join(Ball(cx - s * 0.48f, cy - s * 0.3f, s * 0.56f), Ball(cx + s * 0.48f, cy - s * 0.3f, s * 0.56f),
        Poly(cx - s * 0.98f, cy - s * 0.05f, cx, cy - s * 0.45f, cx + s * 0.98f, cy - s * 0.05f, cx, cy + s));

    public static Form Drop(float cx, float cy, float s) => Join(Ball(cx, cy + s * 0.3f, s * 0.7f), Poly(cx, cy - s, cx + s * 0.62f, cy, cx - s * 0.62f, cy));

    public static Form Flame(float cx, float cy, float s) => Join(Ball(cx, cy + s * 0.35f, s * 0.64f),
        Poly(cx + s * 0.1f, cy - s, cx + s * 0.62f, cy + s * 0.1f, cx + s * 0.5f, cy + s * 0.6f, cx - s * 0.6f, cy + s * 0.5f, cx - s * 0.62f, cy - s * 0.3f, cx - s * 0.2f, cy));

    public static Form Bolt(float cx, float cy, float s) => Poly(cx + s * 0.35f, cy - s, cx - s * 0.6f, cy + s * 0.12f, cx - s * 0.05f, cy + s * 0.12f, cx - s * 0.35f, cy + s,
        cx + s * 0.6f, cy - s * 0.2f, cx + s * 0.05f, cy - s * 0.2f);

    public static Form Shield(float cx, float cy, float s) => Poly(cx, cy - s, cx + s * 0.85f, cy - s * 0.7f, cx + s * 0.8f, cy + s * 0.15f, cx + s * 0.45f, cy + s * 0.65f, cx, cy + s,
        cx - s * 0.45f, cy + s * 0.65f, cx - s * 0.8f, cy + s * 0.15f, cx - s * 0.85f, cy - s * 0.7f);

    /// <summary>An arrow head on a shaft. Turn 0 points up.</summary>
    public static Form Arrow(float cx, float cy, float s, float turn = 0) => Turned(cx, cy, turn, Poly(cx, cy - s, cx + s, cy + s * 0.1f, cx + s * 0.4f, cy + s * 0.1f, cx + s * 0.4f, cy + s,
        cx - s * 0.4f, cy + s, cx - s * 0.4f, cy + s * 0.1f, cx - s, cy + s * 0.1f));

    public static Form Plus(float cx, float cy, float s, float half) => Join(Box(cx, cy, s, half), Box(cx, cy, half, s));

    public static Form Turned(float cx, float cy, float degrees, Form form)
    {
        float c = MathF.Cos(degrees * Degree), s = MathF.Sin(degrees * Degree);
        return (x, y) => form(cx + (x - cx) * c + (y - cy) * s, cy + (y - cy) * c - (x - cx) * s);
    }

    public static Form Join(params Form[] forms) => (x, y) => forms.Min(f => f(x, y));
    public static Form Cut(Form form, Form hole) => (x, y) => MathF.Max(form(x, y), -hole(x, y));
    public static Form Both(Form a, Form b) => (x, y) => MathF.Max(a(x, y), b(x, y));
    /// <summary>The form and its mirror image.</summary>
    public static Form Mirror(Form form) => (x, y) => MathF.Min(form(x, y), form(Art.Size - x, y));

    private static float Segment(float x, float y, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, t = dx * dx + dy * dy;
        t = t == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / t, 0, 1);
        return MathF.Sqrt(MathF.Pow(x - ax - dx * t, 2) + MathF.Pow(y - ay - dy * t, 2));
    }
}

/// <summary>
/// One icon in the manner of 16-bit consoles: few tones per material, light from the top left, a dark line around each part.
/// </summary>
internal sealed class Art
{
    public const int Size = 24;
    public Canvas Canvas { get; } = new(Size, Size);

    // Dark line first, then shadow to light, with the hue moving from cold to warm.
    public static readonly uint[]
        Red = [0x3A0A28FF, 0x7C1430FF, 0xB82038FF, 0xE84040FF, 0xFF7858FF, 0xFFC09CFF],
        Fire = [0x481010FF, 0xA82818FF, 0xE05018FF, 0xFF8820FF, 0xFFC038FF, 0xFFF090FF],
        Gold = [0x40200CFF, 0x8C4C10FF, 0xC88018FF, 0xF0B428FF, 0xFFE058FF, 0xFFF8B8FF],
        Green = [0x0C2C28FF, 0x146038FF, 0x209040FF, 0x48C048FF, 0x90E858FF, 0xDCFFA0FF],
        Teal = [0x08283CFF, 0x105868FF, 0x189090FF, 0x30C8B0FF, 0x78F0CCFF, 0xD8FFF0FF],
        Blue = [0x101440FF, 0x203888FF, 0x2868C8FF, 0x40A0F0FF, 0x80D0FFFF, 0xD8F4FFFF],
        Ice = [0x183060FF, 0x3878B8FF, 0x60B0E0FF, 0x98DCF8FF, 0xC8F4FFFF, 0xFFFFFFFF],
        Purple = [0x200C44FF, 0x482080FF, 0x7038B8FF, 0xA058E8FF, 0xC890FFFF, 0xF0D8FFFF],
        Pink = [0x400C40FF, 0x881868FF, 0xD02888FF, 0xFF58A8FF, 0xFF98C8FF, 0xFFE0F0FF],
        Steel = [0x181830FF, 0x384060FF, 0x606C90FF, 0x94A4C0FF, 0xC8D4E4FF, 0xFFFFFFFF],
        Dark = [0x080818FF, 0x181830FF, 0x282C4CFF, 0x40486CFF, 0x606C90FF, 0x90A0BCFF],
        Wood = [0x28100CFF, 0x582C18FF, 0x844824FF, 0xB06C34FF, 0xD89850FF, 0xF8CC88FF],
        Paper = [0x40241CFF, 0x9C7048FF, 0xCCA470FF, 0xECD0A0FF, 0xFCECCCFF, 0xFFFFFFFF],
        Bone = [0x282030FF, 0x786C80FF, 0xB0A4A8FF, 0xDCD4CCFF, 0xF8F4E8FF, 0xFFFFFFFF],
        Bronze = [0x2C1420FF, 0x6C3428FF, 0xA05C30FF, 0xD08C48FF, 0xF0BC70FF, 0xFFE8B0FF],
        Night = [0x080414FF, 0x0C0820FF, 0x140C30FF, 0x1C1040FF, 0x2C1858FF, 0x402078FF];

    /// <summary>A part with its dark line around it.</summary>
    /// <param name="bevel">How many pixels the light takes to roll over the edge; more is rounder.</param>
    public Art Part(uint[] ramp, Form form, float bevel = 3.5f)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (form(x + 0.5f, y + 0.5f) is >= 0 and < 0.95f) Canvas[x, y] = ramp[0];
        return Glow(ramp, form, bevel);
    }

    /// <summary>A part without a line: light, marks and details.</summary>
    public Art Glow(uint[] ramp, Form form, float bevel = 3.5f)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x + 0.5f, v = y + 0.5f, d = form(u, v);
                if (d >= 0) continue;
                float gx = form(u + 0.3f, v) - form(u - 0.3f, v), gy = form(u, v + 0.3f) - form(u, v - 0.3f), length = MathF.Max(0.001f, MathF.Sqrt(gx * gx + gy * gy));
                float roll = Math.Clamp(1 + d / bevel, 0, 1);
                float light = 0.56f - (gx * 0.55f + gy * 0.83f) / length * roll * 0.5f;
                Canvas[x, y] = ramp[1 + Math.Clamp((int)(light * 5), 0, 4)];
            }
        return this;
    }

    /// <summary>A part in one flat tone.</summary>
    public Art Flat(uint color, Form form)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (form(x + 0.5f, y + 0.5f) < 0) Canvas[x, y] = color;
        return this;
    }

    /// <summary>Single pixels: x, y, x, y...</summary>
    public Art Dots(uint color, params int[] at)
    {
        for (int i = 0; i < at.Length; i += 2) Canvas[at[i], at[i + 1]] = color;
        return this;
    }

    /// <summary>Another picture under what comes next.</summary>
    public Art Over(Canvas under) { Canvas.Blit(under, 0, 0); return this; }
}
