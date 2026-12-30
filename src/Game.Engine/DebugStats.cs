namespace Game.Engine;

/// <summary>Frame pacing and allocations, summarised twice a second so the text stays readable.</summary>
public sealed class DebugStats
{
    private const double Window = 0.5;
    private double _windowStart = double.NaN, _lastTime, _worst, _cpu;
    private long _lastAllocated;
    private int _frames;

    /// <summary>Frames drawn in the last second.</summary>
    public int Rate { get; private set; }
    public string Line1 { get; private set; } = "";
    public string Line2 { get; private set; } = "";
    public string Line3 { get; private set; } = "";

    public void Frame(double now, double cpuSeconds, int entities, in PixelViewport view, int triangles, (int Width, int Height) scene)
    {
        if (double.IsNaN(_windowStart)) { _windowStart = _lastTime = now; return; }
        _worst = Math.Max(_worst, now - _lastTime);
        _lastTime = now;
        _cpu += cpuSeconds;
        _frames++;
        double elapsed = now - _windowStart;
        if (elapsed < Window) return;

        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long perFrame = (allocated - _lastAllocated) / _frames;
        Rate = (int)Math.Round(_frames / elapsed);
        Line1 = $"FPS {_frames / elapsed:0} CPU {_cpu / _frames * 1000:0.0}MS MAX {_worst * 1000:0}";
        Line3 = $"3D {scene.Width}X{scene.Height}";
        Line2 = $"ENT {entities} TRI {triangles / 1000}K ALLOC {(perFrame < 1 << 20 ? $"{perFrame / 1024f:0.0}K" : $"{perFrame >> 20}M")}";
        // Measured after building the text, so the overlay does not report itself.
        _lastAllocated = GC.GetAllocatedBytesForCurrentThread();
        _windowStart = now;
        _worst = _cpu = 0;
        _frames = 0;
    }
}
