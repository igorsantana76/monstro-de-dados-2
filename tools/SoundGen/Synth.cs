namespace SoundGen;

/// <summary>Synthesizers and electronic drums. Every method adds one sound to a buffer, starting at a time in seconds.</summary>
public sealed class Synth(Buffer to, int seed)
{
    private readonly Random _random = new(seed);
    private const double Dt = 1.0 / Buffer.Rate;

    /// <summary>Many sawtooths slightly out of tune, side by side, through a filter that opens and closes.</summary>
    public void Saws(double at, double seconds, double note, double power, int voices = 5, double spread = 0.14, double attack = 0.01, double release = 0.2,
        double cut = 2500, double open = 0, double openFall = 0.2, double q = 0.8, double glideFrom = 0, double vibrato = 0)
    {
        var phase = Enumerable.Range(0, voices).Select(_ => _random.NextDouble()).ToArray();
        Filter l = default, r = default;
        int n = (int)((seconds + release * 4) * Buffer.Rate), start = (int)(at * Buffer.Rate);
        for (int i = 0; i < n && start + i < to.Length; i++)
        {
            double t = i * Dt, bend = glideFrom == 0 ? 0 : (glideFrom - note) * Math.Exp(-t * 28);
            if (vibrato > 0) bend += vibrato * Math.Sin(Math.Tau * 5.2 * t) * Math.Min(1, t * 2.5);
            double left = 0, right = 0;
            for (int v = 0; v < voices; v++)
            {
                double side = voices == 1 ? 0 : 2.0 * v / (voices - 1) - 1, step = Dsp.Hz(note + bend + side * spread) * Dt;
                phase[v] = (phase[v] + step) % 1;
                double s = Dsp.Saw(phase[v], step);
                left += s * (1 - side * 0.6);
                right += s * (1 + side * 0.6);
            }
            double level = Envelope(t, seconds, attack, release) * power / Math.Sqrt(voices), f = cut + open * Math.Exp(-t / openFall);
            to.L[start + i] += (float)(l.Run(left, f, q, Pass.Low) * level);
            to.R[start + i] += (float)(r.Run(right, f, q, Pass.Low) * level);
        }
    }

    /// <summary>A sine shaken by another one: bells, glass, electric pianos and lasers.</summary>
    public void Fm(double at, double seconds, double note, double power, double ratio = 3.01, double depth = 2, double depthFall = 0.3, double pan = 0,
        double fall = 0.6, double attack = 0.002, double slide = 0, double slideFall = 0.05)
    {
        double carrier = 0, shaker = 0;
        int n = (int)((seconds + fall) * Buffer.Rate), start = (int)(at * Buffer.Rate);
        for (int i = 0; i < n && start + i < to.Length; i++)
        {
            double t = i * Dt, step = Dsp.Hz(note + slide * Math.Exp(-t / slideFall)) * Dt;
            carrier += step;
            shaker += step * ratio;
            double v = Math.Sin(Math.Tau * carrier + depth * Math.Exp(-t / depthFall) * Math.Sin(Math.Tau * shaker))
                * Math.Min(1, t / attack) * Math.Exp(-t * 3 / fall) * Math.Min(1, (n - i) / 400.0) * power;
            to.L[start + i] += (float)(v * Math.Min(1, 1 - pan));
            to.R[start + i] += (float)(v * Math.Min(1, 1 + pan));
        }
    }

    /// <summary>A deep round tone.</summary>
    public void Sub(double at, double seconds, double note, double power, double attack = 0.008, double release = 0.06, double drive = 1.5)
    {
        double phase = 0;
        int n = (int)((seconds + release * 4) * Buffer.Rate), start = (int)(at * Buffer.Rate);
        for (int i = 0; i < n && start + i < to.Length; i++)
        {
            phase += Dsp.Hz(note) * Dt;
            float v = (float)(Math.Tanh(Math.Sin(Math.Tau * phase) * drive) / Math.Tanh(drive) * Envelope(i * Dt, seconds, attack, release) * power);
            to.L[start + i] += v;
            to.R[start + i] += v;
        }
    }

