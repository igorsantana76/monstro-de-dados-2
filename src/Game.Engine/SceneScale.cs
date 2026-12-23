namespace Game.Engine;

/// <summary>The size of the 3D scene, as a percentage of the window's own pixels per side. The panel and its text are not affected.</summary>
public static class SceneScale
{
    /// <summary>The sizes offered in the options.</summary>
    public static readonly int[] Steps = [25, 50, 75, 100, 200];

    public static int After(int current) => Steps[(Array.IndexOf(Steps, current) + 1) % Steps.Length];

    /// <summary>The largest size with at most this many pixels, up to one to one.</summary>
    public static int ForBudget(in PixelViewport view, int pixels)
    {
        long whole = (long)view.Width * view.Scale * view.Height * view.Scale;
        return Steps.LastOrDefault(s => s <= 100 && whole * s * s / 10_000 <= pixels, Steps[0]);
    }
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
