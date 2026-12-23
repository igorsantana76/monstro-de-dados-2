using System.Globalization;

namespace Game.Engine;

/// <summary>How long frames took, counted by the millisecond, so that a whole run fits in it without allocating.</summary>
public sealed class FrameLog
{
    private readonly int[] _count = new int[501];
    private double _total;

    public int Frames { get; private set; }
    public double Seconds => _total;
    public double Worst { get; private set; }
    public double Rate => _total > 0 ? Frames / _total : 0;

    public void Clear()
    {
        Array.Clear(_count);
        (_total, Frames, Worst) = (0, 0, 0);
    }

    public void Add(double seconds)
    {
        _count[(int)Math.Clamp(Math.Round(seconds * 1000), 0, _count.Length - 1)]++;
        (_total, Frames, Worst) = (_total + seconds, Frames + 1, Math.Max(Worst, seconds));
    }

    /// <summary>The time that this share of the frames kept within, in milliseconds.</summary>
    public int Within(double share)
    {
        int left = (int)Math.Ceiling(Frames * share);
        for (int ms = 0; ms < _count.Length; ms++) if ((left -= _count[ms]) <= 0) return ms;
        return _count.Length - 1;
    }

    /// <summary>The share of frames that took longer than this, in percent.</summary>
    public double Above(int ms)
    {
        int slow = 0;
        for (int i = ms + 1; i < _count.Length; i++) slow += _count[i];
        return Frames == 0 ? 0 : slow * 100.0 / Frames;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Rate:0.0} fps, quadros meio {Within(0.5)} / 5% piores {Within(0.95)} / pior {Worst * 1000:0} ms, {Above(34):0}% abaixo de 30 fps");
}
