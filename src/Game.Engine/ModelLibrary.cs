using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

namespace Game.Engine;

// The layout of assets/models/models.json, written by tools/ModelGen.
public sealed record ShapeData(float[] Size, float[] At, float[] Rot, float Round, float Taper, int Seg, string Tex,
    string? Front = null, string? Back = null, string? Top = null, bool Flat = false);
public sealed record PartData(string Name, int Parent, float[] Pivot, ShapeData[] Shapes);
/// <param name="Hides">For what is worn: the bones that the hero goes without while it is on.</param>
public sealed record ModelData(PartData[] Parts, Dictionary<string, string> Clips, string[]? Hides = null);
public sealed record TrackData(float[][]? Turn = null, float[][]? Move = null, float[][]? Size = null);
public sealed record ClipData(float Seconds, bool Loop, Dictionary<string, TrackData> Tracks);
public sealed record ModelFile(string Image, Dictionary<string, int[]> Textures, Dictionary<string, ModelData> Models, Dictionary<string, ClipData> Clips);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ModelFile))]
internal sealed partial class ModelJson : JsonSerializerContext;

/// <summary>The actions of a crowd, which are asked for by every body in every frame: a place in a list instead of a search by name.</summary>
public enum Motion : byte { Move, Windup, Charge, Slam, Cast, Down, Always, Hop, Crawl }

/// <summary>A 3D body: a tree of bones, each with its own mesh, and the animations it knows by action name.</summary>
public sealed class Model3D
{
    private static readonly string[] MotionNames = [.. Enum.GetNames<Motion>().Select(n => n.ToLowerInvariant())];
    private BoundClip?[] _motions = [];

    public const int MaxBones = 24;
    public required string Name { get; init; }
    public required string[] Names { get; init; }
    public required int[] Parents { get; init; }
    public required Vector3[] Pivots { get; init; }
    public required MeshBatch?[] Meshes { get; init; }
    public required Dictionary<string, BoundClip> Clips { get; init; }
    public int Bones => Parents.Length;
    /// <summary>Of something that a hero wears: the bones of the hero that it takes the place of.</summary>
    public string[] Hides { get; init; } = [];
    /// <summary>The highest point at rest, for bars and labels.</summary>
    public float Height { get; init; }

    /// <summary>Where the neck is at rest, 0 without a head: what bodies of other proportions are measured by.</summary>
    public float Neck { get; init; }

    /// <summary>These bones as bits, for a body drawn without some of them.</summary>
    public uint Mask(params ReadOnlySpan<string> names)
    {
        uint mask = 0;
        foreach (string name in names) mask |= Array.IndexOf(Names, name) is >= 0 and var i ? 1u << i : throw new KeyNotFoundException($"{Name}: no bone '{name}'");
        return mask;
    }

    /// <summary>The clip for an action, or the first one that exists among the fallbacks.</summary>
    public BoundClip? Clip(string action, string fallback = "move") =>
        Clips.TryGetValue(action, out BoundClip? clip) ? clip : Clips.GetValueOrDefault(fallback);

    /// <summary>The same as <see cref="Clip"/> by name, falling back to walking; only <see cref="Motion.Always"/> may be missing.</summary>
    public BoundClip? Clip(Motion action) => _motions[(int)action];

    /// <summary>The bones that have something to draw, in order.</summary>
    internal (byte Bone, MeshBatch Mesh)[] Drawn { get; private set; } = [];

    /// <summary>Fills the lists above, before any worker reads them.</summary>
    internal void Settle()
    {
        _motions = [.. MotionNames.Select(n => n == "always" ? Clips.GetValueOrDefault(n) : Clip(n))];
        Drawn = [.. Meshes.Select((mesh, i) => (Bone: (byte)i, Mesh: mesh)).Where(b => b.Mesh is not null).Select(b => (b.Bone, b.Mesh!))];
    }
}

/// <summary>A clip matched to the bones of one model.</summary>
public sealed class BoundClip
{
    public required float Seconds { get; init; }
    public required bool Loop { get; init; }
    public required Track?[] Tracks { get; init; }

    public sealed class Track { public Curve? Turn, Move, Size; }
}

/// <summary>
/// Keys of one channel. Every sample falls on a smooth curve through the keys, so an animation has a new
/// in-between pose on every screen refresh, whatever its key count.
/// </summary>
public sealed class Curve
{
    private readonly float[] _times;
    private readonly Vector3[] _values;
    private readonly bool _loop;

    public Curve(float[][] keys, bool loop)
    {
        _times = [.. keys.Select(k => k[0])];
        _values = [.. keys.Select(k => new Vector3(k[1], k[2], k[3]))];
        _loop = loop;
    }

