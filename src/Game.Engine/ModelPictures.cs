using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

// The furthest scenery is a drawing that always faces the camera, as in old racing games (asked for by Igor). The drawings are made here, from the
// models themselves, when the game opens: they are never out of date and nothing more is downloaded.
public sealed unsafe partial class ModelLibrary
{
    private const int CellWide = 80, CellHigh = 112, CellRoom = 2;
    private const float FromAbove = 14; // degrees from which the drawings look down
    private const string Pictured = "wall_";
    private readonly Dictionary<string, (Rectangle Cell, float Wide, float High)> _pictures = [];

    /// <summary>The picture of the materials, whose empty part receives the drawings before it goes to the graphics chip.</summary>
    private Texture2D LoadWithPictures(string path)
    {
        Image image = Raylib.LoadImage(path);
        if (image.Data == null) return default;
        Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
        _textureSize = image.Width;
        var pixels = new Span<uint>(image.Data, image.Width * image.Height);
        string[] names = [.. _file.Models.Keys.Where(n => n.StartsWith(Pictured, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        int x = 0, y = _file.Textures.Values.Max(r => r[1] + r[3]) + CellRoom;
        foreach (string name in names)
        {
            if (x + CellWide > image.Width) (x, y) = (0, y + CellHigh);
            if (y + CellHigh > image.Height) throw new InvalidDataException($"{path}: no room left for the drawings of the scenery");
            DrawPicture(name, pixels, image.Width, x, y);
            x += CellWide;
        }
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        return texture;
    }

    private void DrawPicture(string name, Span<uint> pixels, int stride, int left, int top)
    {
        var vertices = new List<Vertex>();
        foreach (ShapeData s in AtRest(_file.Models[name])) Add(vertices, s);
        (float sin, float cos) = MathF.SinCos(FromAbove * MathF.PI / 180);
        // Across, up and towards the eye.
        Vector3[] seen = [.. vertices.Select(v => new Vector3(v.Position.X, v.Position.Y * cos - v.Position.Z * sin, v.Position.Z * cos + v.Position.Y * sin))];
        float half = seen.Max(p => MathF.Abs(p.X)), high = seen.Max(p => p.Y);
        const int wide = CellWide - 2 * CellRoom, tall = CellHigh - 2 * CellRoom;
        float scale = MathF.Min(wide / (2 * half), tall / high);
        int w = (int)MathF.Ceiling(2 * half * scale), h = (int)MathF.Ceiling(high * scale);
        var depth = new float[CellWide * CellHigh];
        Array.Fill(depth, float.MinValue);
        var drawn = new uint[CellWide * CellHigh];
        for (int t = 0; t < vertices.Count; t += 3)
        {
            Vector2 a = Place(seen[t]), b = Place(seen[t + 1]), c = Place(seen[t + 2]);
            float area = Cross(b - a, c - a);
            if (area >= -1e-4f) continue; // its back
            int x0 = Math.Max(0, (int)MathF.Min(a.X, MathF.Min(b.X, c.X))), x1 = Math.Min(CellWide - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)));
            int y0 = Math.Max(0, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y))), y1 = Math.Min(CellRoom + h - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float u = Cross(c - b, p - b) / area, v = Cross(a - c, p - c) / area, k = 1 - u - v;
                    if (u < 0 || v < 0 || k < 0) continue;
                    float near = seen[t].Z * u + seen[t + 1].Z * v + seen[t + 2].Z * k;
                    int at = y * CellWide + x;
                    if (near <= depth[at]) continue;
                    Vector2 uv = (vertices[t].Uv * u + vertices[t + 1].Uv * v + vertices[t + 2].Uv * k) * _textureSize;
                    uint color = pixels[(int)uv.Y * stride + (int)uv.X];
                    if (color >> 24 < 51) continue; // a hole
                    // What looks up takes more light, as in the scene. The light from the side comes from the normals of the drawing.
                    float light = 0.84f + 0.24f * MathF.Max(0, vertices[t].Normal.Y * u + vertices[t + 1].Normal.Y * v + vertices[t + 2].Normal.Y * k);
                    (depth[at], drawn[at]) = (near, Lit(color, light) | (color >> 24 < 204 ? 0xA8000000u : 0xFF000000u)); // what shines keeps its mark
                }
        }
        // The colours go on a little around the drawing, or its border would be dark.
        for (int round = 0; round < CellRoom; round++)
        {
            uint[] before = [.. drawn];
            for (int y = 0; y < CellHigh; y++)
                for (int x = 0; x < CellWide; x++)
                {
                    if (before[y * CellWide + x] != 0) continue;
                    foreach ((int dx, int dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                        if ((uint)(x + dx) < CellWide && (uint)(y + dy) < CellHigh && before[(y + dy) * CellWide + x + dx] is not 0 and var next) { drawn[y * CellWide + x] = next & 0x00FFFFFF | 0x01000000; break; }
                }
        }
        for (int y = 0; y < CellHigh; y++) drawn.AsSpan(y * CellWide, CellWide).CopyTo(pixels[((top + y) * stride + left)..]);
        _pictures[name] = (new Rectangle(left + CellRoom, top + CellRoom, w, h), w / scale, h / scale);

        Vector2 Place(Vector3 p) => new(CellRoom + (p.X + half) * scale, CellRoom + (high - p.Y) * scale);
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
        static uint Lit(uint c, float by)
        {
            uint Part(int shift) => (uint)MathF.Min(255, (c >> shift & 255) * by) << shift;
            return Part(0) | Part(8) | Part(16);
        }
    }

    /// <summary>The drawing of a piece of scenery, standing on the floor and looking along z. Its sides lean away from the light like those of a round body.</summary>
    public Model3D Picture(string name)
    {
        (Rectangle cell, float wide, float high) = _pictures[name];
        var vertices = new List<Vertex>();
        for (int i = 0; i < 2; i++)
        {
            Vertex a = At(i, 0), b = At(i + 1, 0), c = At(i + 1, 1), d = At(i, 1);
            vertices.AddRange([a, b, c, a, c, d]);
        }
        var model = new Model3D { Name = name + "_picture", Names = ["body"], Parents = [-1], Pivots = [Vector3.Zero], Meshes = [Batch(vertices, false)], Height = high, Clips = [] };
        model.Settle();
        return model;

        Vertex At(int i, int up)
        {
            float across = i / 2f;
            return new Vertex(new Vector3((across - 0.5f) * wide, up * high, 0), Vector3.Normalize(new Vector3((across - 0.5f) * 2, 0.6f, 0.8f)),
                new Vector2(cell.X + across * cell.Width, cell.Y + (1 - up) * cell.Height) / _textureSize);
        }
    }
}
