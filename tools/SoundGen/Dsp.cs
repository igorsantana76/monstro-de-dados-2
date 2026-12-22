namespace SoundGen;

/// <summary>Stereo audio in memory.</summary>
public sealed class Buffer(int length)
{
    public const int Rate = 44100;
    public readonly float[] L = new float[length], R = new float[length];
    public int Length => L.Length;

    public void Add(Buffer other, float gain = 1, int at = 0, bool wrap = false)
    {
        for (int i = 0; i < other.Length; i++)
        {
            int to = at + i;
            if (wrap) to %= Length;
            else if (to >= Length) break;
            L[to] += other.L[i] * gain;
            R[to] += other.R[i] * gain;
        }
    }

    public Buffer Each(Func<float, float> change)
    {
        for (int i = 0; i < Length; i++) (L[i], R[i]) = (change(L[i]), change(R[i]));
        return this;
    }

    public Buffer Copy() { var copy = new Buffer(Length); copy.Add(this); return copy; }

    /// <summary>What passes the end rings on at the start, so the loop has no seam.</summary>
    public Buffer Fold(int length)
    {
        var folded = new Buffer(length);
        folded.Add(this, wrap: true);
        return folded;
    }
}

public enum Pass { Low, High, Band }

/// <summary>State variable filter: stays steady while its frequency moves.</summary>
public struct Filter
{
    private double _a, _b, _g, _frequency;

    public double Run(double x, double frequency, double q, Pass pass)
    {
        if (frequency != _frequency) (_frequency, _g) = (frequency, Math.Tan(Math.PI * Math.Clamp(frequency, 10, Buffer.Rate * 0.45) / Buffer.Rate));
        double g = _g, k = 1 / q;
        double v1 = (_a + g * (x - _b)) / (1 + g * (g + k)), v2 = _b + g * v1;
        _a = 2 * v1 - _a;
        _b = 2 * v2 - _b;
        return pass switch { Pass.Low => v2, Pass.Band => v1 * k, _ => x - k * v1 - v2 };
    }
}

public static class Dsp
{
    public static double Hz(double note) => 440 * Math.Pow(2, (note - 69) / 12);

    /// <summary>A sawtooth without the harsh false tones of a plain one.</summary>
    public static double Saw(double phase, double step)
    {
        double v = 2 * phase - 1;
        if (phase < step) { double t = phase / step; v -= t + t - t * t - 1; }
        else if (phase > 1 - step) { double t = (phase - 1) / step; v -= t * t + t + t + 1; }
        return v;
    }

    public static Buffer Filtered(this Buffer b, Pass pass, double frequency, double q = 0.707)
    {
        Filter l = default, r = default;
        // Two rounds: a loop starts with the filter already in the state it has at the end.
        for (int round = 0; round < 2; round++)
            for (int i = 0; i < b.Length; i++)
            {
                double x = l.Run(b.L[i], frequency, q, pass), y = r.Run(b.R[i], frequency, q, pass);
                if (round == 1) (b.L[i], b.R[i]) = ((float)x, (float)y);
            }
        return b;
    }

    /// <summary>The room: eight delay lines feeding each other, darker as they fade. Returns only the echoes.</summary>
    public static Buffer Reverb(Buffer dry, double seconds, double bright, double preDelay = 0.02, bool loop = true)
    {
        int[] sizes = [1557, 1789, 2053, 2311, 2617, 2903, 3253, 3571];
        var lines = sizes.Select(s => new float[s]).ToArray();
        var dampers = new double[8];
        var gains = sizes.Select(s => Math.Pow(10, -3.0 * s / Buffer.Rate / seconds)).ToArray();
        var wet = new Buffer(dry.Length);
        double low = 1 - Math.Exp(-Math.Tau * bright / Buffer.Rate);
        int pre = (int)(preDelay * Buffer.Rate), n = dry.Length;
        // Short all-pass filters blur the first echoes.
        int[] blur = [142, 107, 379, 277];
        var blurL = blur.Select(s => new float[s]).ToArray();
        var blurR = blur.Select(s => new float[s + 23]).ToArray();
        Span<double> read = stackalloc double[8];
        for (int t = loop ? 0 : n; t < 2 * n; t++)
        {
            int i = t % n, from = i - pre;
            if (from < 0) from = loop ? from + n : -1;
            double inL = from < 0 ? 0 : dry.L[from], inR = from < 0 ? 0 : dry.R[from];
            for (int k = 0; k < 4; k++) { inL = Blur(blurL[k], t, inL); inR = Blur(blurR[k], t, inR); }
            double sum = 0;
            for (int k = 0; k < 8; k++)
            {
                double v = lines[k][t % sizes[k]];
                dampers[k] += (v - dampers[k]) * low;
                read[k] = dampers[k] * gains[k];
                sum += read[k];
            }
            for (int k = 0; k < 8; k++) lines[k][t % sizes[k]] = (float)(read[k] - sum / 4 + (k % 2 == 0 ? inL : inR));
            if (t < n) continue;
            wet.L[i] = (float)((read[0] + read[2] - read[4] + read[6]) * 0.5);
            wet.R[i] = (float)((read[1] - read[3] + read[5] + read[7]) * 0.5);
        }
        return wet;

        static double Blur(float[] line, int t, double x)
        {
            int at = t % line.Length;
            double held = line[at], y = held - 0.6 * x;
            line[at] = (float)(x + 0.6 * y);
            return y;
        }
    }