    /// <param name="t">Position in the clip, 0 to 1.</param>
    public Vector3 Sample(float t)
    {
        int last = _times.Length - 1;
        if (t <= _times[0]) return _values[0];
        if (t >= _times[last]) return _values[last];
        int i = 0;
        while (t > _times[i + 1]) i++;
        float u = (t - _times[i]) / (_times[i + 1] - _times[i]);
        Vector3 b = _values[i], c = _values[i + 1];
        if (last == 1) return Vector3.Lerp(b, c, u); // two keys: steady motion, such as a spin
        // Cubic Hermite with slopes from the neighbours; a loop looks across its seam.
        Vector3 before = Slope(i), after = Slope(i + 1);
        float span = _times[i + 1] - _times[i], u2 = u * u, u3 = u2 * u;
        return b * (2 * u3 - 3 * u2 + 1) + before * (span * (u3 - 2 * u2 + u)) + c * (3 * u2 - 2 * u3) + after * (span * (u3 - u2));
    }

    private Vector3 Slope(int i)
    {
        int last = _times.Length - 1;
        if (i > 0 && i < last) return (_values[i + 1] - _values[i - 1]) / (_times[i + 1] - _times[i - 1]);
        if (!_loop) return Vector3.Zero;
        return (_values[1] - _values[last - 1]) / (_times[1] - _times[0] + _times[last] - _times[last - 1]);
    }
}

/// <summary>One animation taking part in a pose.</summary>
public readonly record struct Play(BoundClip? Clip, float Seconds, float Weight, bool Extra = false);

public static class Poser
{
    /// <summary>Blends the clips and writes the matrix of every bone, ready to draw.</summary>
    public static void Pose(Model3D model, in Matrix4x4 world, ReadOnlySpan<Play> plays, Span<Matrix4x4> bones)
    {
        float total = 0;
        foreach (Play p in plays) if (p.Clip is not null && !p.Extra) total += p.Weight;
        Span<float> at = stackalloc float[plays.Length];
        for (int k = 0; k < plays.Length; k++)
            if (plays[k].Clip is { } clip)
            {
                float t = plays[k].Seconds / clip.Seconds;
                at[k] = clip.Loop ? t - MathF.Floor(t) : Math.Clamp(t, 0, 1);
            }

        for (int b = 0; b < model.Bones; b++)
        {
            Vector3 turn = Vector3.Zero, move = model.Pivots[b], size = Vector3.One;
            for (int k = 0; k < plays.Length; k++)
            {
                // What is worn is posed with the clips of the hero, and its own bones come after those.
                if (plays[k].Clip is not { } clip || b >= clip.Tracks.Length || clip.Tracks[b] is not { } track) continue;
                float w = plays[k].Extra ? plays[k].Weight : plays[k].Weight / total;
                if (w <= 0) continue;
                if (track.Turn is { } r) turn += r.Sample(at[k]) * w;
                if (track.Move is { } m) move += m.Sample(at[k]) * w;
                if (track.Size is { } s) size += (s.Sample(at[k]) - Vector3.One) * w;
            }
            Matrix4x4 local = turn == Vector3.Zero ? Matrix4x4.Identity : Turn(turn);
            if (size != Vector3.One) local = Matrix4x4.CreateScale(size) * local;
            local.Translation = move;
            bones[b] = local * (model.Parents[b] < 0 ? world : bones[model.Parents[b]]);
        }
    }

    /// <summary>Degrees around x, y and z; z first, y last.</summary>
    public static Matrix4x4 Turn(Vector3 degrees)
    {
        const float k = MathF.PI / 180;
        return Rotation.YawPitchRoll(degrees.Y * k, degrees.X * k, degrees.Z * k);
    }
}

/// <summary>Loads the models once and builds their meshes from rounded boxes.</summary>
public sealed partial class ModelLibrary : IDisposable
{
    private const float TexelsPerUnit = 3;
    private readonly ModelFile _file;
    private readonly Dictionary<string, Model3D> _models = [];
    private readonly List<MeshBatch> _batches = [];
    public Texture2D Texture { get; }
    private float _textureSize;
    public IReadOnlyList<MeshBatch> Batches => _batches;

    public ModelLibrary(string jsonPath)
    {
        _file = JsonSerializer.Deserialize(File.ReadAllText(jsonPath), ModelJson.Default.ModelFile) ?? throw new InvalidDataException($"{jsonPath}: file is empty");
        string image = Path.Combine(Path.GetDirectoryName(jsonPath)!, _file.Image);
        Texture = LoadWithPictures(image);
        if (Texture.Id == 0) throw new InvalidDataException($"{jsonPath}: image: cannot load {image}");
        Raylib.SetTextureFilter(Texture, TextureFilter.Bilinear);
        foreach ((string name, ModelData data) in _file.Models) _models[name] = Build(name, data);
    }

