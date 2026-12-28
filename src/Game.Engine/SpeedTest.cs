using System.Globalization;
using System.Text;
using Game.Core;

namespace Game.Engine;

/// <summary>Where the time of one frame went, in seconds: the game itself, sending the drawing, and waiting for the graphics chip (only when asked).</summary>
public readonly record struct FrameCost(double Game, double Draw, double Chip);

/// <summary>
/// Measures what makes the game slow on a device nobody else can reach: the same picture with one part changed at a time, then a full fight, with the
/// window one way and then the other, and what happens to the sound meanwhile. It ends in a text for the person to send.
/// </summary>
public sealed class SpeedTest
{
    private const float Settle = 0.5f, Measure = 1.2f, MeasureFight = 2;

    /// <param name="Percent">Size of the scene, or 0 for the chosen one.</param>
    /// <param name="Load">How many times to draw it; 0 leaves the 3D scene out.</param>
    /// <param name="Fight">On the scene of <see cref="LoadScene"/>, not on the screen behind the options.</param>
    /// <param name="Wait">Waits for the graphics chip at the end of each frame, to tell its time from the game's.</param>
    /// <param name="Panel">Whether the flat layer goes over the scene.</param>
    /// <param name="Lightest">The lightest level of quality.</param>
    private sealed record Part(string Name, int Percent = 0, int Load = 1, Func<QualityDef, QualityDef>? Change = null, bool Fight = false, bool Wait = false, bool Panel = true,
        bool Lightest = false, QualityDef? Level = null, int? Fps = null);

    private static readonly Part[] Reasons =
    [
        new("sem cena 3D", Load: 0), new("normal"), new("normal, esperando a placa", Wait: true), new("normal, 3 vezes", Load: 3), new("resolucao 25%", 25), new("resolucao 25%, 3 vezes", 25, 3),
        new("sem painel", Panel: false), new("sem sombras", Change: q => q with { Shadows = 0 }), new("sem luzes", Change: q => q with { Lights = 0 }),
        new("sem brilho", Change: q => q with { Glow = 0 }), new("sem contorno", Change: q => q with { Outline = 0 }),
        new("luta", Fight: true), new("luta, esperando a placa", Fight: true, Wait: true), new("luta, resolucao 25%", 25, Fight: true), new("luta, sem cena 3D", Load: 0, Fight: true),
        new("luta, qualidade minima 25%", 25, Fight: true, Lightest: true),
    ];

    private Part[] _parts = [];
    private bool _quick;
    private int _stepsPlayed;
    private double _from;

    private readonly StringBuilder _report = new();
    private readonly FrameLog _log = new();
    private int _part, _resizes, _collections;
    private bool _wide, _second;
    private float _rest;
    private FrameCost _cost;
    private double _lost, _clock;
    private PixelViewport _view;

    public bool Running { get; private set; }
    /// <summary>The first half is done and the window must be turned.</summary>
    public bool Waiting { get; private set; }
    public int Step => _part + 1;
    public int Steps => _parts.Length;

    private Part? Now => Running && !Waiting ? _parts[_part] : null;
    public int Load => Now?.Load ?? 1;
    public bool Fight => Now?.Fight ?? false;
    public bool Wait => Now?.Wait ?? false;
    public bool Panel => Now?.Panel ?? true;
    /// <summary>The frame rate under test, held as in a run; null while frames follow one another without a limit.</summary>
    public int? Fps => Now?.Fps;
    /// <summary>Steps of the simulation taken for the frame, to compare its time with the real one.</summary>
    public void Played(int steps) => _stepsPlayed += steps;
    public int Percent(int chosen) => Now is { Percent: > 0 and var p } ? p : chosen;
    public QualityDef Quality(QualityDef chosen, QualityDef lightest) => Now is not { } part ? chosen : part.Lightest ? lightest : part.Level is { } level ? level : part.Change is { } change ? change(chosen) : chosen;

