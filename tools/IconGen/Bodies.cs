using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text.Json;
using SpriteGen;

namespace IconGen;

/// <summary>
/// Turns the game's own 3D bodies into portraits, the way late 16-bit games did: drawn large, then brought down to few pixels and few colours.
/// Reads what tools/ModelGen wrote, so a portrait always shows the body of the game.
/// </summary>
internal sealed class Bodies
{
    private const int Fine = 10; // samples per pixel and axis
    private readonly JsonElement _models, _textures;
    private readonly uint[] _texels;
    private readonly int _width;

    public Bodies(string folder)
    {
        JsonElement file = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "models.json"))).RootElement;
        (_models, _textures) = (file.GetProperty("models"), file.GetProperty("textures"));
        (_texels, _width) = ReadPng(Path.Combine(folder, "models.png"));
    }

    public IEnumerable<string> Names => _models.EnumerateObject().Select(m => m.Name);

    private readonly record struct Corner(Vector3 At, Vector3 Normal, Vector2 Uv);

    /// <param name="bust">Shows only the head and shoulders.</param>
    public Canvas Portrait(string name, float yaw = 28, bool bust = true)
    {
        var (corners, low, high, headLow, headHigh) = Project(name, yaw);
        if (!bust) (headLow, headHigh) = (low, high);
        else if (headLow.X > headHigh.X)
        {
            // Some creatures have no part named head: take the top of the body for the face, never the whole body.
            float cut = low.Y + (high.Y - low.Y) * 0.42f;
            Vector3 faceLow = new(float.MaxValue), faceHigh = new(float.MinValue);
            foreach (Corner c in corners)
                if (c.At.Y >= cut) (faceLow, faceHigh) = (Vector3.Min(faceLow, c.At), Vector3.Max(faceHigh, c.At));
            if (faceLow.X <= faceHigh.X) (headLow, headHigh) = (faceLow, faceHigh);
            else (headLow, headHigh) = (low, high);
        }
        else headLow.Y -= (headHigh.Y - headLow.Y) * 0.22f; // a bit of the shoulders

        const int side = (Art.Size - 2) * Fine;
        float scale = side / MathF.Max(headHigh.X - headLow.X, headHigh.Y - headLow.Y);
        Vector3 middle = (headLow + headHigh) / 2;
        var depth = new float[side * side];
        Array.Fill(depth, float.MinValue);
        var color = new Vector3[side * side];
        for (int i = 0; i < corners.Count; i += 3) Triangle(corners[i], corners[i + 1], corners[i + 2]);
        return Shrink(depth, color);

        void Triangle(Corner a, Corner b, Corner c)
        {
            Vector2 A = Place(a.At), B = Place(b.At), C = Place(c.At);
            float area = Cross(B - A, C - A);
            if (MathF.Abs(area) < 0.001f) return;
            int x0 = Math.Max(0, (int)MathF.Min(A.X, MathF.Min(B.X, C.X))), x1 = Math.Min(side - 1, (int)MathF.Max(A.X, MathF.Max(B.X, C.X)) + 1);
            int y0 = Math.Max(0, (int)MathF.Min(A.Y, MathF.Min(B.Y, C.Y))), y1 = Math.Min(side - 1, (int)MathF.Max(A.Y, MathF.Max(B.Y, C.Y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float u = Cross(C - B, p - B) / area, v = Cross(A - C, p - C) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = a.At.Z * u + b.At.Z * v + c.At.Z * w;
                    if (z <= depth[y * side + x]) continue;
                    Vector2 uv = a.Uv * u + b.Uv * v + c.Uv * w;
                    uint t = _texels[(int)uv.Y * _width + (int)uv.X];
                    if ((t & 255) < 128) continue;
                    depth[y * side + x] = z;
                    Vector3 n = Vector3.Normalize(a.Normal * u + b.Normal * v + c.Normal * w);
                    // Two tones with a hard edge, as in the run; the shaded one leans to blue.
                    Vector3 light = Vector3.Dot(n, Vector3.Normalize(new(-0.5f, 0.75f, 0.6f))) is var facing && facing > 0.9f ? new(1.22f) : facing > 0.25f ? new(1.06f) : new(0.68f, 0.68f, 0.84f);
                    color[y * side + x] = new Vector3(t >> 24, t >> 16 & 255, t >> 8 & 255) / 255 * light;
                }
        }

        Vector2 Place(Vector3 at) => new((at.X - middle.X) * scale + side / 2f, (middle.Y - at.Y) * scale + side / 2f);
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        static Canvas Shrink(float[] depth, Vector3[] color)
        {
            var canvas = new Canvas(Art.Size, Art.Size);
            for (int y = 0; y < Art.Size - 2; y++)
                for (int x = 0; x < Art.Size - 2; x++)
                {
                    // The commonest colour of the block and not the mean, which would blur eyes and edges.
                    var seen = new Dictionary<int, (int Count, Vector3 Sum)>();
                    int filled = 0;
                    for (int j = 0; j < Fine; j++)
                        for (int i = 0; i < Fine; i++)
                        {
                            int at = (y * Fine + j) * side + x * Fine + i;
                            if (depth[at] == float.MinValue) continue;
                            filled++;
                            Vector3 c = Vector3.Clamp(color[at], Vector3.Zero, Vector3.One);
                            int key = (int)(c.X * 4.99f) * 25 + (int)(c.Y * 4.99f) * 5 + (int)(c.Z * 4.99f);
                            (int n, Vector3 sum) = seen.GetValueOrDefault(key);
                            seen[key] = (n + 1, sum + c);
                        }
                    if (filled < Fine * Fine * 0.42f) continue;
                    (int count, Vector3 total) = seen.Values.MaxBy(v => v.Count);
                    Vector3 pick = total / count;
                    // Five bits per channel, as those consoles had, with a little more colour.
                    float grey = Vector3.Dot(pick, new(0.3f, 0.59f, 0.11f));
                    pick = Vector3.Clamp(new Vector3(grey) + (pick - new Vector3(grey)) * 1.2f, Vector3.Zero, Vector3.One);
                    uint Five(float v) { uint f = (uint)MathF.Round(v * 31); return f << 3 | f >> 2; }
                    canvas[x + 1, y + 1] = Five(pick.X) << 24 | Five(pick.Y) << 16 | Five(pick.Z) << 8 | 255;
                }
            canvas.Outline(0x140C24FF, 0x140C24FF);
            return canvas;
        }
    }

    /// <summary>
    /// A face drawn straight at the exact pixels it will be shown on: the square version fills a short row card,
    /// the tall version is a portrait with more shoulders and chest for the full-height single line.
    /// </summary>
    public Canvas Face(string name, int width, int height, float yaw = 28)
    {
        var (corners, low, high, headLow, headHigh) = Project(name, yaw);
        if (headLow.X > headHigh.X)
        {
            float cut = low.Y + (high.Y - low.Y) * 0.42f;
            Vector3 faceLow = new(float.MaxValue), faceHigh = new(float.MinValue);
            foreach (Corner c in corners)
                if (c.At.Y >= cut) (faceLow, faceHigh) = (Vector3.Min(faceLow, c.At), Vector3.Max(faceHigh, c.At));
            if (faceLow.X <= faceHigh.X) (headLow, headHigh) = (faceLow, faceHigh);
            else (headLow, headHigh) = (low, high);
        }
        else headLow.Y -= (headHigh.Y - headLow.Y) * 0.22f;

        int innerW = width - 2, innerH = height - 2, sideW = innerW * Fine, sideH = innerH * Fine;
        float wanted = (float)innerW / innerH, wide = MathF.Max(0.001f, headHigh.X - headLow.X), tall = MathF.Max(0.001f, headHigh.Y - headLow.Y);
        if (wide / tall > wanted)
        {
            // Wider than the frame: show more of the body below the face, less above it.
            float extra = (wide / wanted - tall) * 0.5f;
            headHigh.Y += extra * 0.35f;
            headLow.Y -= extra * 0.65f;
        }
        else
        {
            float extra = (tall * wanted - wide) * 0.5f;
            headHigh.X += extra;
            headLow.X -= extra;
        }
        float scale = sideW / (headHigh.X - headLow.X);
        Vector3 middle = (headLow + headHigh) / 2;
        var depth = new float[sideW * sideH];
        Array.Fill(depth, float.MinValue);
        var color = new Vector3[sideW * sideH];
        for (int i = 0; i < corners.Count; i += 3) Triangle(corners[i], corners[i + 1], corners[i + 2]);

        var canvas = new Canvas(width, height);
        for (int y = 0; y < innerH; y++)
            for (int x = 0; x < innerW; x++)
            {
                var seen = new Dictionary<int, (int Count, Vector3 Sum)>();
                int filled = 0;
                for (int j = 0; j < Fine; j++)
                    for (int i = 0; i < Fine; i++)
                    {
                        int at = (y * Fine + j) * sideW + x * Fine + i;
                        if (depth[at] == float.MinValue) continue;
                        filled++;
                        Vector3 c = Vector3.Clamp(color[at], Vector3.Zero, Vector3.One);
                        int key = (int)(c.X * 4.99f) * 25 + (int)(c.Y * 4.99f) * 5 + (int)(c.Z * 4.99f);
                        (int n, Vector3 sum) = seen.GetValueOrDefault(key);
                        seen[key] = (n + 1, sum + c);
                    }
                if (filled < Fine * Fine * 0.42f) continue;
                (int count, Vector3 total) = seen.Values.MaxBy(v => v.Count);
                Vector3 pick = total / count;
                float grey = Vector3.Dot(pick, new(0.3f, 0.59f, 0.11f));
                pick = Vector3.Clamp(new Vector3(grey) + (pick - new Vector3(grey)) * 1.2f, Vector3.Zero, Vector3.One);
                uint Five(float v) { uint f = (uint)MathF.Round(v * 31); return f << 3 | f >> 2; }
                canvas[x + 1, y + 1] = Five(pick.X) << 24 | Five(pick.Y) << 16 | Five(pick.Z) << 8 | 255;
            }
        canvas.Outline(0x140C24FF, 0x140C24FF);
        return canvas;

        void Triangle(Corner a, Corner b, Corner c)
        {
            Vector2 A = Place(a.At), B = Place(b.At), C = Place(c.At);
            float area = Cross(B - A, C - A);
            if (MathF.Abs(area) < 0.001f) return;
            int x0 = Math.Max(0, (int)MathF.Min(A.X, MathF.Min(B.X, C.X))), x1 = Math.Min(sideW - 1, (int)MathF.Max(A.X, MathF.Max(B.X, C.X)) + 1);
            int y0 = Math.Max(0, (int)MathF.Min(A.Y, MathF.Min(B.Y, C.Y))), y1 = Math.Min(sideH - 1, (int)MathF.Max(A.Y, MathF.Max(B.Y, C.Y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float u = Cross(C - B, p - B) / area, v = Cross(A - C, p - C) / area, w = 1 - u - v;
                    if (u < 0 || v < 0 || w < 0) continue;
                    float z = a.At.Z * u + b.At.Z * v + c.At.Z * w;
                    if (z <= depth[y * sideW + x]) continue;
                    Vector2 uv = a.Uv * u + b.Uv * v + c.Uv * w;
                    uint t = _texels[(int)uv.Y * _width + (int)uv.X];
                    if ((t & 255) < 128) continue;
                    depth[y * sideW + x] = z;
                    Vector3 n = Vector3.Normalize(a.Normal * u + b.Normal * v + c.Normal * w);
                    Vector3 light = Vector3.Dot(n, Vector3.Normalize(new(-0.5f, 0.75f, 0.6f))) is var facing && facing > 0.9f ? new(1.22f) : facing > 0.25f ? new(1.06f) : new(0.68f, 0.68f, 0.84f);
                    color[y * sideW + x] = new Vector3(t >> 24, t >> 16 & 255, t >> 8 & 255) / 255 * light;
                }
        }

        Vector2 Place(Vector3 at) => new((at.X - middle.X) * scale + sideW / 2f, (middle.Y - at.Y) * scale + sideH / 2f);
        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }

    private (List<Corner> Corners, Vector3 Low, Vector3 High, Vector3 HeadLow, Vector3 HeadHigh) Project(string name, float yaw)
    {
        var corners = new List<Corner>();
        JsonElement parts = _models.GetProperty(name).GetProperty("parts");
        var rest = new Vector3[parts.GetArrayLength()];
        var heads = new bool[rest.Length];
        Matrix4x4 view = Matrix4x4.CreateRotationY(yaw * MathF.PI / 180) * Matrix4x4.CreateRotationX(12 * MathF.PI / 180);
        Vector3 headLow = new(float.MaxValue), headHigh = new(float.MinValue), low = headLow, high = headHigh;
        int index = 0;
        foreach (JsonElement part in parts.EnumerateArray())
        {
            int parent = part.GetProperty("parent").GetInt32();
            rest[index] = Vec(part.GetProperty("pivot")) + (parent < 0 ? Vector3.Zero : rest[parent]);
            int first = corners.Count;
            foreach (JsonElement shape in part.GetProperty("shapes").EnumerateArray()) Add(corners, shape, rest[index]);
            bool head = heads[index] = parent >= 0 && heads[parent] || part.GetProperty("name").GetString()!.StartsWith("head", StringComparison.Ordinal);
            for (int i = first; i < corners.Count; i++)
            {
                Corner c = corners[i] = corners[i] with { At = Vector3.Transform(corners[i].At, view), Normal = Vector3.TransformNormal(corners[i].Normal, view) };
                (low, high) = (Vector3.Min(low, c.At), Vector3.Max(high, c.At));
                if (head) (headLow, headHigh) = (Vector3.Min(headLow, c.At), Vector3.Max(headHigh, c.At));
            }
            index++;
        }
        return (corners, low, high, headLow, headHigh);
    }

    private static Vector3 Vec(JsonElement v) => new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());

    // The same rounded boxes as ModelLibrary in the engine.
    private void Add(List<Corner> output, JsonElement shape, Vector3 bone)
    {
        Vector3 size = Vec(shape.GetProperty("size")), at = Vec(shape.GetProperty("at")), rot = Vec(shape.GetProperty("rot")) * (MathF.PI / 180);
        float round = shape.GetProperty("round").GetSingle(), taper = shape.GetProperty("taper").GetSingle();
        Matrix4x4 turn = Matrix4x4.CreateFromYawPitchRoll(rot.Y, rot.X, rot.Z);
        string? Picture(string key) => shape.TryGetProperty(key, out JsonElement p) ? p.GetString() : null;
        (Vector3 U, Vector3 V, Vector3 N, string? Picture)[] sides =
        [
            (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Picture("front")), (-Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ, Picture("back")),
            (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, null), (Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX, null),
            (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, Picture("top")), (Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY, null),
        ];
        int n = round > 0 ? 6 : 1;
        foreach (var side in sides)
        {
            JsonElement region = _textures.GetProperty(side.Picture ?? Picture("tex")!);
            float tx = region[0].GetInt32(), ty = region[1].GetInt32(), tw = region[2].GetInt32(), th = region[3].GetInt32();
            if (side.Picture is null)
            {
                float w = Math.Clamp(MathF.Round(Vector3.Dot(Vector3.Abs(side.U), size) * 3), 1, tw), h = Math.Clamp(MathF.Round(Vector3.Dot(Vector3.Abs(side.V), size) * 3), 1, th);
                (tx, ty, tw, th) = (tx + MathF.Floor((tw - w) / 2), ty + MathF.Floor((th - h) / 2), w, h);
            }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    output.AddRange([Point(i, j), Point(i + 1, j), Point(i + 1, j + 1), Point(i, j), Point(i + 1, j + 1), Point(i, j + 1)]);

            Corner Point(int i, int j)
            {
                float u = (float)i / n, v = (float)j / n;
                Vector3 p = side.U * (u * 2 - 1) + side.V * (v * 2 - 1) + side.N, normal = side.N;
                if (round > 0)
                {
                    Vector3 inner = Vector3.Clamp(p, new Vector3(round - 1), new Vector3(1 - round)), way = Vector3.Normalize(p - inner);
                    p = inner + way * round;
                    normal = Vector3.Normalize(way / size);
                }
                Vector3 position = p * size / 2;
                float narrow = 1 + (taper - 1) * (p.Y + 1) / 2;
                position.X *= narrow;
                position.Z *= narrow;
                return new Corner(Vector3.Transform(position, turn) + at + bone, Vector3.TransformNormal(normal, turn), new(tx + 0.02f + u * (tw - 0.04f), ty + 0.02f + (1 - v) * (th - 0.04f)));
            }
        }
    }

    /// <summary>Reads only what <see cref="Canvas.SavePng"/> writes: RGBA without row filters.</summary>
    private static (uint[] Pixels, int Width) ReadPng(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        int width = 0, height = 0;
        using var packed = new MemoryStream();
        for (int at = 8; at < file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            string type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
            if (type == "IHDR") (width, height) = (BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at + 8)), BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at + 12)));
            if (type == "IDAT") packed.Write(file, at + 8, length);
            at += length + 12;
        }
        packed.Position = 0;
        using var data = new ZLibStream(packed, CompressionMode.Decompress);
        var row = new byte[width * 4 + 1];
        var pixels = new uint[width * height];
        for (int y = 0; y < height; y++)
        {
            data.ReadExactly(row);
            if (row[0] != 0) throw new InvalidDataException($"{path}: rows with a filter are not supported");
            for (int x = 0; x < width; x++) pixels[y * width + x] = BinaryPrimitives.ReadUInt32BigEndian(row.AsSpan(1 + x * 4));
        }
        return (pixels, width);
    }
}
