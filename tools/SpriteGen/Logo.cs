using System.Numerics;

namespace SpriteGen;

/// <summary>
/// The name of the game as cut metal: letters of our own drawn as polygons, bevelled, thick and inked. The picture holds no colours
/// but what the shader of the start screen needs to light them. On the face: red and green, the way the surface leans; blue, 255.
/// On the thickness: red, how lit it is; blue, 0. Alpha is the whole shape with its ink.
/// </summary>
internal static class Logo
{
    public const int Width = 2048, Height = 1024; // powers of two, so the web may shrink it smoothly
    private const float Bevel = 6.5f, Ink = 4.5f, Lean = 0.15f, Flare = 0.2f;
    private const int Layers = 14;
    private static readonly Vector2 Thick = new(-7, 17);

    // Each letter 100 tall, with y down: its width, its outline, then its holes.
    private static readonly Dictionary<char, (float Width, string[] Paths)> Letters = new()
    {
        // The outer strokes of the M grow into horns.
        ['M'] = (86, ["0,100 0,6 -13,-30 23,2 43,42 63,2 99,-30 86,6 86,100 65,100 65,50 43,88 21,50 21,100"]),
        ['O'] = (62, ["14,0 48,0 62,14 62,86 48,100 14,100 0,86 0,14", "24,21 21,24 21,76 24,79 38,79 41,76 41,24 38,21"]),
        ['N'] = (66, ["0,0 20,0 46,54 46,0 66,0 66,100 47,100 20,46 20,100 0,100"]),
        ['S'] = (58, ["12,0 58,0 52,21 21,21 21,38 46,38 58,50 58,88 46,100 0,100 6,79 37,79 37,60 12,60 0,48 0,12"]),
        ['T'] = (60, ["0,0 60,0 55,21 41,21 41,96 20,106 20,21 5,21"]),
        ['R'] = (63, ["0,0 48,0 60,12 60,47 51,57 67,100 44,100 31,62 21,62 21,100 0,100", "21,20 21,43 36,43 39,40 39,23 36,20"]),
        ['D'] = (62, ["0,0 44,0 62,18 62,82 44,100 0,100", "21,21 21,79 36,79 41,74 41,26 36,21"]),
        ['E'] = (52, ["0,0 52,0 47,20 21,20 21,40 45,40 40,60 21,60 21,80 52,80 47,100 0,100"]),
        ['A'] = (68, ["21,0 47,0 68,100 46,100 42,79 26,79 22,100 0,100", "34,30 29,61 39,61"]),
        ['2'] = (64, ["12,0 50,0 64,14 64,46 32,79 66,79 59,100 0,100 0,76 42,38 42,21 22,21 22,35 0,35 0,12"]),
    };

    private sealed class Shape
    {
        public readonly List<(Vector2 A, Vector2 B)> Edges = [];
        public Vector2 Low = new(1e9f), High = new(-1e9f);

        public void Add(Vector2[] path)
        {
            for (int i = 0; i < path.Length; i++)
            {
                Edges.Add((path[i], path[(i + 1) % path.Length]));
                (Low, High) = (Vector2.Min(Low, path[i]), Vector2.Max(High, path[i]));
            }
        }

        /// <summary>Distance to the edge, negative inside, and the way out of it.</summary>
        public (float Distance, Vector2 Out) At(Vector2 p)
        {
            float best = 1e9f;
            Vector2 near = default;
            bool inside = false;
            foreach ((Vector2 a, Vector2 b) in Edges)
            {
                Vector2 way = b - a, to = p - a;
                Vector2 off = to - way * Math.Clamp(Vector2.Dot(to, way) / way.LengthSquared(), 0, 1);
                if (off.LengthSquared() < best) (best, near) = (off.LengthSquared(), off);
                if (a.Y > p.Y != b.Y > p.Y && p.X < way.X * (p.Y - a.Y) / way.Y + a.X) inside = !inside;
            }
            float far = MathF.Sqrt(best);
            return inside ? (-far, -near / MathF.Max(far, 1e-4f)) : (far, near / MathF.Max(far, 1e-4f));
        }
    }

