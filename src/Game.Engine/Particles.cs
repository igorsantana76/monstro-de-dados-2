using System.Numerics;
using Raylib_cs;

namespace Game.Engine;

/// <summary>Little glowing cubes with gravity. They follow screen time, so they move on every refresh.</summary>
public sealed class Particles
{
    private struct Bit
    {
        public Vector3 At, Speed;
        public float Life, Duration, Size, Gravity, Spin;
        public Color Color;
    }

    private Bit[] _bits = [];
    private int _count;
    private uint _random = 2463534242;

    public void Clear() => _count = 0;

    public float Random(float from, float to)
    {
        _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
        return from + (to - from) * (_random & 0xFFFFFF) / 0xFFFFFF;
    }

    public void Limit(int most)
    {
        if (_bits.Length == most) return;
        Array.Resize(ref _bits, most);
        _count = Math.Min(_count, most);
    }

    public void Add(Vector3 at, Vector3 speed, Color color, float size, float seconds, float gravity = 160)
    {
        if (_count >= _bits.Length) return;
        _bits[_count++] = new Bit { At = at, Speed = speed, Color = color, Size = size, Life = seconds, Duration = seconds, Gravity = gravity, Spin = Random(-9, 9) };
    }

    public void Burst(Vector3 at, int count, float speed, Color color, float size = 2, float seconds = 0.6f, float gravity = 160)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Random(0, MathF.Tau), up = Random(0.2f, 1), out_ = MathF.Sqrt(1 - up * up * 0.8f);
            Add(at, new Vector3(MathF.Sin(a) * out_, up, MathF.Cos(a) * out_) * (speed * Random(0.45f, 1)), color, size * Random(0.6f, 1.2f), seconds * Random(0.6f, 1), gravity);
        }
    }

    public void Advance(float dt)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            ref Bit b = ref _bits[i];
            if ((b.Life -= dt) <= 0) { b = _bits[--_count]; continue; }
            b.Speed.Y -= b.Gravity * dt;
            b.At += b.Speed * dt;
            if (b.At.Y < b.Size / 2 && b.Speed.Y < 0) // bounce once or twice, then rest
            {
                b.At.Y = b.Size / 2;
                b.Speed = new Vector3(b.Speed.X * 0.6f, -b.Speed.Y * 0.35f, b.Speed.Z * 0.6f);
            }
        }
    }

    public void Draw(Stage stage)
    {
        for (int i = 0; i < _count; i++)
        {
            ref Bit b = ref _bits[i];
            float left = b.Life / b.Duration, size = b.Size * MathF.Min(1, left * 2.2f);
            stage.Cube(b.At, new Vector3(size), b.Color, 1, b.Spin * b.Life, b.Spin * b.Life * 0.7f);
        }
    }
}
