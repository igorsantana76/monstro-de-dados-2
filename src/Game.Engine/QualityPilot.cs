namespace Game.Engine;

/// <summary>
/// Finds the best graphics that hold a frame rate without dips, only when asked. The choices come from the lightest to the heaviest;
/// each is tried on a busy scene, and the work of every frame is timed, not the pace of the screen, so neither the refresh rate nor a frame
/// limit can hide what the machine is able to do. The best one must then pass a longer test.
/// </summary>
public sealed class QualityPilot
{
    /// <summary>Of a hundred frames, how many may be late. A browser stops for a moment now and then, whatever is drawn.</summary>
    private const float Late = 0.05f, Settle = 0.4f;
    private const int SettleFrames = 4, EnoughLate = 3;
    private int _passed, _failed, _frames, _late, _need, _longNeed, _shortNeed;
    private float _rest, _spent, _limit;

    public bool Testing { get; private set; }
    /// <summary>The choice under test, 0 being the lightest.</summary>
    public int Rung { get; private set; }
    /// <summary>The last and longer test, of the choice about to be made.</summary>
    public bool Confirming { get; private set; }
    /// <summary>What to use, from the end of a test on; null before.</summary>
    public int? Found { get; private set; }
    /// <summary>Whether <see cref="Found"/> holds the rate. Only the lightest is ever found without it.</summary>
    public bool Holds { get; private set; }
    /// <summary>Frames per second that the last test had time for.</summary>
    public int Rate { get; private set; }

    /// <param name="rungs">How many choices there are.</param>
    /// <param name="rate">Frames per second to hold.</param>
    /// <param name="room">The part of a frame's time that its work may take; the rest is for the browser and for a phone that gets hot.</param>
    /// <param name="seconds">How long each choice is tried, counted in frames of that rate.</param>
    /// <param name="confirm">The same for the last test.</param>
    public void Start(int rungs, float rate, float room, float seconds, float confirm)
    {
        (Testing, Confirming, Found, Holds, Rate) = (true, false, null, false, 0);
        (_limit, _shortNeed, _longNeed) = (room / rate, Math.Max(10, (int)(rate * seconds)), Math.Max(10, (int)(rate * confirm)));
        (_passed, _failed) = (-1, rungs);
        Try(rungs / 2);
    }

    /// <summary>Ends a test and forgets what was found.</summary>
    public void Cancel() => (Testing, Confirming, Found) = (false, false, null);

    /// <summary>Call once per drawn frame of the test.</summary>
    /// <param name="work">Seconds that the game and the graphics chip took for it.</param>
    public void Update(float work)
    {
        if (!Testing) return;
        // New sizes and shaders stutter at first.
        if (_rest > 0 || _frames < 0) { _rest -= work; _frames = Math.Min(0, _frames + 1); return; }
        _frames++;
        _spent += work;
        if (work > _limit) _late++;
        // Too many late already: a slow choice is given up in a few frames.
        bool bad = _late > Math.Max(EnoughLate, _need * Late);
        if (!bad && _frames < _need) return;
        Rate = (int)MathF.Round(_frames / _spent);
        if (Confirming)
        {
            if (!bad || Rung == 0) End(!bad); else Confirm(Rung - 1);
            return;
        }
        if (bad) _failed = Rung; else _passed = Rung;
        if (_failed - _passed > 1) Try((_failed + _passed) / 2);
        else Confirm(Math.Max(0, _passed));
    }

    private void Try(int rung) => (Rung, _need, _rest, _frames, _spent, _late) = (rung, _shortNeed, Settle, -SettleFrames, 0, 0);

    private void Confirm(int rung)
    {
        Try(rung);
        (Confirming, _need) = (true, _longNeed);
    }

    private void End(bool holds) => (Testing, Confirming, Found, Holds) = (false, false, Rung, holds);
}
