namespace Game.Engine;

/// <summary>Holds a pose between animation frames, while places and turns keep moving at every drawn frame.</summary>
public static class AnimationClock
{
    /// <summary>The moment of the animation frame on show. A step of 0 follows the time exactly.</summary>
    public static float Hold(float seconds, float step) => step <= 0 ? seconds : MathF.Floor(seconds / step + 0.001f) * step;

    public static int Tick(float seconds, float step) => step <= 0 ? 0 : (int)MathF.Floor(seconds / step + 0.001f);
}

/// <summary>
/// What the page should draw by. The first is the usual one (decision 84). Chrome on Android holds it to 60 a second, so there the second, which follows
/// the screen, is for whoever asks for more, or for 40. The third waits for nothing.
/// </summary>
public enum ClockKind { Page, Screen, Free }

/// <summary>Decides which calls of the page draw a frame. It may call more often than the chosen rate.</summary>
public sealed class FramePacer
{
    /// <summary>Two of the choices: as fast as the device goes, and as often as the screen shows a new picture.</summary>
    public const int Unlimited = 0, Screen = -1;
    private const int FastScreen = 115; // from here on 40 a second falls on a whole number of refreshes
    private double _next = double.NegativeInfinity;

    /// <summary>The choices offered in the options, on a screen that refreshes this often.</summary>
    public static int[] Choices(int refresh) => refresh >= FastScreen ? [30, 40, 60, 120, Screen, Unlimited] : [30, 60, 120, Screen, Unlimited];

    /// <summary>What each kind of device starts with (asked for by Igor).</summary>
    public static int Default(bool touch) => touch ? 60 : Screen;

    /// <summary>The most frames per second a choice allows.</summary>
    public static int Limit(int choice, int refresh) => choice switch { Unlimited => int.MaxValue, Screen => refresh, _ => choice };

    public static int After(int choice, int refresh)
    {
        int[] all = Choices(refresh);
        return all[(Array.IndexOf(all, choice) + 1) % all.Length];
    }

    /// <summary>Whether a browser that holds the page's clock to 60 needs the clock of the screen for this choice. It must be known before the game opens.</summary>
    public static bool NeedsScreen(int choice) => choice is Unlimited or Screen or 40 or > 60;

    /// <param name="ready">The browser holds the page's clock back, and the canvas was handed over when the game opened.</param>
    public static ClockKind Clock(int choice, bool ready) => choice == Unlimited ? ClockKind.Free : ready && NeedsScreen(choice) ? ClockKind.Screen : ClockKind.Page;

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

/// <summary>
/// Watches the two clocks that are not the usual one. When a run is slower with one of them than the usual clock could be, the usual one is tried for a
/// while, and the better of the two stays.
/// </summary>
public sealed class ClockGuard
{
    private const float Window = 4, Settle = 0.5f, Wait = 60, Slow = 0.92f, Better = 1.1f;
    private float _rest = Settle, _seconds, _rate;
    private int _frames;

    /// <summary>The usual clock is being tried, whatever was chosen.</summary>
    public bool Trying { get; private set; }

    public void Reset() => (Trying, _rest, _seconds, _frames) = (false, Settle, 0, 0);

    /// <summary>Call once per frame of a run drawn by another clock, or while <see cref="Trying"/>. True when the usual clock proved better.</summary>
    /// <param name="goal">The frames per second that the usual clock would give at best.</param>
    public bool Update(float seconds, float goal)
    {
        if (seconds > 1) { (_seconds, _frames) = (0, 0); return false; } // the page was away
        if (_rest > 0) { _rest -= seconds; return false; }
        _seconds += seconds;
        _frames++;
        if (_seconds < Window) return false;
        float rate = _frames / _seconds;
        (_seconds, _frames, _rest) = (0, 0, Settle);
        if (Trying)
        {
            Trying = false;
            _rest = Wait;
            return rate > _rate * Better;
        }
        if (rate < goal * Slow) (Trying, _rate) = (true, rate);
        return false;
    }
}
