namespace Game.Engine;

/// <summary>
/// The size of the 3D scene, as a percentage of the window's own pixels per side. The panel and its text are not affected.
/// With a target of frames per second it goes down to hold the target, and back up to the chosen size when there is room.
/// </summary>
public sealed class SceneScale
{
    /// <summary>The sizes offered in the options. The smallest is the least the game ever uses.</summary>
    public static readonly int[] Steps = [25, 50, 75, 100, 200];
    /// <summary>The frame rates to hold; <see cref="Off"/> keeps the chosen size.</summary>
    public static readonly int[] Targets = [Off, 30, 40, 60, 120];
    public const int Off = 0;
    private const float Window = 2, Worthwhile = 1.08f, Hidden = 1, LongestWait = 300;

    private enum Trial { None, Lower, Higher }

    private int _chosen = -1, _target, _slow, _frames, _step;
    private PixelViewport _view;
    private float _elapsed, _rest, _before, _good, _wait;
    private Trial _trial;

    /// <summary>The size in use.</summary>
    public int Percent => Steps[_step];

    public static int After(int[] choices, int current) => choices[(Array.IndexOf(choices, current) + 1) % choices.Length];

    /// <summary>The target in use: the wish, or the nearest below it that the screen can show.</summary>
    public static int Target(int wish, int refresh) => wish <= Off ? Off : Targets.LastOrDefault(t => t != Off && t <= wish && t <= refresh * 1.03f, Targets[1]);

    /// <summary>The next target of the options, never above what the screen shows.</summary>
    public static int TargetAfter(int current, int refresh)
    {
        int next = After(Targets, current);
        return Target(next, refresh) == next ? next : Off;
    }

    /// <summary>The largest size with at most this many pixels, up to one to one.</summary>
    public static int ForBudget(in PixelViewport view, int pixels)
    {
        long whole = (long)view.Width * view.Scale * view.Height * view.Scale;
        return Steps.LastOrDefault(s => s <= 100 && whole * s * s / 10_000 <= pixels, Steps[0]);
    }

    /// <summary>Call once per drawn frame.</summary>
    /// <param name="chosen">One of <see cref="Steps"/>, the most the scene may be.</param>
    /// <param name="patience">Seconds at the target before it tries a larger scene. A try that fails doubles the wait.</param>
    public void Update(int chosen, int target, in PixelViewport view, float patience, float seconds)
    {
        if (chosen != _chosen || target != _target || view != _view)
        {
            (_chosen, _target, _view) = (chosen, target, view);
            _step = Math.Max(0, Array.IndexOf(Steps, chosen));
            (_slow, _good, _wait, _trial) = (0, 0, patience, Trial.None);
            Rest(Window); // a new size stutters at first
            return;
        }
        // A long pause is a hidden page or a load, not a slow scene.
        if (target == Off || seconds > Hidden) return;
        if (_rest > 0) { _rest -= seconds; return; }
        _elapsed += seconds;
        _frames++;
        if (_elapsed < Window) return;
        float rate = _frames / _elapsed;
        bool slow = rate < target * 0.92f;
        (_elapsed, _frames) = (0, 0);

        Trial trial = _trial;
        _trial = Trial.None;
        if (trial == Trial.Higher && slow || trial == Trial.Lower && rate < _before * Worthwhile)
        {
            // Too heavy, or no faster with fewer pixels because something else is the limit: go back.
            _step += trial == Trial.Higher ? -1 : 1;
            _wait = MathF.Min(_wait * 2, LongestWait);
            (_good, _slow) = (0, 0);
            Rest(trial == Trial.Higher ? 0.5f : 30);
            return;
        }
        if (slow)
        {
            _good = 0;
            if (++_slow < 2 || _step == 0) return;
            (_before, _slow) = (rate, 0);
            Try(Trial.Lower);
        }
        else
        {
            _slow = 0;
            _good += Window;
            if (_good < _wait || Percent >= chosen) return;
            _good = 0;
            Try(Trial.Higher);
        }
    }

    private void Try(Trial trial)
    {
        _trial = trial;
        _step += trial == Trial.Higher ? 1 : -1;
        Rest(0.5f);
    }

    private void Rest(float seconds) => (_rest, _elapsed, _frames) = (seconds, 0, 0);
}

/// <summary>Finds out how often the screen refreshes, from the moments when the browser asks for a frame.</summary>
public sealed class RefreshMeter
{
    private static readonly int[] Known = [30, 60, 75, 90, 100, 120, 144, 165, 180, 240];
    private readonly double[] _gaps = new double[31];
    private double _last = double.NaN;
    private int _count;

    /// <summary>Refreshes per second. A busy page only looks slower, so the fastest steady pace seen wins.</summary>
    public int Rate { get; private set; } = 60;
    private bool _measured;

    public void Tick(double now)
    {
        double gap = now - _last;
        _last = now;
        if (double.IsNaN(gap) || gap <= 0) return;
        _gaps[_count++] = gap;
        if (_count < _gaps.Length) return;
        _count = 0;
        Array.Sort(_gaps);
        double rate = 1 / _gaps[_gaps.Length / 2];
        int seen = Known.MinBy(k => Math.Abs(k - rate));
        if (Math.Abs(seen - rate) > seen * 0.06) return;
        Rate = _measured ? Math.Max(Rate, seen) : Math.Max(seen, 60);
        _measured = true;
    }
}
