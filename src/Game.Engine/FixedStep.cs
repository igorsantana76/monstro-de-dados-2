namespace Game.Engine;

/// <summary>Turns variable frame times into fixed simulation steps, dropping time it cannot catch up on.</summary>
public sealed class FixedStep(double stepSeconds, int maxStepsPerFrame)
{
    private double _accumulated;
    private double _lastTime = double.NaN;

    /// <summary>How far the present is between the last two steps, 0 to 1.</summary>
    public float Alpha => (float)(_accumulated / stepSeconds);

    /// <summary>Forgets elapsed time, for example after the tab was hidden.</summary>
    public void Reset() { _accumulated = 0; _lastTime = double.NaN; }

    public int Advance(double nowSeconds)
    {
        if (double.IsNaN(_lastTime)) { _lastTime = nowSeconds; return 0; }
        _accumulated += Math.Max(0, nowSeconds - _lastTime);
        _lastTime = nowSeconds;

        int steps = (int)(_accumulated / stepSeconds);
        if (steps > maxStepsPerFrame)
        {
            _accumulated = 0;
            return maxStepsPerFrame;
        }
        _accumulated -= steps * stepSeconds;
        return steps;
    }
}