    /// <summary>Filtered noise whose colour moves from one frequency to another: air, fire, cymbals, blasts.</summary>
    public void Noise(double at, double seconds, double power, double from, double until, Pass pass = Pass.Band, double q = 1, double attack = 0.002, double shape = 4, double width = 0.6, double pan = 0)
    {
        Filter l = default, r = default;
        int n = (int)(seconds * Buffer.Rate), start = (int)(at * Buffer.Rate);
        for (int i = 0; i < n && start + i < to.Length; i++)
        {
            double t = i * Dt, k = (double)i / n, f = from * Math.Pow(until / from, k);
            double both = _random.NextDouble() * 2 - 1, a = both * (1 - width) + (_random.NextDouble() * 2 - 1) * width, b = both * (1 - width) + (_random.NextDouble() * 2 - 1) * width;
            double rise = t < attack ? t / attack : 1, past = Math.Max(0, (t - attack) / Math.Max(1e-4, seconds - attack));
            double level = rise * rise * Math.Exp(-past * shape) * Math.Min(1, (1 - k) * 12) * power;
            to.L[start + i] += (float)(l.Run(a, f, q, pass) * level * Math.Min(1, 1 - pan));
            to.R[start + i] += (float)(r.Run(b, f, q, pass) * level * Math.Min(1, 1 + pan));
        }
    }

    public void Kick(double at, double power, double deep = 47, double seconds = 0.32, double punch = 170, double drive = 2)
    {
        double phase = 0;
        int n = (int)(seconds * 1.6 * Buffer.Rate), start = (int)(at * Buffer.Rate);
        for (int i = 0; i < n && start + i < to.Length; i++)
        {
            double t = i * Dt;
            phase += (deep + punch * Math.Exp(-t * 42) + 900 * Math.Exp(-t * 420)) * Dt;
            float v = (float)(Math.Tanh(Math.Sin(Math.Tau * phase) * drive) * Math.Exp(-t * 3.6 / seconds) * Math.Min(1, (n - i) / 300.0) * power);
            to.L[start + i] += v;
            to.R[start + i] += v;
        }
    }

    public void Snare(double at, double power, double seconds = 0.2, double tone = 190, double bright = 2600)
    {
        Fm(at, 0.01, 69 + 12 * Math.Log2(tone / 440), power * 0.55, 1.6, 0.8, 0.03, fall: 0.13, slide: 7, slideFall: 0.015);
        Noise(at, seconds, power * 0.9, bright, bright * 0.8, Pass.Band, 0.6, 0.001, 4.5, 0.7);
        Noise(at, 0.03, power * 0.5, 6500, 5000, Pass.High, 0.7, 0.0005, 5);
    }

    public void Clap(double at, double power)
    {
        for (int i = 0; i < 3; i++) Noise(at + i * 0.011, 0.02, power * 0.7, 1500, 1300, Pass.Band, 1.2, 0.0005, 5, 0.9);
        Noise(at + 0.033, 0.18, power, 1500, 1200, Pass.Band, 0.9, 0.0005, 5, 0.9);
    }

    public void Hat(double at, double power, double seconds = 0.05, double pan = 0.15) =>
        Noise(at, seconds, power, 8800, 9600, Pass.High, 0.9, 0.0008, 4.5, 0.4, pan);

    public void Shaker(double at, double power, double pan = -0.2) => Noise(at, 0.07, power, 6200, 5600, Pass.Band, 1.4, 0.018, 4, 0.3, pan);

    /// <summary>A struck piece of metal: tones that do not fit together.</summary>
    public void Metal(double at, double power, double note, double seconds, double pan = 0)
    {
        foreach (double part in (double[])[1, 1.58, 2.24, 2.92, 4.17])
            Fm(at, 0, note + 12 * Math.Log2(part), power * 0.35 / Math.Sqrt(part), 1.414, 1.2, 0.05, pan, seconds / Math.Sqrt(part));
    }

    private static double Envelope(double t, double held, double attack, double release)
    {
        double up = Math.Min(1, t / attack);
        return t < held ? up : Math.Min(1, held / attack) * Math.Exp(-(t - held) / release) * Math.Clamp((held + release * 4 - t) / (release * 0.6), 0, 1);
    }
}
