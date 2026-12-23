using System.Numerics;

namespace Game.Engine;

/// <summary>
/// Hands out a movement a little late and without jerks: it starts slowly, catches up and settles without going past the end.
/// A critically damped spring, solved exactly, so it feels the same at any frame rate.
/// </summary>
public sealed class Glide
{
    private const float Enough = 0.002f;
    private Vector2 _left, _speed;

    /// <summary>What was asked for and not handed out yet.</summary>
    public Vector2 Left => _left;

    public void Add(Vector2 by) => _left += by;

    public void Stop() => _left = _speed = Vector2.Zero;

    /// <param name="delay">Seconds it stays behind a steady movement; 0 follows at once.</param>
    /// <returns>How much to move now.</returns>
    public Vector2 Step(float seconds, float delay)
    {
        Vector2 before = _left;
        if (delay <= 0 || _left.Length() < Enough && _speed.Length() < Enough) { Stop(); return before; }
        float pull = 2 / delay, fade = MathF.Exp(-pull * seconds);
        Vector2 push = (_speed + pull * _left) * seconds;
        _left = (_left + push) * fade;
        _speed = (_speed - pull * push) * fade;
        return before - _left;
    }
}
