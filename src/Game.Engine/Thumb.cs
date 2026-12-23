using System.Numerics;
using Game.Core;

namespace Game.Engine;

/// <summary>
/// One thumb anywhere on the glass, without a stick: sliding chooses the way, a tap stops or goes on, two taps roll.
/// The hero keeps going when the thumb lifts.
/// </summary>
public sealed class Thumb
{
    private Vector2 _trail;
    private float _fast, _fastSide, _travel;
    private bool _started, _turned, _before;
    private double _tapAt = -9;

    public bool Running { get; private set; }

    /// <summary>With the camera above: the way to go, on the screen and in the world.</summary>
    public Vector2 Heading { get; set; } = Vector2.UnitX;

    /// <summary>A new run: the hero waits for the first touch.</summary>
    public void Reset(Vector2 facing) => (Running, _started, Heading, _tapAt) = (false, false, facing, -9);

    public void Stop() => Running = false;

    /// <summary>The thumb came down.</summary>
    public void Touch() => (_trail, _fast, _fastSide, _travel, _turned) = (Vector2.Zero, 0, 0, 0, false);

    /// <summary>A short touch. True when it is the second of two, which rolls and leaves the hero going or standing as before.</summary>
    public bool Tap(double now, float within)
    {
        _started = true;
        if (now - _tapAt <= within)
        {
            (Running, _tapAt) = (_before, -9);
            return true;
        }
        (_before, _tapAt) = (Running, now);
        Running = !Running;
        return false;
    }

    /// <summary>Camera above: the hero goes where the thumb last went. The start of the slide trails behind it, so turning back is always near.</summary>
    public void Steer(Vector2 by, Controls c)
    {
        if (by == Vector2.Zero) return;
        _trail += by;
        float length = _trail.Length();
        if (length < c.SlideStart) return;
        if (length > c.SlideLeash) _trail *= c.SlideLeash / length;
        Heading = Vector2.Normalize(_trail);
        Running = _started = true;
    }

    /// <summary>Camera behind: degrees to turn for a slide to the side. A quick slide down asks once for a half turn.</summary>
    public float Turn(Vector2 by, float seconds, Controls c, out bool around)
    {
        _travel += by.Length();
        // Only the first slide starts the hero; after a tap to stop, sliding just looks around.
        if (!_started && _travel >= c.SlideStart) Running = _started = true;
        float keep = MathF.Exp(-seconds / c.FlickSeconds);
        (_fast, _fastSide) = (_fast * keep + by.Y, _fastSide * keep + MathF.Abs(by.X));
        around = !_turned && _fast >= c.FlickPixels && _fast > 2 * _fastSide;
        _turned |= around;
        return by.X * c.TurnPerPixel;
    }
}