    /// <summary>Looks a model up by name. Do this once at load, not per frame.</summary>
    public Model3D Get(string name) => _models.TryGetValue(name, out Model3D? model) ? model : throw new KeyNotFoundException($"no 3D model '{name}'");

    /// <summary>The model of this name, or null when nobody made one. It is fast enough for a frame.</summary>
    public Model3D? Find(string name) => _models.GetValueOrDefault(name);

    /// <summary>The same scenery for far away: one piece that does not move, made only of the shapes that give it its outline, with flat sides.</summary>
    public Model3D Simple(string name)
    {
        List<ShapeData> shapes = AtRest(_file.Models[name]);
        float largest = shapes.Max(Side);
        shapes.RemoveAll(s => Side(s) < largest * SimpleShare);
        for (int i = 0; i < shapes.Count; i++)
        {
            // Only the corners of a round shape are left, so it grows to keep its size to the eye.
            ShapeData s = shapes[i];
            float corner = 1 - s.Round + s.Round / MathF.Sqrt(3), grown = (1 + corner) / 2 / corner;
            shapes[i] = s with { Seg = 1, Size = [.. s.Size.Select(v => v * grown)] };
        }
        return Build(name + "_simple", new ModelData([new PartData("body", -1, [0, 0, 0], [.. shapes])], []), shadow: false);

        // How much of the picture a shape takes, from the side.
        static float Side(ShapeData s) => MathF.Max(s.Size[0], s.Size[2]) * s.Size[1];
    }

    private const float SimpleShare = 0.14f;

    /// <summary>All the shapes of a body, each where it is while nothing moves.</summary>
    private static List<ShapeData> AtRest(ModelData data)
    {
        var shapes = new List<ShapeData>();
        var rest = new Vector3[data.Parts.Length];
        for (int i = 0; i < data.Parts.Length; i++)
        {
            PartData part = data.Parts[i];
            rest[i] = Vec(part.Pivot) + (part.Parent < 0 ? Vector3.Zero : rest[part.Parent]);
            foreach (ShapeData s in part.Shapes) shapes.Add(s with { At = [s.At[0] + rest[i].X, s.At[1] + rest[i].Y, s.At[2] + rest[i].Z] });
        }
        return shapes;
    }

    private Model3D Build(string name, ModelData data, bool shadow = true)
    {
        if (data.Parts.Length > Model3D.MaxBones) throw new InvalidDataException($"{name}: too many bones");
        bool floor = data.Parts[0].Shapes.Length > 0 && data.Parts[0].Shapes[0].Flat;
        var meshes = new MeshBatch?[data.Parts.Length];
        var rest = new Vector3[data.Parts.Length];
        float height = 0;
        for (int i = 0; i < data.Parts.Length; i++)
        {
            PartData part = data.Parts[i];
            rest[i] = Vec(part.Pivot) + (part.Parent < 0 ? Vector3.Zero : rest[part.Parent]);
            var vertices = new List<Vertex>();
            foreach (ShapeData shape in part.Shapes) Add(vertices, shape);
            foreach (Vertex v in vertices) height = MathF.Max(height, rest[i].Y + v.Position.Y);
            if (vertices.Count > 0) meshes[i] = Batch(vertices, shadow && !floor);
        }
        var model = new Model3D
        {
            Name = name, Names = [.. data.Parts.Select(p => p.Name)], Parents = [.. data.Parts.Select(p => p.Parent)], Pivots = [.. data.Parts.Select(p => Vec(p.Pivot))], Meshes = meshes, Height = height, Hides = data.Hides ?? [], Neck = Array.FindIndex(data.Parts, p => p.Name == "head") is >= 0 and var head ? rest[head].Y : 0,
            Clips = data.Clips.Where(c => c.Value != "").ToDictionary(c => c.Key, c => Bind(_file.Clips[c.Value], data.Parts)),
        };
        model.Settle();
        return model;
    }

    private static BoundClip Bind(ClipData clip, PartData[] parts) => new()
    {
        Seconds = clip.Seconds, Loop = clip.Loop,
        Tracks = [.. parts.Select(p => clip.Tracks.TryGetValue(p.Name, out TrackData? t) ? new BoundClip.Track
        {
            Turn = t.Turn is null ? null : new Curve(t.Turn, clip.Loop),
            Move = t.Move is null ? null : new Curve(t.Move, clip.Loop),
            Size = t.Size is null ? null : new Curve(t.Size, clip.Loop),
        } : null)],
    };

    public MeshBatch Batch(List<Vertex> vertices, bool shadow)
    {
        var batch = new MeshBatch([.. vertices], shadow);
        _batches.Add(batch);
        return batch;
    }

