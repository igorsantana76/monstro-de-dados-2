using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Game.Engine;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct Vertex(Vector3 Position, Vector3 Normal, Vector2 Uv);

/// <summary>One copy of a mesh: three rows of its matrix, a tint and the look (flash, light, opacity).</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Instance
{
    public Vector4 X, Y, Z;
    public uint Tint, Look;
}

/// <summary>A mesh and everything that wants to be drawn with it this frame, sent to the GPU in one call.</summary>
public sealed unsafe class MeshBatch : IDisposable
{
    private const int Float = 0x1406, UnsignedByte = 0x1401;
    private readonly int _vertices;
    private readonly uint _array, _mesh;
    private uint _copies;
    private int _capacity;
    private Instance[] _instances = new Instance[4];
    private int[]? _locations;
    public int Count { get; private set; }
    public int Triangles => _vertices / 3 * Count;
    public bool Shadow { get; }

    public MeshBatch(Vertex[] vertices, bool shadow)
    {
        Shadow = shadow;
        _vertices = vertices.Length;
        _array = Rlgl.LoadVertexArray();
        Rlgl.EnableVertexArray(_array);
        fixed (Vertex* data = vertices) _mesh = Rlgl.LoadVertexBuffer(data, vertices.Length * sizeof(Vertex), false);
        Rlgl.DisableVertexArray();
    }

    public void Add(in Matrix4x4 m, uint tint, uint look)
    {
        if (Count == _instances.Length) Array.Resize(ref _instances, Count * 2);
        ref Instance i = ref _instances[Count++];
        WriteMatrix(ref i, in m);
        i.Tint = tint;
        i.Look = look;
    }

    /// <summary>Reserves a place on the main thread; a worker writes its matrix later.</summary>
    public int Reserve(uint tint, uint look)
    {
        if (Count == _instances.Length) Array.Resize(ref _instances, Count * 2);
        int at = Count++;
        ref Instance i = ref _instances[at];
        i.Tint = tint;
        i.Look = look;
        return at;
    }

    /// <summary>Writes only the matrix of a place already reserved (workers write different indices).</summary>
    public void SetMatrix(int index, in Matrix4x4 m)
    {
        ref Instance i = ref _instances[index];
        WriteMatrix(ref i, in m);
    }

    private static void WriteMatrix(ref Instance i, in Matrix4x4 m)
    {
        i.X = new Vector4(m.M11, m.M21, m.M31, m.M41);
        i.Y = new Vector4(m.M12, m.M22, m.M32, m.M42);
        i.Z = new Vector4(m.M13, m.M23, m.M33, m.M43);
    }

    public void Clear() => Count = 0;

    /// <summary>Sends this frame's copies to the GPU; both passes then draw them.</summary>
    public void Upload(int[] locations)
    {
        if (Count == 0) return;
        if (Count > _capacity)
        {
            if (_copies != 0) Rlgl.UnloadVertexBuffer(_copies);
            _capacity = Math.Max(8, _instances.Length);
            Rlgl.EnableVertexArray(_array);
            _copies = Rlgl.LoadVertexBuffer(null, _capacity * sizeof(Instance), true);
            Layout(locations);
            Rlgl.DisableVertexArray();
        }
        fixed (Instance* data = _instances) Rlgl.UpdateVertexBuffer(_copies, data, Count * sizeof(Instance), 0);
    }

    private void Layout(int[] locations)
    {
        _locations = locations;
        Rlgl.EnableVertexBuffer(_mesh);
        Attribute(0, 3, Float, false, sizeof(Vertex), 0, 0);
        Attribute(1, 3, Float, false, sizeof(Vertex), 12, 0);
        Attribute(2, 2, Float, false, sizeof(Vertex), 24, 0);
        Rlgl.EnableVertexBuffer(_copies);
        for (int k = 0; k < 3; k++) Attribute(3 + k, 4, Float, false, sizeof(Instance), 16 * k, 1);
        Attribute(6, 4, UnsignedByte, true, sizeof(Instance), 48, 1);
        Attribute(7, 4, UnsignedByte, true, sizeof(Instance), 52, 1);
        Rlgl.DisableVertexBuffer();
    }

    private void Attribute(int index, int count, int type, bool normalized, int stride, int offset, int divisor)
    {
        int location = _locations![index];
        if (location < 0) return;
        Rlgl.SetVertexAttribute((uint)location, count, type, normalized, stride, offset);
        Rlgl.EnableVertexAttribute((uint)location);
        Rlgl.SetVertexAttributeDivisor((uint)location, divisor);
    }

    public void Draw()
    {
        if (Count == 0) return;
        Rlgl.EnableVertexArray(_array);
        Rlgl.DrawVertexArrayInstanced(0, _vertices, Count);
    }

    public void Dispose()
    {
        Rlgl.UnloadVertexArray(_array);
        Rlgl.UnloadVertexBuffer(_mesh);
        if (_copies != 0) Rlgl.UnloadVertexBuffer(_copies);
    }
}
