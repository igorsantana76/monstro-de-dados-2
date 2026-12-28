namespace Game.Engine;

/// <summary>
/// Finds the first choice of graphics, in the order given, that holds its frame rate without dips (decision 84): sizes of the scene from the largest,
/// and for each the levels from the heaviest. Each is tried on a busy scene, and the work of every frame is timed, not the pace of the screen, so
/// neither the refresh rate nor a frame limit can hide what the machine is able to do. The one found must then pass a longer test.
/// </summary>
public sealed class QualityPilot
{
    private const float Settle = 0.4f, Hopeless = 1.6f;
    private const int SettleFrames = 4, EnoughLate = 3, FewFrames = 5;
    private int _frames, _late, _need, _known, _best;
    private float _rest, _spent, _room, _lateShare, _seconds, _confirm;
    private int[] _sizes = [];

    public bool Testing { get; private set; }
    /// <summary>The choice under test, 0 being the best.</summary>
    public int Rung { get; private set; }
    /// <summary>The last and longer test, of the choice about to be made.</summary>
    public bool Confirming { get; private set; }
    /// <summary>What to use, from the end of a test on; null before.</summary>
    public int? Found { get; private set; }
    /// <summary>Whether <see cref="Found"/> holds the rate. Only the last is ever found without it, or whatever there was when time was up.</summary>
    public bool Holds { get; private set; }
    /// <summary>Frames per second that the last test had time for.</summary>
    public int Rate { get; private set; }
    /// <summary>Frames per second that a choice must hold.</summary>
    public float Goal { get; private set; }
    /// <summary>How far the search went, from 0 to 1.</summary>
    public float Progress => _sizes.Length == 0 ? 0 : Confirming ? 0.8f : 0.75f * Rung / _sizes.Length;
    /// <summary>What each test of the last search found: the choice, the frames per second it had time for, and whether it passed.</summary>
    public List<(int Rung, int Rate, bool Passed)> Tests { get; } = [];

    /// <param name="sizes">The size of the scene of each choice. Those of one size stand together, from the heaviest to the lightest.</param>
    /// <param name="goal">Frames per second that a choice must hold.</param>
    /// <param name="room">The part of a frame's time that its work may take; the rest is for the browser and for a phone that gets hot.</param>
    /// <param name="late">The share of frames that may take longer: a browser stops for a moment now and then, whatever is drawn.</param>
    /// <param name="seconds">How long each choice is tried, counted in frames of that rate.</param>
    /// <param name="confirm">The same for the last test.</param>
    public void Start(int[] sizes, float goal, float room, float late, float seconds, float confirm)
    {
        (Testing, Confirming, Found, Holds, Rate, Goal) = (true, false, null, false, 0, goal);
        (_sizes, _room, _lateShare, _seconds, _confirm) = (sizes, room, late, seconds, confirm);
        (_known, _best) = (-1, -1);
        Tests.Clear();
        Enter(0);
    }

    /// <summary>Ends a test and forgets what was found.</summary>
    public void Cancel() => (Testing, Confirming, Found) = (false, false, null);

    /// <summary>Time is up: the best that passed so far stays, or the lightest of all.</summary>
    public void GiveUp()
    {
        if (!Testing) return;
        Rung = Confirming ? Rung : _best >= 0 ? _best : _sizes.Length - 1;
        End(Confirming || _best >= 0);
    }

    /// <summary>Call once per drawn frame of the test.</summary>
    /// <param name="work">Seconds that the game and the graphics chip took for it.</param>
    public void Update(float work)
    {
        if (!Testing) return;
        // New sizes and shaders stutter at first.
        if (_rest > 0 || _frames < 0) { _rest -= work; _frames = Math.Min(0, _frames + 1); return; }
        _frames++;
        _spent += work;
        if (work > _room / Goal) _late++;
        // Too many late already, or far too slow: given up in a few frames.
        bool bad = _late > Math.Max(EnoughLate, _need * _lateShare) || _frames >= FewFrames && _spent / _frames > Hopeless * _room / Goal;
        if (!bad && _frames < _need) return;
        Rate = (int)MathF.Round(_frames / _spent);
        Tests.Add((Rung, Rate, !bad));
        if (Confirming)
        {
            if (!bad) End(true); else After(Rung);
            return;
        }
        int lightest = Lightest(Rung);
        if (!bad) _best = Rung;
        if (Rung == lightest && _known != lightest)
        {
            // The lightest of a size goes first: when even that is too heavy, the others of the size certainly are.
            if (bad) { if (lightest + 1 < _sizes.Length) Enter(lightest + 1); else End(false); return; }
            _known = lightest;
            int heaviest = Array.IndexOf(_sizes, _sizes[Rung]);
            if (heaviest == lightest) Confirm(lightest); else Try(heaviest, _seconds);
            return;
        }
        if (!bad) Confirm(Rung);
        else if (Rung + 1 == lightest) Confirm(lightest); // known to pass
        else Try(Rung + 1, _seconds);
    }

    private int Lightest(int rung) => Array.LastIndexOf(_sizes, _sizes[rung]);

    private void Enter(int rung) => Try(Lightest(rung), _seconds);

    /// <summary>The long test failed: on to the next choice in the order.</summary>
    private void After(int rung)
    {
        Confirming = false;
        if (rung + 1 >= _sizes.Length) { End(false); return; }
        if (rung == Lightest(rung)) Enter(rung + 1);
        else if (rung + 1 == Lightest(rung)) Confirm(rung + 1);
        else Try(rung + 1, _seconds);
    }

    private void Try(int rung, float seconds) =>
        (Rung, _need, _rest, _frames, _spent, _late) = (rung, Math.Max(10, (int)(Goal * seconds)), Settle, -SettleFrames, 0, 0);

    private void Confirm(int rung)
    {
        Try(rung, _confirm);
        Confirming = true;
    }

    private void End(bool holds) => (Testing, Confirming, Found, Holds) = (false, false, Rung, holds);
}