    /// <summary>Echoes that jump from side to side.</summary>
    public static Buffer Echo(Buffer dry, double seconds, double feedback, double bright = 3500)
    {
        int d = (int)(seconds * Buffer.Rate), n = dry.Length;
        var wet = new Buffer(n);
        double l = 0, r = 0, low = 1 - Math.Exp(-Math.Tau * bright / Buffer.Rate);
        for (int t = 0; t < 3 * n; t++)
        {
            int i = t % n, from = ((i - d) % n + n) % n;
            l += ((dry.L[from] + dry.R[from]) * 0.5 + wet.R[from] * feedback - l) * low;
            r += (wet.L[from] * feedback - r) * low;
            (wet.L[i], wet.R[i]) = ((float)l, (float)r);
        }
        return wet;
    }

    /// <summary>Loudness as an ear weighs it, in LUFS. <paramref name="playing"/> leaves out the pauses.</summary>
    public static double Loudness(Buffer b, bool playing = false)
    {
        Buffer k = b.Copy().Filtered(Pass.High, 45), top = b.Copy().Filtered(Pass.High, 1700);
        const int block = Buffer.Rate / 5;
        var blocks = new double[b.Length / block + 1];
        for (int i = 0; i < b.Length; i++)
        {
            double l = k.L[i] + 0.58 * top.L[i], r = k.R[i] + 0.58 * top.R[i];
            blocks[i / block] += l * l + r * r;
        }
        double floor = playing ? blocks.Max() / 100 : 0;
        double sum = blocks.Where(x => x >= floor).Sum(), time = playing ? blocks.Count(x => x >= floor) * (double)block : b.Length;
        return -0.691 + 10 * Math.Log10(sum / time + 1e-12);
    }

    /// <summary>Brings the mix to a loudness and rounds off peaks before they clip.</summary>
    public static Buffer Master(Buffer b, double lufs, bool loop = true)
    {
        // Air on top and nothing below what can be heard.
        b.Add(b.Copy().Filtered(Pass.High, 3200), 0.5f);
        b.Filtered(Pass.High, 28);
        for (int pass = 0; pass < 2; pass++)
        {
            float gain = (float)Math.Pow(10, (lufs - Loudness(b)) / 20);
            b.Each(x => x * gain);
            Limit(b, 0.84f, loop);
        }
        return b;
    }

    /// <summary>Turns the volume down shortly before each peak and lets it back up slowly.</summary>
    public static void Limit(Buffer b, float ceiling, bool loop)
    {
        int n = b.Length, ahead = 220;
        var need = new float[n];
        for (int i = 0; i < n; i++) need[i] = Math.Min(1, ceiling / Math.Max(1e-6f, Math.Max(Math.Abs(b.L[i]), Math.Abs(b.R[i]))));
        var least = new float[n];
        // The lowest gain wanted within the next moments.
        var queue = new LinkedList<int>();
        for (int t = 2 * n + ahead - 1; t >= 0; t--)
        {
            int i = t % n;
            float want = !loop && t >= n ? 1 : need[i];
            while (queue.First is { } first && (first.Value >= n && !loop ? 1 : need[first.Value % n]) >= want) queue.RemoveFirst();
            queue.AddFirst(t);
            while (queue.Last!.Value > t + ahead) queue.RemoveLast();
            if (t < n) { int low = queue.Last.Value; least[i] = low >= n && !loop ? 1 : need[low % n]; }
        }
        double gain = 1, down = 1 - Math.Exp(-1.0 / 50), up = 1 - Math.Exp(-1.0 / (0.12 * Buffer.Rate));
        for (int t = loop ? 0 : n; t < 2 * n; t++)
        {
            int i = t % n;
            gain += (least[i] - gain) * (least[i] < gain ? down : up);
            if (t < n) continue;
            b.L[i] = (float)Math.Clamp(b.L[i] * gain, -ceiling, ceiling);
            b.R[i] = (float)Math.Clamp(b.R[i] * gain, -ceiling, ceiling);
        }
    }
}
