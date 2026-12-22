namespace Game.Engine;

/// <summary>
/// Finds the graphics to suggest, only when asked. It draws every frame several times over, as a load test: a level passes
/// when the screen keeps its pace while the machine does the work of twice its refresh rate. Nothing it finds is used until
/// the person accepts it.
/// </summary>
public sealed class QualityPilot(int levels)
{
    private const float Settle = 0.6f, Test = 1, Hidden = 1, Pace = 0.92f;
    private const int MostLoad = 8;
    private int _passed, _failed, _frames;
    private float _rest, _elapsed;

    public bool Testing { get; private set; }
    /// <summary>The level under test, 0 being the lightest.</summary>
    public int Level { get; private set; }
    /// <summary>The best level that passed, or the lightest; null until a test ends.</summary>
    public int? Found { get; private set; }
    /// <summary>How many times to draw the next frame.</summary>
    public int Load { get; private set; } = 1;

    /// <summary>Repeats needed for the work of twice the refresh rate when drawing <paramref name="pace"/> frames per second.</summary>
    public static int LoadFor(int refresh, int pace) => Math.Clamp((int)MathF.Ceiling(2f * refresh / pace - 0.05f), 2, MostLoad);

    public void Start()
    {
        (Testing, Found, Level, _passed, _failed) = (true, null, levels / 2, -1, levels);
        Rest();
    }

    /// <summary>Ends a test and forgets what was found.</summary>
    public void Cancel() => (Testing, Found, Load) = (false, null, 1);

    /// <summary>Call once per drawn frame.</summary>
    /// <param name="pace">Frames per second that should be drawn.</param>
    public void Update(int refresh, int pace, float seconds)
    {
        if (!Testing || seconds > Hidden) return;
        Load = LoadFor(refresh, pace);
        if (_rest > 0) { _rest -= seconds; return; }
        _elapsed += seconds;
        _frames++;
        if (_elapsed < Test) return;
        bool good = _frames / _elapsed >= pace * Pace;
        if (good) _passed = Level; else _failed = Level;
        // Up while it passes, down while it fails.
        int next = Level + (good ? 1 : -1);
        if (next >= 0 && next < _failed && next > _passed) { Level = next; Rest(); }
        else (Testing, Found, Load) = (false, Math.Max(0, _passed), 1);
    }

    private void Rest() => (_rest, _elapsed, _frames) = (Settle, 0, 0);
}
