using System.Numerics;

namespace SpriteGen;

/// <summary>
/// The name of the game as cut metal: letters of our own drawn as polygons, bevelled, thick and inked. The picture holds no colours
/// but what the shader of the start screen needs to light them. On the face: red and green, the way the surface leans; blue, half and more, how low in its line it is.
/// On the thickness: red, how lit it is; blue, 0. Alpha is the whole shape with its ink.
/// </summary>
internal static class Logo
{
    public const int Width = 2048, Height = 1024; // powers of two, so the web may shrink it smoothly
    private const float Bevel = 6.5f, Ink = 4.5f, Lean = 0.15f, Flare = 0.2f, Middle = 60;
    private const int Layers = 14;
    private static readonly Vector2 Thick = new(-7, 17);

    // Each letter 100 tall, with y down: its width, its outline, then its holes.
    private static readonly Dictionary<char, (float Width, string[] Paths)> Letters = new()
    {
        ['P'] = (61, ["0,0 47,0 61,14 61,50 47,64 21,64 21,100 0,100", "21,20 21,44 37,44 40,41 40,23 37,20"]),
        ['R'] = (63, ["0,0 48,0 60,12 60,47 51,57 67,100 44,100 31,62 21,62 21,100 0,100", "21,20 21,43 36,43 39,40 39,23 36,20"]),
        ['O'] = (62, ["14,0 48,0 62,14 62,86 48,100 14,100 0,86 0,14", "24,21 21,24 21,76 24,79 38,79 41,76 41,24 38,21"]),
        ['J'] = (54, ["18,0 54,0 54,86 40,100 12,100 0,88 0,66 20,66 20,79 33,79 33,21 14,21"]),
        ['E'] = (52, ["0,0 52,0 47,20 21,20 21,40 45,40 40,60 21,60 21,80 52,80 47,100 0,100"]),
        ['C'] = (59, ["14,0 47,0 59,12 59,34 38,34 38,21 24,21 21,24 21,76 24,79 38,79 38,66 59,66 59,88 47,100 14,100 0,86 0,14"]),
        ['T'] = (60, ["0,0 60,0 55,21 41,21 41,100 20,100 20,21 5,21"]),
        ['S'] = (58, ["12,0 58,0 52,21 21,21 21,38 46,38 58,50 58,88 46,100 0,100 6,79 37,79 37,60 12,60 0,48 0,12"]),
        ['U'] = (62, ["0,0 21,0 21,76 24,79 38,79 41,76 41,0 62,0 62,86 48,100 14,100 0,86"]),
        // Two fangs.
        ['V'] = (66, ["0,0 22,0 33,62 44,0 66,0 42,104 33,122 24,104"]),
        // What leaks runs down from it.
        ['I'] = (21, ["0,0 21,0 21,88 14,100 14,116 7,112 7,96 0,90"]),
        ['D'] = (62, ["0,0 44,0 62,18 62,82 44,100 0,100", "21,21 21,79 36,79 41,74 41,26 36,21"]),
        ['A'] = (68, ["21,0 47,0 68,100 46,100 42,79 26,79 22,100 0,100", "34,30 29,61 39,61"]),
        ['L'] = (50, ["0,0 21,0 21,79 50,79 45,100 0,100"]),
        ['K'] = (64, ["0,0 21,0 21,38 40,0 64,0 41,46 66,100 42,100 26,64 21,72 21,100 0,100"]),
    };

    private sealed class Shape
    {
        public readonly List<(Vector2 A, Vector2 B)> Edges = [];
        public Vector2 Low = new(1e9f), High = new(-1e9f);
        /// <summary>Where its line begins and how tall it is, for the horizon mirrored in the metal.</summary>
        public float Top, Tall = 1;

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
        float total = Line("SURVIVOR", 0, 0, 1);
        const float above = 0.5f, below = 0.66f, apart = 26;
        float small = Line("PROJECT", 0, 0, above, apart), left = (total - small) / 2;
        Line("PROJECT", left, -100 * above - 9, above, apart, shapes, total);
        Line("SURVIVOR", 0, 0, 1, 7, shapes, total);
        // The two words stand on each side of the leak.
        Line("DATA", 219 - Line("DATA", 0, 0, below), 107, below, 7, shapes, total);
        Line("LEAK", 353, 107, below, 7, shapes, total);
        // A pair of horns around the first word.
        foreach (int side in new[] { -1, 1 })
            Piece([.. new Vector2[] { new(small / 2 + 16, -11), new(small / 2 + 16, -36), new(total * 0.40f, -42), new(total * 0.5f + 14, -70), new(total * 0.5f + 2, -32), new(total * 0.44f, -11) }
                .Select(p => new Vector2(total / 2 + side * p.X, p.Y))], -72, 60);
        // Data that leaks from between the fangs.
        foreach ((float x, float y, float size) in new[] { (280f, 124f, 12f), (293f, 139f, 8f), (275f, 143f, 8f), (285f, 153f, 9f), (298f, 158f, 5f), (278f, 164f, 6f), (287f, 170f, 5f) })
            Piece([new(x, y), new(x + size, y), new(x + size, y + size), new(x, y + size)], y, size);
        void Piece(Vector2[] path, float top, float tall)
        {
            var shape = new Shape { Top = top, Tall = tall };
            shape.Add([.. path.Select(p => Warp(p, total))]);
            shapes.Add(shape);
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
                    Vector4 dot = Dot(shapes, total, low + new Vector2(x + 0.25f + k % 2 * 0.5f, y + 0.25f + k / 2 * 0.5f) * unit);
                    sum += dot * dot.W;
                    covered += dot.W;
                }
                if (covered > 0) canvas[x, y] = (uint)(sum.X / covered) << 24 | (uint)(sum.Y / covered) << 16 | (uint)(sum.Z / covered) << 8 | (uint)(covered / 4 * 255);
            }
        });
        return canvas;
    }

    private static Vector4 Dot(List<Shape> shapes, float total, Vector2 p)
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
                return new(127.5f + lean.X * 127, 127.5f + lean.Y * 127, 128 + 127 * Math.Clamp((Flat(p, total) - s.Top) / s.Tall, 0, 1), 1);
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

    /// <summary>The height a point had before <see cref="Warp"/>.</summary>
    private static float Flat(Vector2 p, float total)
    {
        float side = (p.X - (Middle - p.Y) * Lean - total / 2) / (total / 2);
        return Middle + (p.Y - Middle) / (1 + Flare * side * side);
    }

    /// <summary>Leans the letters and makes them taller towards both ends, as if they came at us.</summary>
    private static Vector2 Warp(Vector2 p, float total)
    {
        float side = (p.X - total / 2) / (total / 2);
        float y = Middle + (p.Y - Middle) * (1 + Flare * side * side);
        return new(p.X + (Middle - y) * Lean, y);
    }

    /// <summary>Sets a line of letters and says how wide it is.</summary>
    private static float Line(string text, float x, float y, float size, float apart = 7, List<Shape>? into = null, float total = 0)
    {
        float at = 0;
        foreach (char c in text)
        {
            (float width, string[] paths) = Letters[c];
            if (into is not null)
            {
                var shape = new Shape { Top = y, Tall = 100 * size };
                foreach (string path in paths)
                    shape.Add([.. path.Split(' ').Select(v => v.Split(',')).Select(v => Warp(new Vector2(x + (at + int.Parse(v[0])) * size, y + int.Parse(v[1]) * size), total))]);
                into.Add(shape);
            }
            at += width + apart;
        }
        return (at - apart) * size;
    }
}