    /// <summary>A bare shape for effects, one unit large, in plain light.</summary>
    public MeshBatch Plain(float round, int seg)
    {
        var vertices = new List<Vertex>();
        Add(vertices, new ShapeData([1, 1, 1], [0, 0, 0], [0, 0, 0], round, 1, seg, "glow:snow"));
        return Batch(vertices, false);
    }

    /// <summary>The middle of the plain light texture, for meshes made by hand.</summary>
    public Vector2 PlainUv
    {
        get { int[] r = _file.Textures["glow:snow"]; return new Vector2(r[0] + r[2] / 2f, r[1] + r[3] / 2f) / _textureSize; }
    }

    private static Vector3 Vec(float[] v) => new(v[0], v[1], v[2]);

    private void Add(List<Vertex> output, ShapeData shape)
    {
        Vector3 size = Vec(shape.Size), at = Vec(shape.At);
        if (shape.Flat)
        {
            int[] r = _file.Textures[shape.Tex];
            Vector3 h = size / 2;
            Quad(output, at + new Vector3(-h.X, 0, -h.Z), at + new Vector3(-h.X, 0, h.Z), at + new Vector3(h.X, 0, h.Z), at + new Vector3(h.X, 0, -h.Z), Vector3.UnitY, r);
            return;
        }
        Matrix4x4 turn = Poser.Turn(Vec(shape.Rot));
        // Right, up and outward direction of each side, seen from outside.
        ReadOnlySpan<(Vector3 U, Vector3 V, Vector3 N, string? Picture)> sides =
        [
            (Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, shape.Front), (-Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ, shape.Back),
            (-Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX, null), (Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX, null),
            (Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY, shape.Top), (Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitY, null),
        ];
        int n = Math.Max(1, shape.Seg);
        foreach (var side in sides)
        {
            int[] region = _file.Textures[side.Picture ?? shape.Tex];
            float wide = Vector3.Dot(Vector3.Abs(side.U), size), tall = Vector3.Dot(Vector3.Abs(side.V), size);
            // A material keeps one texel size everywhere; a picture fills its side.
            float tw = region[2], th = region[3], tx = region[0], ty = region[1];
            if (side.Picture is null)
            {
                float w = MathF.Min(tw, MathF.Max(1, MathF.Round(wide * TexelsPerUnit))), h = MathF.Min(th, MathF.Max(1, MathF.Round(tall * TexelsPerUnit)));
                tx += MathF.Floor((tw - w) / 2); ty += MathF.Floor((th - h) / 2);
                (tw, th) = (w, h);
            }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    Vertex a = Point(i, j), b = Point(i + 1, j), c = Point(i + 1, j + 1), d = Point(i, j + 1);
                    output.Add(a); output.Add(b); output.Add(c);
                    output.Add(a); output.Add(c); output.Add(d);
                }

            Vertex Point(int i, int j)
            {
                float u = (float)i / n, v = (float)j / n;
                Vector3 cube = side.U * (u * 2 - 1) + side.V * (v * 2 - 1) + side.N;
                Vector3 normal = side.N, p = cube;
                if (shape.Round > 0)
                {
                    float flat = 1 - shape.Round;
                    Vector3 inner = Vector3.Clamp(cube, new Vector3(-flat), new Vector3(flat));
                    Vector3 way = Vector3.Normalize(cube - inner);
                    p = inner + way * shape.Round;
                    normal = Vector3.Normalize(way / size);
                }
                Vector3 position = p * size / 2;
                if (shape.Taper != 1)
                {
                    float narrow = 1 + (shape.Taper - 1) * (p.Y + 1) / 2;
                    position.X *= narrow;
                    position.Z *= narrow;
                    float slope = (1 - shape.Taper) * (size.X + size.Z) / 4 / size.Y;
                    normal = Vector3.Normalize(normal + new Vector3(0, slope * MathF.Sqrt(normal.X * normal.X + normal.Z * normal.Z), 0));
                }
                return new Vertex(Vector3.Transform(position, turn) + at, Vector3.TransformNormal(normal, turn),
                    new Vector2(tx + 0.02f + u * (tw - 0.04f), ty + 0.02f + (1 - v) * (th - 0.04f)) / _textureSize);
            }
        }
    }

    private void Quad(List<Vertex> output, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int[] r)
    {
        const float e = 0.02f;
        Vertex V(Vector3 p, float u, float v) => new(p, normal, new Vector2(r[0] + e + u * (r[2] - 2 * e), r[1] + e + v * (r[3] - 2 * e)) / _textureSize);
        Vertex va = V(a, 0, 0), vb = V(b, 0, 1), vc = V(c, 1, 1), vd = V(d, 1, 0);
        output.Add(va); output.Add(vb); output.Add(vc); output.Add(va); output.Add(vc); output.Add(vd);
    }

    public void Dispose()
    {
        foreach (MeshBatch batch in _batches) batch.Dispose();
        Raylib.UnloadTexture(Texture);
    }
}