    public static Canvas Draw()
    {
        var shapes = new List<Shape>();
        float wide = Line("MONSTRO", 0, 0, 1), second = Line("DE DADOS", 0, 0, 1);
        const float gap = 9;
        float total = wide + 8 + 64 * 2.15f;
        Line("MONSTRO", 0, 0, 1, shapes, total);
        Line("DE DADOS", 0, 100 + gap, wide / second, shapes, total);
        Line("2", wide + 8, -3, 2.15f, shapes, total);
        // Data that comes loose from the number.
        foreach ((float x, float y, float size) in new[] { (9f, 62f, 13f), (27f, 44f, 9f), (12f, 34f, 6f), (28f, 76f, 6f), (33f, 22f, 5f), (10f, 92f, 5f) })
        {
            var bit = new Shape();
            bit.Add([.. new Vector2[] { new(0, 0), new(size, 0), new(size, size), new(0, size) }.Select(p => Warp(p + new Vector2(total + x, y), total))]);
            shapes.Add(bit);
        }

        Vector2 low = shapes.Aggregate(new Vector2(1e9f), (a, s) => Vector2.Min(a, s.Low)) + Vector2.Min(Thick, Vector2.Zero) - new Vector2(Ink + 1);
        Vector2 high = shapes.Aggregate(new Vector2(-1e9f), (a, s) => Vector2.Max(a, s.High)) + Vector2.Max(Thick, Vector2.Zero) + new Vector2(Ink + 1);
        Vector2 size2 = high - low, unit = size2 / new Vector2(Width, Height); // it fills the picture; the game knows its true shape
        Console.WriteLine($"The name is {size2.X / size2.Y:0.000} times as wide as it is tall");
        var canvas = new Canvas(Width, Height);
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                Vector4 sum = default;
                float covered = 0;
                for (int k = 0; k < 4; k++)
                {
                    Vector4 dot = Dot(shapes, low + new Vector2(x + 0.25f + k % 2 * 0.5f, y + 0.25f + k / 2 * 0.5f) * unit);
                    sum += dot * dot.W;
                    covered += dot.W;
                }
                if (covered > 0) canvas[x, y] = (uint)(sum.X / covered) << 24 | (uint)(sum.Y / covered) << 16 | (uint)(sum.Z / covered) << 8 | (uint)(covered / 4 * 255);
            }
        });
        return canvas;
    }

    private static Vector4 Dot(List<Shape> shapes, Vector2 p)
    {
        float around = 1e9f, depth = 2;
        foreach (Shape s in shapes)
        {
            Vector2 a = s.Low + Vector2.Min(Thick, Vector2.Zero) - new Vector2(Ink), b = s.High + Vector2.Max(Thick, Vector2.Zero) + new Vector2(Ink);
            if (p.X < a.X || p.Y < a.Y || p.X > b.X || p.Y > b.Y) continue;
            (float d, Vector2 away) = s.At(p);
            if (d < 0)
            {
                Vector2 lean = -d < Bevel ? away : Vector2.Zero;
                return new(127.5f + lean.X * 127, 127.5f + lean.Y * 127, 255, 1);
            }
            around = MathF.Min(around, d);
            for (int i = 1; i <= Layers; i++)
            {
                float t = (float)i / Layers, e = s.At(p - Thick * t).Distance;
                around = MathF.Min(around, e);
                if (e < 0) depth = MathF.Min(depth, t);
            }
        }
        if (depth <= 1) return new(255 * (1 - depth * 0.8f), 0, 0, 1);
        return around < Ink ? new(0, 0, 0, 1) : default;
    }

    /// <summary>Leans the letters and makes them taller towards both ends, as if they came at us.</summary>
    private static Vector2 Warp(Vector2 p, float total)
    {
        float side = (p.X - total / 2) / (total / 2);
        float y = 104 + (p.Y - 104) * (1 + Flare * side * side);
        return new(p.X + (104 - y) * Lean, y);
    }

    /// <summary>Sets a line of letters and says how wide it is.</summary>
    private static float Line(string text, float x, float y, float size, List<Shape>? into = null, float total = 0)
    {
        float at = 0;
        foreach (char c in text)
        {
            if (c == ' ') { at += 20; continue; }
            (float width, string[] paths) = Letters[c];
            if (into is not null)
            {
                var shape = new Shape();
                foreach (string path in paths)
                    shape.Add([.. path.Split(' ').Select(v => v.Split(',')).Select(v => Warp(new Vector2(x + (at + int.Parse(v[0])) * size, y + int.Parse(v[1]) * size), total))]);
                into.Add(shape);
            }
            at += width + 7;
        }
        return (at - 7) * size;
    }
}
