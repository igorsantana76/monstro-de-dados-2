using System.Globalization;
using System.Text;
using Game.Core;

namespace Game.Engine;

/// <summary>
/// Measures what makes the drawing slow on a device nobody else can reach: the same picture with one part changed at a time, with the
/// window one way and then the other. It ends in a text for the person to send.
/// </summary>
public sealed class SpeedTest
{
    private const float Settle = 0.5f, Measure = 1.2f;

    /// <param name="Percent">Size of the scene, or 0 for the chosen one.</param>
    /// <param name="Load">How many times to draw it; 0 leaves the 3D scene out.</param>
    private sealed record Part(string Name, int Percent = 0, int Load = 1, Func<QualityDef, QualityDef>? Change = null);

    private static readonly Part[] Parts =
    [
        new("sem cena 3D", Load: 0), new("normal"), new("normal, 3 vezes", Load: 3), new("resolucao 25%", 25), new("resolucao 25%, 3 vezes", 25, 3),
        new("sem sombras", Change: q => q with { Shadows = 0 }), new("sem luzes", Change: q => q with { Lights = 0 }),
        new("sem brilho", Change: q => q with { Glow = 0 }), new("sem contorno", Change: q => q with { Outline = 0 }),
    ];

    private readonly StringBuilder _report = new();
    private int _part, _frames, _resizes;
    private bool _wide, _second;
    private float _rest, _elapsed;
    private double _cpu, _worst;
    private PixelViewport _view;

    public bool Running { get; private set; }
    /// <summary>The first half is done and the window must be turned.</summary>
    public bool Waiting { get; private set; }
    public int Step => _part + 1;
    public static int Steps => Parts.Length;

    public int Load => Running && !Waiting ? Parts[_part].Load : 1;
    public int Percent(int chosen) => Running && !Waiting && Parts[_part].Percent is > 0 and var p ? p : chosen;
    public QualityDef Quality(QualityDef chosen) => Running && !Waiting && Parts[_part].Change is { } change ? change(chosen) : chosen;

    public void Start(in PixelViewport view, string about)
    {
        (Running, Waiting, _second) = (true, false, false);
        _report.Clear().AppendLine(about);
        Half(view);
    }

    public void Cancel() => Running = Waiting = false;

    private void Half(in PixelViewport view)
    {
        (_part, _wide, _view) = (0, view.Wide, view);
        _report.AppendLine(CultureInfo.InvariantCulture, $"[{(_wide ? "horizontal" : "vertical")}] tela {view.Width * view.Scale}x{view.Height * view.Scale}, escala {view.Scale}");
        Rest();
    }

    private void Rest() => (_rest, _elapsed, _frames, _cpu, _worst, _resizes) = (Settle, 0, 0, 0, 0, 0);

    /// <summary>Call once per drawn frame. Returns the whole text when the test ends.</summary>
    /// <param name="state">What is written beside the first measure of each half.</param>
    public string? Update(in PixelViewport view, (int Width, int Height) scene, int triangles, float seconds, double cpu, Func<string> state)
    {
        if (!Running) return null;
        if (Waiting)
        {
            if (view.Wide == _wide) return null;
            (Waiting, _second) = (false, true);
            Half(view);
            return null;
        }
        // Turned too early: this half starts again.
        if (view.Wide != _wide) { Half(view); return null; }
        if (view != _view) { _view = view; _resizes++; }
        if (seconds > 1) return null;
        if (_rest > 0) { _rest -= seconds; return null; }
        (_elapsed, _frames, _cpu, _worst) = (_elapsed + seconds, _frames + 1, _cpu + cpu, Math.Max(_worst, seconds));
        if (_elapsed < Measure) return null;
        if (_part == 0) _report.AppendLine(state());
        _report.AppendLine(CultureInfo.InvariantCulture,
            $"{Parts[_part].Name}: {_frames / _elapsed:0.0} fps, cpu {_cpu / _frames * 1000:0.0} ms, pior {_worst * 1000:0} ms, cena {scene.Width}x{scene.Height}, {triangles / 1000}k tri{(_resizes > 0 ? $", mudou de tamanho {_resizes}x" : "")}");
        _part++;
        if (_part < Parts.Length) { Rest(); return null; }
        _part = 0;
        if (!_second) { Waiting = true; return null; }
        Running = false;
        return _report.ToString();
    }
}
