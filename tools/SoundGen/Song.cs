namespace SoundGen;

/// <summary>A piece of music that loops: instruments play into the same room and the kick makes space for itself.</summary>
public sealed class Song(string name, double bpm, int bars, int seed)
{
    private sealed record Stem(Func<Buffer> Make, double Level, double Room, double Echo, double Duck, double LowCut);

    private readonly List<Stem> _stems = [];
    private readonly List<double> _kicks = [];
    private readonly Random _random = new(seed);

    public string Name => name;
    public double Sixteenth { get; } = 15 / bpm;
    public double Bar => Sixteenth * 16;
    public int Length => (int)Math.Round(Bar * bars * Buffer.Rate);
    public double RoomSeconds { get; init; } = 2.4;
    public double RoomBright { get; init; } = 4500;
    public double EchoSixteenths { get; init; } = 3;
    public double Lufs { get; init; } = -17;

    /// <summary>A moment as bar and sixteenth, both counted from 0.</summary>
    public double At(int bar, double sixteenth = 0) => (bar * 16 + sixteenth) * Sixteenth;

    // ---- Writing music ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Reads a line such as "D5/6 r/2 F#5/8 | A5/16": pitch and length in sixteenths, r rests, bars end with |.
    /// Each bar must add up to 16, so a slip in the score is found here and not by ear.
    /// </summary>
    public List<Note> Line(int bar, string text, double power = 0.7, int shift = 0, double hold = 0.96)
    {
        var notes = new List<Note>();
        foreach (string part in text.Split('|'))
        {
            double at = 0;
            foreach (string word in part.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] halves = word.Split('/');
                double length = double.Parse(halves[1], System.Globalization.CultureInfo.InvariantCulture);
                if (halves[0] != "r")
                {
                    // Strong beats lean a little harder, and nobody plays like a machine.
                    double strong = at % 16 == 0 ? 0.06 : at % 4 == 0 ? 0.02 : -0.05;
                    notes.Add(new Note(At(bar, at) + _random.NextDouble() * 0.008, length * Sixteenth * hold, Pitch(halves[0]) + shift, power + strong + _random.NextDouble() * 0.05));
                }
                at += length;
            }
            if (Math.Abs(at - 16) > 1e-6) throw new InvalidDataException($"{name}, bar {bar}: {at} sixteenths in '{part}'");
            bar++;
        }
        return notes;
    }

    public static int Pitch(string text)
    {
        int step = "C D EF G A B".IndexOf(text[0]), sharp = text.Contains('#') ? 1 : text[1] == 'b' ? -1 : 0;
        return 12 * (text[^1] - '0' + 1) + step + sharp;
    }

    private static readonly Dictionary<string, int[]> Shapes = new()
    {
        [""] = [0, 4, 7], ["m"] = [0, 3, 7], ["5"] = [0, 7], ["7"] = [0, 4, 7, 10], ["m7"] = [0, 3, 7, 10], ["maj7"] = [0, 4, 7, 11], ["add9"] = [0, 2, 4, 7],
        ["m9"] = [0, 3, 7, 10, 14], ["maj9"] = [0, 4, 7, 11, 14], ["sus4"] = [0, 5, 7], ["sus2"] = [0, 2, 7], ["7sus4"] = [0, 5, 7, 10], ["madd9"] = [0, 2, 3, 7],
    };

    /// <summary>One chord per bar, as "D A/C# Bm7": its bass (between E1 and D#2) and the pitch classes above it.</summary>
    public static (int Bass, int[] Tones)[] Chords(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word =>
    {
        string[] halves = word.Split('/');
        int skip = halves[0].Length > 1 && halves[0][1] is '#' or 'b' ? 2 : 1;
        int root = Pitch(halves[0][..skip] + "0") % 12, bass = halves.Length > 1 ? Pitch(halves[1] + "0") % 12 : root;
        return (28 + (bass - 28 % 12 + 12) % 12, Shapes[halves[0][skip..]].Select(i => (root + i) % 12).ToArray());
    })];

    /// <summary>The chord laid out around a middle pitch, so that each voice moves little from chord to chord.</summary>
    public static int[] Voiced(int[] tones, int middle) => [.. tones.Select(t => middle - 6 + ((t - (middle - 6)) % 12 + 12) % 12).Order()];

    /// <summary>The tones of a chord going up without end, from a lowest pitch.</summary>
    public static int Climb(int[] tones, int lowest, int step)
    {
        int[] first = [.. tones.Distinct().Select(t => lowest + ((t - lowest) % 12 + 12) % 12).Order()];
        return first[step % first.Length] + 12 * (step / first.Length);
    }

    // ---- Instruments -----------------------------------------------------------------------------------------------

    // The level of an instrument is how loud it is while it plays, in decibels against the leading voice (0).

    /// <param name="duck">How much the kick pushes this instrument down, 0 to 1.</param>
    public void Record(int program, List<Note> notes, double level, double room = 0.3, double echo = 0, double duck = 0, double lowCut = 0, bool kit = false) =>
        _stems.Add(new(() => Files.Play(program, notes, kit), level, room, echo, duck, lowCut));

    public void Electronic(Action<Synth> play, double level, double room = 0.15, double echo = 0, double duck = 0, double lowCut = 0)
    {
        int own = seed * 100 + _stems.Count;
        _stems.Add(new(() => { var b = new Buffer(Length + 5 * Buffer.Rate); play(new Synth(b, own)); return b; }, level, room, echo, duck, lowCut));
    }

    /// <summary>Kick drum: also the moments at which the others make way.</summary>
    public void Kicks((int Bar, int Count, string Pattern)[] parts, double level, double deep = 47, double seconds = 0.3, double drive = 2)
    {
        Beats.AddRange(parts);
        Kicks(parts.SelectMany(p => Hits(p.Bar, p.Count, p.Pattern)).Select(h => h.Time), level, deep, seconds, drive);
    }

    /// <summary>The bars of the kick drum, which the game also feels: see <see cref="Score"/>.</summary>
    public List<(int Bar, int Count, string Pattern)> Beats { get; } = [];

    /// <summary>The kick drum as a content file, for the vibration of the boss fight.</summary>
    public string Score(string map)
    {
        var text = new System.Text.StringBuilder($$"""
            // BEATS of the music of the map "{{map}}", to vibrate in its rhythm in the boss fight. Written by tools/SoundGen, from the same score as the music.
            {
              "bpm": {{bpm}}, // beats per minute of the music; change it only together with the music
              "bars": {{bars}}, // bars of the whole tune, which repeats
              "parts": [ // stretches in which the bass drum plays

            """);
        for (int i = 0; i < Beats.Count; i++)
            text.Append($$"""
                    {
                      "bar": {{Beats[i].Bar}}, // bar where the stretch starts, from 0
                      "bars": {{Beats[i].Count}}, // how many bars it lasts
                      "pattern": "{{Beats[i].Pattern}}" // 16 letters per bar: x or X where it hits, a dot where it does not
                    }{{(i < Beats.Count - 1 ? "," : "")}}

                """);
        return text.Append("  ]\n}\n").ToString();
    }

    private void Kicks(IEnumerable<double> at, double level, double deep = 47, double seconds = 0.3, double drive = 2)
    {
        double[] when = [.. at];
        _kicks.AddRange(when);
        Electronic(s => { foreach (double t in when) s.Kick(t, 0.9, deep, seconds, drive: drive); }, level, 0.02);
    }

    /// <summary>Sixteenths of a bar where a pattern such as "x..x..x." has an x (or X, stronger), over a span of bars.</summary>
    public IEnumerable<(double Time, double Power)> Hits(int bar, int count, string pattern)
    {
        for (int b = 0; b < count; b++)
            for (int i = 0; i < 16; i++)
            {
                char c = pattern[(b * 16 + i) % pattern.Length];
                if (c != '.') yield return (At(bar + b, i), c == 'X' ? 1 : c == 'x' ? 0.7 : 0.4);
            }
    }

    public Buffer Render(Dictionary<string, double>? report = null)
    {
        int length = Length;
        var dry = new Buffer(length);
        var room = new Buffer(length);
        var echo = new Buffer(length);
        var duck = new float[length];
        foreach (double kick in _kicks)
            for (int i = 0; i < Buffer.Rate * 0.32; i++)
            {
                int at = ((int)(kick * Buffer.Rate) + i) % length;
                double k = i / (Buffer.Rate * 0.32);
                duck[at] = Math.Max(duck[at], (float)(Math.Min(1, i / 120.0) * (1 - k * k * (3 - 2 * k))));
            }
        object gate = new();
        Parallel.ForEach(_stems, new ParallelOptions { MaxDegreeOfParallelism = 2 }, stem =>
        {
            Buffer b = stem.Make().Fold(length);
            if (stem.LowCut > 0) b.Filtered(Pass.High, stem.LowCut);
            if (stem.Duck > 0) for (int i = 0; i < length; i++) { float g = 1 - duck[i] * (float)stem.Duck; b.L[i] *= g; b.R[i] *= g; }
            double gain = Math.Pow(10, (stem.Level - 20 - Dsp.Loudness(b, playing: true)) / 20);
            lock (gate)
            {
                dry.Add(b, (float)gain);
                room.Add(b, (float)(gain * stem.Room));
                echo.Add(b, (float)(gain * stem.Echo));
                report?.Add($"{_stems.IndexOf(stem):00}", Dsp.Loudness(b) + 20 * Math.Log10(gain));
            }
        });
        if (_stems.Any(s => s.Echo > 0))
        {
            Buffer echoes = Dsp.Echo(echo.Filtered(Pass.High, 250), EchoSixteenths * Sixteenth, 0.42);
            dry.Add(echoes, 0.8f);
            room.Add(echoes, 0.3f);
        }
        dry.Add(Dsp.Reverb(room.Filtered(Pass.High, 180), RoomSeconds, RoomBright), 0.55f);
        return Dsp.Master(dry, Lufs);
    }
}
