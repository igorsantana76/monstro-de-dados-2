using System.Text.Json.Serialization;

namespace ModelGen;

/// <summary>A rounded box: the only primitive. Round 0 is a crate, 1 a ball; Taper narrows the top.</summary>
internal sealed class Shape
{
    [JsonPropertyName("size")] public float[] Size { get; set; } = [];
    [JsonPropertyName("at")] public float[] At { get; set; } = [0, 0, 0];
    [JsonPropertyName("rot")] public float[] Rot { get; set; } = [0, 0, 0];
    [JsonPropertyName("round")] public float Round { get; set; }
    [JsonPropertyName("taper")] public float Taper { get; set; } = 1;
    [JsonPropertyName("seg")] public int Seg { get; set; }
    [JsonPropertyName("tex")] public string Tex { get; set; } = "";
    [JsonPropertyName("front")] public string? Front { get; set; }
    [JsonPropertyName("back")] public string? Back { get; set; }
    [JsonPropertyName("top")] public string? Top { get; set; }
    /// <summary>Only the upward face, for floors.</summary>
    [JsonPropertyName("flat")] public bool Flat { get; set; }
}

/// <summary>A bone with the shapes that move with it. Pivot is relative to the parent's pivot.</summary>
internal sealed class Part(Sheet sheet)
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("parent")] public int Parent { get; set; } = -1;
    [JsonPropertyName("pivot")] public float[] Pivot { get; set; } = [0, 0, 0];
    [JsonPropertyName("shapes")] public List<Shape> Shapes { get; } = [];
    [JsonIgnore] public float Scale = 1;
    /// <summary>Fewer facets, for bodies that show up by the hundred.</summary>
    [JsonIgnore] public bool Light;

    /// <summary>Rounder, for the few bodies that are looked at closely.</summary>
    [JsonIgnore] public bool Fine;

    /// <param name="tex">A material ("pattern:ramp").</param>
    /// <param name="front">A picture for the face that looks forward.</param>
    public Part Box(string tex, float w, float h, float d, float x = 0, float y = 0, float z = 0, float round = 0, float taper = 1,
        float rx = 0, float ry = 0, float rz = 0, string? front = null, string? top = null, int seg = 0, string? back = null)
    {
        tex = Ramps.Cloth(tex);
        sheet.Material(tex);
        float big = MathF.Max(w, MathF.Max(h, d)) * Scale;
        Shapes.Add(new Shape
        {
            Size = [w * Scale, h * Scale, d * Scale], At = [x * Scale, y * Scale, z * Scale], Rot = [rx, ry, rz], Round = round, Taper = taper,
            Tex = tex, Front = front, Back = back, Top = top,
            // Small balls need fewer facets.
            Seg = seg > 0 ? seg : round <= 0 ? 1 : Light ? (big < 3 ? 1 : big < 9 ? 2 : 3) : (big < 4 ? 2 : big < 18 ? 3 : 4) + (Fine ? big < 4 ? 1 : 3 : 0),
        });
        return this;
    }

    public Part Ball(string tex, float size, float x = 0, float y = 0, float z = 0, string? front = null) =>
        Box(tex, size, size, size, x, y, z, 1, front: front);
}

internal sealed class Rig(Sheet sheet, float scale = 1, bool light = false, bool fine = false)
{
    [JsonPropertyName("parts")] public List<Part> Parts { get; } = [];
    /// <summary>Which animation plays for each action.</summary>
    [JsonPropertyName("clips")] public Dictionary<string, string> Clips { get; } = [];

    /// <summary>Bones that the body wearing this goes without.</summary>
    [JsonPropertyName("hides")] public string[]? Hides { get; set; }

    public Part Bone(string name, string? parent, float x, float y, float z)
    {
        int index = parent is null ? -1 : Parts.FindIndex(p => p.Name == parent);
        if (parent is not null && index < 0) throw new InvalidOperationException($"no bone {parent}");
        var part = new Part(sheet) { Name = name, Parent = index, Pivot = [x * scale, y * scale, z * scale], Scale = scale, Light = light, Fine = fine };
        Parts.Add(part);
        return part;
    }

    public Rig Clip(string action, string clip) { Clips[action] = clip; return this; }
}

/// <summary>Keyframes per bone. Times run from 0 to 1 over the clip; the game fills in every frame between them.</summary>
internal sealed class Clip(float seconds, bool loop)
{
    [JsonPropertyName("seconds")] public float Seconds { get; } = seconds;
    [JsonPropertyName("loop")] public bool Loop { get; } = loop;
    [JsonPropertyName("tracks")] public Dictionary<string, Track> Tracks { get; } = [];

    public sealed class Track
    {
        /// <summary>Each key is [time, x, y, z]: degrees, units and factors.</summary>
        [JsonPropertyName("turn")] public float[][]? Turn { get; set; }
        [JsonPropertyName("move")] public float[][]? Move { get; set; }
        [JsonPropertyName("size")] public float[][]? Size { get; set; }
    }

    private Track Of(string bone) => Tracks.TryGetValue(bone, out Track? t) ? t : Tracks[bone] = new Track();
    private static float[][] Keys((float T, float X, float Y, float Z)[] keys) => [.. keys.Select(k => new[] { k.T, k.X, k.Y, k.Z })];

    public Clip Turn(string bone, params (float, float, float, float)[] keys) { Of(bone).Turn = Keys(keys); return this; }
    public Clip Move(string bone, params (float, float, float, float)[] keys) { Of(bone).Move = Keys(keys); return this; }
    public Clip Size(string bone, params (float, float, float, float)[] keys) { Of(bone).Size = Keys(keys); return this; }

    /// <summary>There and back again: -a, a, -a around one axis.</summary>
    public Clip Swing(string bone, char axis, float amount, float phase = 0, float rest = 0)
    {
        const int n = 4;
        var keys = new (float, float, float, float)[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float v = rest + amount * MathF.Cos((i / (float)n + phase) * MathF.Tau);
            keys[i] = (i / (float)n, axis == 'x' ? v : 0, axis == 'y' ? v : 0, axis == 'z' ? v : 0);
        }
        Track t = Of(bone);
        t.Turn = t.Turn is null ? Keys(keys) : [.. t.Turn.Zip(Keys(keys), (a, b) => new[] { a[0], a[1] + b[1], a[2] + b[2], a[3] + b[3] })];
        return this;
    }

    /// <summary>Up and down, <paramref name="times"/> per loop.</summary>
    public Clip Bob(string bone, float amount, int times = 1, float phase = 0, float rest = 0)
    {
        int n = 4 * times;
        Of(bone).Move = Keys([.. Enumerable.Range(0, n + 1).Select(i => (i / (float)n, 0f, rest + amount * MathF.Sin((i / 4f + phase) * MathF.Tau), 0f))]);
        return this;
    }

    public Clip Spin(string bone, char axis, float turns = 1)
    {
        float full = 360 * turns;
        Of(bone).Turn = Keys([(0, 0, 0, 0), (1, axis == 'x' ? full : 0, axis == 'y' ? full : 0, axis == 'z' ? full : 0)]);
        return this;
    }

    /// <summary>Breathing: wider as it gets shorter.</summary>
    public Clip Breathe(string bone, float amount, int times = 1)
    {
        int n = 4 * times;
        Of(bone).Size = Keys([.. Enumerable.Range(0, n + 1).Select(i =>
        {
            float v = amount * MathF.Sin(i / 4f * MathF.Tau);
            return (i / (float)n, 1 - v * 0.6f, 1 + v, 1 - v * 0.6f);
        })]);
        return this;
    }
}
