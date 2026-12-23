namespace Game.Engine;

/// <summary>Holds a pose between animation frames, while places and turns keep moving at every drawn frame.</summary>
public static class AnimationClock
{
    /// <summary>The moment of the animation frame on show. A step of 0 follows the time exactly.</summary>
    public static float Hold(float seconds, float step) => step <= 0 ? seconds : MathF.Floor(seconds / step + 0.001f) * step;

    public static int Tick(float seconds, float step) => step <= 0 ? 0 : (int)MathF.Floor(seconds / step + 0.001f);
}

/// <summary>What the page should draw by. Chrome on Android holds the first to 60 a second, the second follows the screen, and the third waits for nothing.</summary>
public enum ClockKind { Page, Screen, Free }

/// <summary>Decides which calls of the page draw a frame. It may call more often than the chosen rate.</summary>
public sealed class FramePacer
{
    /// <summary>Two of the choices: as fast as the device goes, and as often as the screen shows a new picture.</summary>
    public const int Unlimited = 0, Auto = -1;
    /// <summary>The choices offered in the options.</summary>
    public static readonly int[] Choices = [30, 60, 120, 144, Auto, Unlimited];
    private double _next = double.NegativeInfinity;

    /// <summary>The most frames per second a choice allows.</summary>
    public static int Limit(int choice, int refresh) => choice switch { Unlimited => int.MaxValue, Auto => refresh, _ => choice };

    public static int After(int choice) => Choices[(Array.IndexOf(Choices, choice) + 1) % Choices.Length];

    /// <summary>The lightest clock that reaches a choice on this screen.</summary>
    public static ClockKind Clock(int choice, int refresh) => choice switch
    {
        Unlimited => ClockKind.Free,
        Auto => ClockKind.Screen,
        <= 60 => ClockKind.Page,
        _ => choice <= refresh * 1.03f ? ClockKind.Screen : ClockKind.Free,
    };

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
