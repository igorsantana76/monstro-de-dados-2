using System.Numerics;
using Game.Core;

namespace Game.Engine;

/// <summary>
/// One thumb anywhere on the glass, without a stick: the hero walks while it is down, sliding chooses the way, two taps roll.
/// </summary>
public sealed class Thumb
{
    private Vector2 _trail;
    private float _travel;
    private bool _second, _button;
    private double _downAt, _tapAt = -9;

    public bool Running { get; private set; }

    /// <summary>The way to go, on the screen and in the world.</summary>
    public Vector2 Heading { get; private set; } = Vector2.UnitX;

    /// <summary>How far from the middle of a stick the thumb would be, from 0 to 1 each way.</summary>
    public Vector2 Lean(Controls c) => _trail / MathF.Max(c.SlideLeash, _trail.Length());

    public void Reset(Vector2 facing) => (Running, Heading, _tapAt) = (false, facing, -9);

    /// <summary>The thumb came down. True when a tap came just before, which rolls; the thumb may stay to go on after it.</summary>
    /// <param name="button">It came down on a button, so only a slide makes the hero walk.</param>
    public bool Touch(double now, Controls c, bool button)
    {
        _second = !button && now - _tapAt <= c.DoubleTapSeconds;
        (_trail, _travel, _button) = (Vector2.Zero, 0, button);
        (Running, _downAt, _tapAt) = (false, now, -9);
        return _second;
    }

    /// <summary>A short touch, the first of two unless it already was the second.</summary>
    public void Tap(double now) => _tapAt = _second ? -9 : now;

    /// <summary>After the slides of the frame: a thumb that stays still walks too, a little later, so that a tap does not.</summary>
    public void Hold(bool down, double now, Controls c) =>
        Running = down && (Running || _travel >= c.SlideStart || !_button && now - _downAt >= c.HoldSeconds);

    /// <summary>The hero was led another way: the thumb goes on from there.</summary>
    public void Lead(Vector2 way, Controls c) => (Heading, _trail) = (way, way * c.SlideLeash);

    /// <summary>The hero goes where the thumb last went. The start of the slide trails behind it, so turning back is always near.</summary>
    public void Steer(Vector2 by, Controls c)
    {
        if (by == Vector2.Zero) return;
        _trail += by;
        float length = _trail.Length();
        if (length < c.SlideStart) return;
        _travel = c.SlideStart;
        if (length > c.SlideLeash) _trail *= c.SlideLeash / length;
        Heading = Vector2.Normalize(_trail);
    }
}
