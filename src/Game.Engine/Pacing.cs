namespace Game.Engine;

/// <summary>Holds a pose between animation frames, while places and turns keep moving at every drawn frame.</summary>
public static class AnimationClock
{
    /// <summary>The moment of the animation frame on show. A step of 0 follows the time exactly.</summary>
    public static float Hold(float seconds, float step) => step <= 0 ? seconds : MathF.Floor(seconds / step + 0.001f) * step;

    public static int Tick(float seconds, float step) => step <= 0 ? 0 : (int)MathF.Floor(seconds / step + 0.001f);
}

/// <summary>Decides which screen refreshes draw a frame. The browser calls at the pace of the screen, which we may not need.</summary>
public sealed class FramePacer
{
    public const int Fastest = 240;
    /// <summary>The choices offered in the options; 0 is as fast as the screen goes, up to <see cref="Fastest"/>.</summary>
    public static readonly int[] Choices = [30, 60, 120, 0];
    private double _next = double.NegativeInfinity;

    public static int Limit(int choice) => choice <= 0 ? Fastest : Math.Min(choice, Fastest);

    public static int After(int choice) => Choices[(Array.IndexOf(Choices, choice) + 1) % Choices.Length];

    public bool Due(double now, int limit)
    {
        double interval = 1.0 / limit;
        // Refreshes arrive a little early or late; a strict test would drop every other one.
        if (now + interval * 0.25 < _next) return false;
        _next = Math.Max(_next + interval, now);
        if (_next < now + interval * 0.25) _next = now + interval;
        return true;
    }
}
