namespace Game.Engine;

/// <summary>
/// Chooses how many screen pixels, per side, make one pixel of the 3D scene. Always whole, so every scene pixel has the same
/// size. The panel and its text are not affected.
/// </summary>
public sealed class SceneScale
{
    public const int Auto = 0, Coarsest = 4;
    /// <summary>The frame rates the automatic choice can aim at.</summary>
    public static readonly int[] Targets = [30, 60, 120];
    private const float Window = 2, Worthwhile = 1.08f, Hidden = 1, LongestWait = 300;

    private enum Trial { None, Coarser, Finer }

    private int _choice = -1, _target, _budget, _slow, _frames;
    private PixelViewport _view;
    private float _density, _elapsed, _rest, _before, _good, _wait;
    private Trial _trial;

    /// <summary>True when a coarser scene is not possible or did not help: only a lower quality can.</summary>
    public bool Exhausted => _choice != Auto || Pixel >= _view.Scale || _helpless;
    private bool _helpless;

    /// <summary>Screen pixels per scene pixel now.</summary>
    public int Pixel { get; private set; } = 1;

    public static int Percent(int pixel) => (int)MathF.Round(100f / pixel);

    /// <summary>A scene pixel never gets bigger than a pixel of the panel.</summary>
    private static int Most(in PixelViewport view) => Math.Min(Coarsest, view.Scale);

    private static int Finest(in PixelViewport view, float density) => Math.Max(1, (int)MathF.Round(view.Scale / density));

    /// <summary>The next choice of the options: automatic, then from the finest to the coarsest.</summary>
    public static int After(int choice, in PixelViewport view) => choice >= Most(view) ? Auto : Math.Max(choice, 0) + 1;

    /// <summary>The target in use: the wish, or the nearest below it that the screen can show.</summary>
    public static int Target(int wish, int refresh) => Targets.LastOrDefault(t => t <= wish && t <= refresh * 1.03f, Targets[0]);

    /// <summary>The next target of the options, never above what the screen shows.</summary>
    public static int TargetAfter(int wish, int refresh)
    {
        int next = Targets.FirstOrDefault(t => t > Target(wish, refresh), Targets[0]);
        return Target(next, refresh) == next ? next : Targets[0];
    }

    /// <summary>Where the automatic choice starts: at most <paramref name="density"/> scene pixels per panel pixel and <paramref name="budget"/> in all.</summary>
    public static int Start(in PixelViewport view, float density, int budget)
    {
        int pixel = Finest(view, density);
        while (pixel < view.Scale && (long)view.Width * view.Scale / pixel * (view.Height * view.Scale / pixel) > budget) pixel++;
        return pixel;
    }

    /// <summary>Call once per drawn frame.</summary>
    /// <param name="target">Frames per second the automatic choice holds.</param>
    /// <param name="patience">Seconds at the target before it tries a finer scene. A try that fails doubles the wait.</param>
    public void Update(int choice, int target, in PixelViewport view, float density, int budget, float patience, float seconds)
    {
        if (choice != _choice || target != _target || view != _view || density != _density || budget != _budget)
        {
            (_choice, _target, _view, _density, _budget) = (choice, target, view, density, budget);
            Pixel = choice == Auto ? Start(view, density, budget) : Math.Clamp(choice, 1, Most(view));
            (_slow, _good, _wait, _trial, _helpless) = (0, 0, patience, Trial.None, false);
            Rest(Window); // a new size stutters at first
            return;
        }
        // A long pause is a hidden page or a load, not a slow scene.
        if (choice != Auto || seconds > Hidden) return;
        if (_rest > 0) { _rest -= seconds; return; }
        _elapsed += seconds;
        _frames++;
        if (_elapsed < Window) return;
        float rate = _frames / _elapsed;
        bool slow = rate < target * 0.92f;
        (_elapsed, _frames) = (0, 0);

        Trial trial = _trial;
        _trial = Trial.None;
        if (trial == Trial.Finer && slow || trial == Trial.Coarser && rate < _before * Worthwhile)
        {
            // Too heavy, or no faster with fewer pixels because something else is the limit: go back.
            Pixel += trial == Trial.Finer ? 1 : -1;
            _wait = MathF.Min(_wait * 2, LongestWait);
            (_good, _slow, _helpless) = (0, 0, trial == Trial.Coarser);
            Rest(trial == Trial.Finer ? 0.5f : 30);
            return;
        }
        if (slow)
        {
            _good = 0;
            if (++_slow < 2 || Pixel >= view.Scale) return;
            (_before, _slow) = (rate, 0);
            Try(Trial.Coarser);
        }
        else
        {
            _helpless = false;
            _slow = 0;
            _good += Window;
            if (_good < _wait || Pixel <= Finest(view, density)) return;
            _good = 0;
            Try(Trial.Finer);
        }
    }

    private void Try(Trial trial)
    {
        _trial = trial;
        Pixel += trial == Trial.Finer ? -1 : 1;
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
