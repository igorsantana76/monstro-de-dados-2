namespace Game.Engine;

/// <summary>
/// The automatic graphics quality. In the menus it draws every frame several times over, as a load test: a level passes when
/// the screen keeps its pace while the machine does the work of twice its refresh rate. During a run it never tests; it only
/// steps down when the scene is too slow and fewer scene pixels cannot help any more. <see cref="SceneScale"/> does the quick
/// adjustments of a run, so the two never answer to the same slow frame.
/// </summary>
public sealed class QualityPilot
{
    private const float Settle = 0.6f, Test = 1, Watch = 2, Hidden = 1, Pace = 0.92f;
    private const int MostLoad = 8;
    private readonly int _levels;
    private int _passed = -1, _failed, _frames, _slow;
    private float _rest = 2, _elapsed; // the first moments after a load stutter
    private int _load = 1;

    /// <summary>The quality in use, 0 being the lightest.</summary>
    public int Level { get; private set; }
    public bool Settled { get; private set; }

    public QualityPilot(int levels) => (_levels, _failed, Level) = (levels, levels, Math.Min(1, levels - 1));

    /// <summary>How many times to draw the next frame.</summary>
    public int Load => _load;

    /// <summary>Repeats needed for the work of twice the refresh rate when drawing <paramref name="pace"/> frames per second.</summary>
    public static int LoadFor(int refresh, int pace) => Math.Clamp((int)MathF.Ceiling(2f * refresh / pace - 0.05f), 2, MostLoad);

    /// <summary>Starts from a level found before.</summary>
    public void Resume(int level) => (Level, Settled, _load) = (Math.Clamp(level, 0, _levels - 1), true, 1);

    /// <summary>Tests again, from the level in use: the window changed or the person asked.</summary>
    public void Restart() => (_passed, _failed, Settled, _load, _rest, _elapsed, _frames, _slow) = (-1, _levels, false, 1, Settle, 0, 0, 0);

    /// <summary>Call once per drawn frame.</summary>
    /// <param name="menu">Whether a test may run now.</param>
    /// <param name="pace">Frames per second that should be drawn.</param>
    /// <param name="exhausted">Whether the scene already has as few pixels as can help.</param>
    public void Update(bool menu, int refresh, int pace, bool exhausted, float seconds)
    {
        int load = menu && !Settled ? LoadFor(refresh, pace) : 1;
        if (load != _load)
        {
            (_load, _rest, _elapsed, _frames, _slow) = (load, MathF.Max(_rest, Settle), 0, 0, 0);
            return;
        }
        if (seconds > Hidden) return;
        if (_rest > 0) { _rest -= seconds; return; }
        _elapsed += seconds;
        _frames++;
        if (_elapsed < (load > 1 ? Test : Watch)) return;
        bool good = _frames / _elapsed >= pace * Pace;
        (_elapsed, _frames) = (0, 0);
        if (load > 1) Judge(good);
        else if (menu || good || !exhausted) _slow = 0;
        else if (++_slow >= 3 && Level > 0)
        {
            (_failed, _slow, _rest) = (Level, 0, Settle);
            Level--;
        }
    }

    private void Judge(bool good)
    {
        if (good) _passed = Level; else _failed = Level;
        _rest = Settle;
        // Up while it passes, down while it fails, never below the lightest.
        if (good && Level + 1 < _failed) Level++;
        else if (!good && Level > 0) { Level--; Settled = Level == _passed; }
        else Settled = true;
    }
}
