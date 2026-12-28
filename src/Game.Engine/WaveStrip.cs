using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;

namespace Game.Engine;

/// <summary>A strip on the floor along which waves of light run: a handful of triangles sent anew each frame, blended over the ground that is already drawn.</summary>
public sealed unsafe class WaveStrip : IDisposable
{
    public const int Points = 32;
    private const int Float = 0x1406;

    /// <param name="Way">The side, from -1 to 1, and the place along the strip, one unit for each wave.</param>
    /// <param name="Show">How strong it is there.</param>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Corner(Vector3 At, Vector2 Way, float Show);

    private readonly Corner[] _corners = new Corner[(Points - 1) * 6];
    private readonly Shader _shader = Shaders.Load(Shaders.WaveVertex, Shaders.WaveFragment);
    private readonly int _view;
    private readonly uint _array, _buffer;
    private int _count;

    public WaveStrip()
    {
        _view = Raylib.GetShaderLocation(_shader, "uView");
        _array = Rlgl.LoadVertexArray();
        Rlgl.EnableVertexArray(_array);
        _buffer = Rlgl.LoadVertexBuffer(null, _corners.Length * sizeof(Corner), true);
        int offset = 0;
        foreach ((string name, int size) in ((string, int)[])[("vertexPosition", 3), ("vertexTexCoord", 2), ("show", 1)])
        {
            int location = Raylib.GetShaderLocationAttrib(_shader, name);
            if (location >= 0)
            {
                Rlgl.SetVertexAttribute((uint)location, size, Float, false, sizeof(Corner), offset);
                Rlgl.EnableVertexAttribute((uint)location);
            }
            offset += size * sizeof(float);
        }
        Rlgl.DisableVertexArray();
    }

    /// <summary>Lays the strip for this frame. Fewer than two points take it away.</summary>
    /// <param name="points">Place on the floor, place along the strip in waves, and how strong it is there.</param>
    public void Lay(ReadOnlySpan<Vector4> points, float half, float high)
    {
        _count = 0;
        Corner left = default, right = default;
        for (int i = 0; i < Math.Min(points.Length, Points) && points.Length > 1; i++)
        {
            Vector4 p = points[i], a = points[Math.Max(0, i - 1)], b = points[Math.Min(points.Length - 1, i + 1)];
            Vector2 way = new(b.X - a.X, b.Y - a.Y);
            way = way.LengthSquared() > 0.0001f ? Vector2.Normalize(way) * half : new Vector2(half, 0);
            Corner l = new(new Vector3(p.X + way.Y, high, p.Y - way.X), new Vector2(-1, p.Z), p.W), r = new(new Vector3(p.X - way.Y, high, p.Y + way.X), new Vector2(1, p.Z), p.W);
            if (i > 0)
            {
                _corners[_count++] = left; _corners[_count++] = right; _corners[_count++] = r;
                _corners[_count++] = left; _corners[_count++] = r; _corners[_count++] = l;
            }
            (left, right) = (l, r);
        }
    }

    /// <summary>Over what the camera sees so far, behind whatever stands before it. The glow stored in the picture stays as it is.</summary>
    public void Draw(Vector4[] view)
    {
        if (_count == 0) return;
        fixed (Corner* data = _corners) Rlgl.UpdateVertexBuffer(_buffer, data, _count * sizeof(Corner), 0);
        Raylib.SetShaderValueV(_shader, _view, view, ShaderUniformDataType.Vec4, 4);
        Rlgl.SetBlendFactorsSeparate(Rlgl.SRC_ALPHA, Rlgl.ONE_MINUS_SRC_ALPHA, Rlgl.ZERO, Rlgl.ONE, Rlgl.FUNC_ADD, Rlgl.FUNC_ADD);
        Rlgl.SetBlendMode(BlendMode.CustomSeparate);
        Rlgl.EnableColorBlend();
        Rlgl.DisableDepthMask();
        Rlgl.DisableBackfaceCulling();
        Rlgl.EnableShader(_shader.Id);
        Rlgl.EnableVertexArray(_array);
        Rlgl.DrawVertexArray(0, _count);
        Rlgl.DisableVertexArray();
        Rlgl.DisableShader();
        Rlgl.EnableBackfaceCulling();
        Rlgl.EnableDepthMask();
        Rlgl.SetBlendMode(BlendMode.Alpha);
    }

    public void Dispose()
    {
        Rlgl.UnloadVertexArray(_array);
        Rlgl.UnloadVertexBuffer(_buffer);
        Raylib.UnloadShader(_shader);
    }
}