    /// <param name="rungs">The choices of graphics to measure.</param>
    /// <param name="rates">The choices of frame rate to measure.</param>
    /// <param name="quick">Without what explains a slow device, and only the way the window is now.</param>
    public void Start(in PixelViewport view, string about, (int Level, int Percent)[] rungs, QualityDef[] levels, int[] rates, bool quick)
    {
        _quick = quick;
        _parts = [.. quick ? Reasons.Where(r => r.Name is "normal" or "luta") : Reasons,
            .. rungs.Select(r => new Part($"luta, {levels[r.Level].Id} {r.Percent}%", r.Percent, Fight: true, Level: levels[r.Level])),
            .. rates.Select(r => new Part($"limite {r switch { FramePacer.Unlimited => "ilimitado", FramePacer.Screen => "da tela", _ => r }}", Fight: true, Fps: r))];
        (Running, Waiting, _second) = (true, false, false);
        _report.Clear().AppendLine(about);
        Half(view);
    }

    public void Cancel() => Running = Waiting = false;

    /// <summary>Ends the test with only one way up measured: a computer has no other.</summary>
    public string Finish()
    {
        Cancel();
        return _report.ToString();
    }

    private void Half(in PixelViewport view)
    {
        (_part, _wide, _view) = (0, view.Wide, view);
        _report.AppendLine(CultureInfo.InvariantCulture, $"[{(_wide ? "horizontal" : "vertical")}] tela {view.Width * view.Scale}x{view.Height * view.Scale}, escala {view.Scale}");
        Rest();
    }

    private void Rest()
    {
        (_rest, _cost, _resizes, _stepsPlayed) = (Settle, default, 0, 0);
        _log.Clear();
    }

    /// <summary>Call once per drawn frame. Returns the whole text when the test ends.</summary>
    /// <param name="ready">False while the fight still fills up.</param>
    /// <param name="sound">Milliseconds of sound lost so far and the clock of the sound in seconds, -1 for what is not known.</param>
    /// <param name="state">What is written beside the first measure of each half.</param>
    public string? Update(in PixelViewport view, (int Width, int Height) scene, int triangles, float seconds, in FrameCost cost, bool ready, (double Lost, double Clock) sound, Func<string> state, double now)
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
        if (seconds > 1 || !ready) return null;
        if (_rest > 0)
        {
            _rest -= seconds;
            (_lost, _clock, _collections) = (sound.Lost, sound.Clock, GC.CollectionCount(0));
            (_from, _stepsPlayed) = (now, 0);
            return null;
        }
        _log.Add(seconds);
        _cost = new FrameCost(_cost.Game + cost.Game, _cost.Draw + cost.Draw, _cost.Chip + cost.Chip);
        Part part = _parts[_part];
        if (_log.Seconds < (part.Level is null && part.Fight ? MeasureFight : Measure)) return null;
        if (_part == 0) _report.AppendLine(state());
        double each = 1000.0 / _log.Frames;
        _report.Append(CultureInfo.InvariantCulture, $"{part.Name}: {_log}, jogo {_cost.Game * each:0.0} + desenho {_cost.Draw * each:0.0}");
        if (part.Wait) _report.Append(CultureInfo.InvariantCulture, $" + placa {_cost.Chip * each:0.0}");
        _report.Append(CultureInfo.InvariantCulture, $" ms, cena {scene.Width}x{scene.Height}, {triangles / 1000}k tri");
        // The clock of the sound stands still while there is nothing to play; a few milliseconds are only the size of its steps.
        if (sound.Clock >= 0) _report.Append(CultureInfo.InvariantCulture, $", som atrasou {Math.Max(0, (_log.Seconds - (sound.Clock - _clock)) * 1000):0} ms");
        if (sound.Lost >= 0) _report.Append(CultureInfo.InvariantCulture, $" e falhou {sound.Lost - _lost:0} ms");
        if (GC.CollectionCount(0) - _collections is > 0 and var collected) _report.Append(CultureInfo.InvariantCulture, $", limpou memoria {collected}x");
        if (_resizes > 0) _report.Append(CultureInfo.InvariantCulture, $", mudou de tamanho {_resizes}x");
        if (part.Fps is not null) _report.Append(CultureInfo.InvariantCulture, $", tempo do jogo {_stepsPlayed / 60.0 / Math.Max(0.001, now - _from):0.00}x o real");
        _report.AppendLine();
        _part++;
        if (_part < _parts.Length) { Rest(); return null; }
        _part = 0;
        if (!_second && !_quick) { Waiting = true; return null; }
        return Finish();
    }
}
