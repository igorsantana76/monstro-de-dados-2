namespace SoundGen;

/// <summary>Short sounds: a clear attack, a body with some weight and a bit of the room they happen in.</summary>
public static class Effects
{
    private const Pass Low = Pass.Low, High = Pass.High, Band = Pass.Band;

    /// <param name="Peak">How strong it is written to the file; the game sets the final volume in content/sounds.json.</param>
    private sealed record Effect(string Name, double Seconds, double Room, Action<Synth> Play, Func<List<(int Program, Note[] Notes, double Gain)>>? Recorded = null, bool Soft = false);

    private static Note[] Chord(double at, double length, double power, params int[] pitches) => [.. pitches.Select(p => new Note(at, length, p, power))];
    private static Note[] Run(double each, double length, double power, params int[] pitches) => [.. pitches.Select((p, i) => new Note(i * each, length, p, power))];

    /// <summary>A bubble of sound: a pure tone that slides into its pitch from <paramref name="slide"/> semitones away.</summary>
    private static void Pop(Synth s, double at, int note, double power, double slide, double fall = 0.12) =>
        s.Fm(at, 0, note, power, 2, 0.35, 0.03, 0, fall * 1.8, 0.003, slide, 0.014);

    private static readonly Effect[] All =
    [
        // Panel: round, bouncy and short, all in the scale of D so that they agree with each other. Wood and thumb piano over a soft pop.
        new("tap", 0.32, 0.1, s => { Pop(s, 0, 74, 0.6, -7); Pop(s, 0.035, 81, 0.28, -3); }, () => [(12, [new(0.004, 0.2, 74, 0.8)], 0.8), (108, [new(0.034, 0.2, 81, 0.6)], 0.5)], true),
        new("back", 0.32, 0.1, s => { Pop(s, 0, 74, 0.5, 4); Pop(s, 0.05, 66, 0.5, 4); }, () => [(12, [new(0.004, 0.2, 74, 0.6), new(0.052, 0.2, 66, 0.7)], 0.8)], true),
        new("select", 0.26, 0.08, s => Pop(s, 0, 81, 0.6, -4, 0.09), () => [(108, [new(0.002, 0.2, 81, 0.75)], 0.7)], true),
        new("on", 0.4, 0.12, s => { Pop(s, 0, 74, 0.5, -3, 0.08); Pop(s, 0.075, 81, 0.6, -3); }, () => [(12, [new(0.002, 0.2, 74, 0.7), new(0.077, 0.2, 81, 0.8)], 0.7)], true),
        new("off", 0.4, 0.12, s => { Pop(s, 0, 78, 0.5, 2, 0.08); Pop(s, 0.075, 69, 0.55, 3); }, () => [(12, [new(0.002, 0.2, 78, 0.65), new(0.077, 0.2, 69, 0.7)], 0.7)], true),
        new("start", 1.5, 0.35, s => { int[] up = [74, 78, 81, 86]; for (int i = 0; i < 4; i++) Pop(s, i * 0.07, up[i], 0.42, -5, 0.14); Pop(s, 0.3, 90, 0.4, -2, 0.4); s.Sub(0.3, 0.1, 38, 0.4, 0.006, 0.12, 1.1); },
            () => [(12, [.. Run(0.07, 0.3, 0.8, 74, 78, 81, 86), .. Chord(0.3, 0.6, 0.8, 74, 81, 90)], 0.8), (8, Chord(0.3, 1, 0.6, 86, 90, 93), 0.5), (45, Chord(0.3, 0.4, 0.7, 50, 57, 62), 0.6)], true),
        new("buy", 0.9, 0.25, s => { Pop(s, 0, 81, 0.5, -5, 0.1); Pop(s, 0.08, 86, 0.5, -3, 0.12); Pop(s, 0.16, 93, 0.4, -2, 0.3); }, () => [(108, Run(0.08, 0.5, 0.8, 81, 86, 93), 0.7), (8, [new(0.16, 0.8, 98, 0.5)], 0.4)], true),
        new("deny", 0.36, 0.06, s => { Pop(s, 0, 57, 0.6, 2, 0.08); Pop(s, 0.09, 56, 0.6, 2, 0.1); }, () => [(12, [new(0.002, 0.1, 57, 0.6), new(0.092, 0.1, 56, 0.6)], 0.7)], true),
        new("pick", 1.0, 0.3, s => { Pop(s, 0, 74, 0.6, -10, 0.1); Pop(s, 0.075, 81, 0.5, -3, 0.14); Pop(s, 0.15, 90, 0.42, -2, 0.35); s.Sub(0, 0.03, 50, 0.3, 0.004, 0.04, 1.1); },
            () => [(12, [new(0.003, 0.3, 74, 0.85), new(0.077, 0.3, 81, 0.8)], 0.8), (108, [new(0.15, 0.6, 90, 0.75)], 0.7), (8, Chord(0.16, 0.8, 0.45, 93, 98), 0.4)], true),
        new("cards", 0.9, 0.35, s => { int[] up = [69, 74, 78]; for (int i = 0; i < 3; i++) Pop(s, i * 0.055, up[i], 0.4, -4, 0.2); s.Noise(0, 0.3, 0.05, 1500, 4500, Band, 1, 0.12, 4, 1); }, () => [(108, Run(0.055, 0.5, 0.7, 69, 74, 78), 0.7)], true),
        new("level", 1.7, 0.55, s => { s.Noise(0, 0.5, 0.16, 1200, 8000, Band, 0.9, 0.3, 4, 1); s.Sub(0.02, 0.2, 38, 0.4, 0.01, 0.15); foreach (int p in (int[])[62, 69, 74, 78]) s.Saws(0.05, 0.35, p, 0.13, 5, 0.12, 0.05, 0.3, 900, 3500, 0.2); },
            () => [(8, Run(0.075, 1, 0.85, 74, 78, 81, 86, 90), 0.9), (46, Run(0.075, 1.2, 0.8, 62, 66, 69, 74, 78), 0.6)]),
        // The draw: a wooden tick for each turn, the result (played higher the rarer it is), the great prize and the lock of a chest.
        new("tick", 0.2, 0.06, s => Pop(s, 0, 86, 0.5, -3, 0.05), () => [(12, [new(0.001, 0.1, 86, 0.7)], 0.7)], true),
        new("reveal", 1.4, 0.45, s => { s.Sub(0, 0.1, 38, 0.4, 0.005, 0.12); s.Noise(0, 0.4, 0.08, 3000, 8000, Band, 1, 0.05, 4, 1); },
            () => [(8, [.. Run(0.05, 0.9, 0.8, 74, 78, 81), .. Chord(0.15, 1, 0.8, 86, 90)], 0.9), (12, Chord(0.002, 0.4, 0.8, 62, 74), 0.6)]),
        new("jackpot", 3, 0.6, s => { s.Kick(0, 0.8, 38, 0.6, 110, 2.6); s.Noise(0, 1.6, 0.2, 7000, 2500, Band, 0.6, 0.002, 4, 1); foreach (int p in (int[])[50, 57, 62, 66, 69, 74]) s.Saws(0, 0.8, p, 0.13, 7, 0.14, 0.008, 0.5, 900, 4800, 0.4); for (int i = 0; i < 16; i++) s.Fm(0.25 + i * 0.075, 0, new[] { 93, 98, 102, 105 }[i % 4], 0.13, 1.41, 1.3, 0.04, i % 2 * 1.2 - 0.6, 0.16); },
            () => [(60, [.. Chord(0, 0.16, 1, 62, 66, 69), .. Chord(0.18, 1.2, 1, 66, 69, 74)], 0.7), (8, Run(0.06, 1.2, 0.85, 74, 78, 81, 86, 90, 93, 98), 0.8), (46, Run(0.06, 1.4, 0.8, 62, 66, 69, 74, 78, 81, 86, 90), 0.6)]),
        new("chest", 0.8, 0.3, s => { s.Metal(0, 0.12, 74, 0.25); s.Metal(0.09, 0.16, 67, 0.3); s.Kick(0.1, 0.6, 45, 0.18, 90, 2.4); s.Noise(0.1, 0.35, 0.3, 500, 1600, Band, 1.4, 0.08, 4, 0.6); }),
        // The hero.
        new("hurt", 0.55, 0.15, s => { s.Kick(0, 0.75, 52, 0.17, 130, 3); s.Noise(0, 0.13, 0.65, 1500, 320, Low, 0.9, 0.001, 3.5, 0.5); s.Saws(0, 0.05, 45, 0.35, 3, 0.4, 0.002, 0.06, 500, 1800, 0.05, 1.2, 52); s.Fm(0.01, 0, 88, 0.12, 1.41, 3, 0.05, 0.3, 0.18); }),
        new("roll", 0.42, 0.12, s => { s.Noise(0, 0.36, 0.7, 380, 1900, Band, 1.1, 0.1, 3.2, 0.8); s.Noise(0.05, 0.25, 0.2, 2500, 6000, Band, 0.8, 0.08, 4, 1); s.Sub(0.24, 0.02, 41, 0.35, 0.004, 0.03); }),
        new("heal", 1.1, 0.5, s => { for (int i = 0; i < 3; i++) s.Fm(i * 0.09, 0.05, new[] { 69, 76, 81 }[i], 0.35, 2, 0.4, 0.2, i * 0.4 - 0.4, 0.6, 0.02); s.Noise(0, 0.6, 0.08, 3000, 7000, Band, 1, 0.25, 4, 1); }),
        new("evolve", 2.6, 0.6, s =>
            {
                s.Noise(0, 0.75, 0.4, 250, 7000, Band, 1, 0.7, 8, 1);
                s.Saws(0, 0.6, 50, 0.22, 7, 0.25, 0.5, 0.05, 400, 0, q: 0.8, glideFrom: 38);
                s.Kick(0.72, 0.8, 36, 0.8, 120, 2.5); s.Noise(0.72, 1.4, 0.3, 6000, 1200, Band, 0.5, 0.002, 4, 1);
                foreach (int p in (int[])[50, 57, 62, 66, 69, 74]) s.Saws(0.72, 0.7, p, 0.16, 7, 0.14, 0.01, 0.4, 900, 4500, 0.35);
            },
            () => [(8, [.. Run(0.06, 1, 0.8, 74, 78, 81, 86, 90, 93).Select(n => n with { At = n.At + 0.74 })], 0.6)]),
        // Things picked up.
        new("gem", 0.4, 0.25, s => { s.Fm(0, 0, 86, 0.45, 2.76, 0.9, 0.03, fall: 0.2); s.Fm(0.015, 0, 98, 0.16, 1, 0.2, 0.05, fall: 0.14); }),
        new("coin", 0.5, 0.25, s => { s.Fm(0, 0, 88, 0.35, 1.41, 1.6, 0.05, -0.2, 0.18); s.Fm(0.055, 0, 95, 0.4, 1.41, 1.3, 0.06, 0.2, 0.32); s.Noise(0, 0.03, 0.12, 8000, 8000, High); }),
        new("power", 1.2, 0.45, s => { s.Saws(0, 0.22, 74, 0.3, 5, 0.12, 0.01, 0.2, 600, 4000, 0.25, 0.9, 62); foreach (int i in (int[])[0, 1, 2]) s.Fm(0.12 + i * 0.06, 0, 81 + i * 5, 0.24, 2, 0.8, 0.1, i * 0.5 - 0.5, 0.5); s.Sub(0, 0.15, 38, 0.4, 0.01, 0.1); }),
        // Attacks, one voice per kind of power. Quiet and short: they repeat all the time.
        new("fire", 0.5, 0.15, s => { s.Noise(0, 0.4, 0.8, 900, 260, Low, 0.8, 0.02, 3.6, 0.7); s.Noise(0, 0.26, 0.35, 2600, 900, Band, 0.8, 0.03, 4, 1); s.Sub(0, 0.05, 40, 0.4, 0.01, 0.07); }),
        new("zap", 0.4, 0.2, s => { for (int i = 0; i < 5; i++) s.Saws(i * 0.028, 0.012, 76 - i * 4 + i % 2 * 9, 0.35, 2, 0.7, 0.001, 0.012, 1800, 5000, 0.02, 2); s.Noise(0, 0.16, 0.45, 5200, 1800, Band, 1.4, 0.001, 4, 0.9); s.Fm(0, 0, 91, 0.2, 1.73, 4, 0.04, fall: 0.1, slide: 12); }),
        new("shot", 0.3, 0.12, s => { s.Fm(0, 0, 62, 0.55, 1, 1.4, 0.03, fall: 0.14, slide: 17, slideFall: 0.028); s.Noise(0, 0.06, 0.3, 3800, 1200, Band, 0.9); }),
        new("beam", 0.6, 0.3, s => { s.Saws(0, 0.16, 57, 0.5, 6, 0.3, 0.004, 0.1, 900, 5200, 0.12, 1.4, 69); s.Fm(0, 0.08, 81, 0.22, 0.5, 3, 0.15, fall: 0.26, slide: 5); s.Noise(0, 0.22, 0.2, 6000, 2500, Band, 0.8); }),
        new("throw", 0.36, 0.12, s => { s.Noise(0, 0.13, 0.55, 900, 2600, Band, 1.8, 0.05, 3, 0.8); s.Noise(0.12, 0.14, 0.38, 1000, 2400, Band, 1.8, 0.05, 3, 0.8, 0.3); s.Metal(0, 0.1, 81, 0.12); }),
        new("wave", 0.8, 0.3, s => { s.Kick(0, 0.7, 44, 0.3, 110, 2); s.Noise(0, 0.5, 0.5, 300, 2400, Band, 0.8, 0.05, 3.5, 1); }),
        new("dark", 0.8, 0.4, s => { s.Saws(0, 0.25, 40, 0.5, 4, 0.35, 0.06, 0.15, 260, 700, 0.2, 1.6, 47); s.Fm(0.02, 0.1, 57, 0.22, 1.5, 3.5, 0.3, -0.3, 0.45, 0.05, -5, 0.2); s.Noise(0, 0.45, 0.2, 1600, 300, Band, 1.4, 0.12, 4, 1); }),
        new("drop", 0.45, 0.25, s => { s.Fm(0, 0, 57, 0.45, 1.41, 1.5, 0.04, fall: 0.16, slide: 10, slideFall: 0.03); s.Metal(0.01, 0.14, 72, 0.16); }),
        // Enemies.
        new("kill", 0.4, 0.12, s => { s.Noise(0, 0.17, 0.6, 2400, 380, Band, 0.9, 0.001, 3.6, 0.7); s.Sub(0, 0.02, 45, 0.45, 0.003, 0.045); for (int i = 0; i < 4; i++) s.Fm(0.02 + i * 0.03, 0, new[] { 91, 84, 88, 79 }[i], 0.1, 2.76, 1.5, 0.02, i * 0.4 - 0.6, 0.08); }),
        new("blast", 1.4, 0.4, s => { s.Kick(0, 0.9, 34, 0.55, 110, 3.5); s.Noise(0, 0.9, 0.85, 3200, 130, Low, 0.7, 0.002, 4, 0.8); s.Noise(0, 0.12, 0.45, 5000, 1500, Band, 0.7, 0.001, 4, 1); for (int i = 0; i < 6; i++) s.Noise(0.12 + i * 0.07, 0.05, 0.16 - i * 0.02, 2200, 900, Band, 2, 0.001, 4, 1, i % 2 - 0.5); }),
        new("bossfell", 3.2, 0.6, s => { s.Kick(0, 1, 30, 1.4, 90, 3.5); s.Noise(0, 2.2, 0.7, 3600, 90, Low, 0.7, 0.002, 4.5, 0.9); s.Saws(0, 0.5, 38, 0.4, 6, 0.4, 0.005, 0.5, 300, 2600, 0.5, 1, 50); foreach (int i in (int[])[0, 1, 2, 3, 4]) s.Metal(0.1 + i * 0.13, 0.22 - i * 0.03, 70 - i * 3, 0.7, i % 2 - 0.5); }),
        // Warnings.
        new("warn", 1.8, 0.5, s => { foreach (double t in (double[])[0, 0.42]) { foreach (int p in (int[])[38, 50, 57]) s.Saws(t, 0.22, p, 0.3, 6, 0.18, 0.012, 0.12, 380, 2600, 0.16, 1.1); s.Kick(t, 0.6, 42, 0.3, 90, 2.4); } }),
        new("boss", 3.4, 0.7, s =>
            {
                foreach (int p in (int[])[26, 38, 45, 50, 51]) s.Saws(0.02, 1.1, p, 0.32, 7, 0.24, 0.015, 0.6, 260, 2600, 0.6, 1, p + 0.7);
                s.Kick(0, 1, 31, 1.2, 100, 3.5); s.Noise(0, 1.8, 0.35, 1800, 160, Low, 0.7, 0.003, 4, 1);
            },
            () => [(58, Chord(0.02, 1.2, 1, 38, 45, 50), 0.8), (48, Chord(0.02, 1.3, 0.95, 50, 51, 62, 63), 0.5), (47, Chord(0, 1, 1, 38, 45), 1.0)]),
        // A boss on its way: a heart, the ground, the lights failing, the fall, and the roar.
        new("heart", 0.9, 0.35, s => { s.Kick(0, 1, 31, 0.26, 70, 3); s.Noise(0, 0.1, 0.2, 260, 90, Low, 0.8, 0.004, 3, 0.3); s.Kick(0.21, 0.72, 28, 0.32, 58, 3); }),
        new("rumble", 1.6, 0.45, s => { s.Noise(0, 1.2, 0.8, 420, 70, Low, 0.8, 0.03, 3, 1); s.Kick(0, 0.8, 28, 0.6, 70, 3); foreach (int i in (int[])[0, 1, 2, 3, 4, 5]) s.Noise(0.08 + i * 0.11, 0.07, 0.28 - i * 0.03, 1500 - i * 120, 500, Band, 1.6, 0.002, 4, 0.9, i % 2 - 0.5); }),
        new("lightsout", 2.6, 0.6, s => { foreach (double t in (double[])[0, 0.42, 0.8]) { s.Kick(t, 0.6, 40, 0.18, 120, 3.4); s.Noise(t, 0.05, 0.35, 4200, 1600, Band, 1.4, 0.001, 4, 0.8); } s.Saws(0.8, 0.7, 26, 0.4, 5, 0.3, 0.02, 0.7, 900, 90, 0.7, 1, 45); s.Sub(0.8, 0.8, 26, 0.5, 0.02, 0.6, 2); }),
        new("plunge", 1.1, 0.3, s => { s.Noise(0, 0.6, 0.7, 5200, 500, Band, 1.3, 0.3, 3, 0.9); s.Saws(0, 0.4, 38, 0.3, 5, 0.3, 0.12, 0.05, 2600, 300, glideFrom: 74); }),
        new("roar", 2.8, 0.6, s =>
            {
                s.Kick(0, 1, 29, 1, 90, 3.6); s.Noise(0, 1, 0.8, 2600, 110, Low, 0.7, 0.002, 4, 0.9);
                // A throat: low voices rattling against each other, and breath over them.
                foreach (double p in (double[])[33, 33.4, 39.2, 45.1]) s.Fm(0.22, 1, p, 0.4, 0.5, 6, 0.9, fall: 0.6, slide: 5, slideFall: 0.5);
                for (int i = 0; i < 22; i++) s.Noise(0.22 + i * 0.05, 0.05, 0.42 * Math.Sin((i + 2) / 25.0 * Math.PI), 950 - i * 22, 380, Band, 1.8, 0.004, 3, 0.7, i % 2 * 0.4 - 0.2);
                s.Saws(0.22, 0.9, 28, 0.3, 6, 0.5, 0.1, 0.5, 300, 1500, 0.4, 1, 35);
            }),
        new("gift", 1.9, 0.7, s => { s.Noise(0, 1, 0.1, 3000, 8000, Band, 1, 0.5, 4, 1); },
            () => [(46, Run(0.055, 1.4, 0.75, 62, 66, 69, 74, 78, 81, 86, 90), 0.9), (8, Run(0.11, 1.2, 0.7, 81, 86, 90, 93), 0.7)]),
        // The five ults.
        new("ultready", 1.4, 0.5, s => { s.Noise(0, 0.4, 0.2, 800, 6000, Band, 1, 0.3, 5, 1); foreach (int p in (int[])[57, 64, 69]) s.Saws(0.22, 0.3, p, 0.22, 6, 0.14, 0.01, 0.25, 800, 4500, 0.25); s.Sub(0.22, 0.2, 33, 0.5, 0.01, 0.12); s.Fm(0.22, 0, 93, 0.25, 2, 1, 0.15, fall: 0.8); }),
        new("ult_meteor", 2.4, 0.5, s => { s.Noise(0, 0.6, 0.5, 4000, 500, Band, 0.9, 0.35, 5, 1); s.Saws(0, 0.45, 40, 0.3, 5, 0.3, 0.2, 0.05, 700, 0, glideFrom: 64); foreach (double t in (double[])[0.5, 0.78, 1.1]) { s.Kick(t, 0.8, 34, 0.5, 120, 3.2); s.Noise(t, 0.8, 0.6, 2600, 140, Low, 0.7, 0.002, 4, 0.9); } }),
        new("ult_storm", 2.4, 0.55, s =>
            {
                s.Noise(0, 0.09, 0.9, 6000, 2500, High, 0.7, 0.001, 3, 0.9); s.Kick(0.03, 0.8, 33, 0.9, 90, 3); s.Noise(0.03, 2, 0.8, 900, 110, Low, 0.7, 0.01, 4, 0.9);
                for (int i = 0; i < 9; i++) s.Saws(0.05 + i * 0.07 + i % 3 * 0.02, 0.014, 80 - i * 7 % 17, 0.22, 2, 0.8, 0.001, 0.015, 1500, 5000, 0.02, 2);
            }),
        new("ult_blizzard", 2.4, 0.7, s => { s.Noise(0, 2, 0.5, 900, 3200, Band, 1.6, 0.5, 4, 1); s.Sub(0, 0.3, 33, 0.5, 0.02, 0.25); for (int i = 0; i < 12; i++) s.Fm(0.05 + i * 0.07, 0, new[] { 86, 93, 98, 91, 103, 96 }[i % 6], 0.17, 3.5, 1.8, 0.05, i % 2 * 1.2 - 0.6, 0.45); }),
        new("ult_singularity", 2.8, 0.7, s => { s.Saws(0, 1.3, 28, 0.6, 6, 0.4, 0.5, 0.3, 200, 900, 0.8, 1.7, 45); s.Fm(0, 0.8, 45, 0.3, 0.5, 5, 0.9, fall: 1.3, attack: 0.4, slide: 19, slideFall: 0.5); s.Noise(0, 1.3, 0.4, 5000, 200, Band, 1.4, 1, 6, 1); s.Kick(1.25, 0.9, 29, 1, 100, 3); }),
        new("ult_swarm", 2, 0.45, s => { for (int i = 0; i < 14; i++) { s.Noise(i * 0.07, 0.13, 0.4, 1100 + i % 3 * 400, 3200, Band, 1.8, 0.04, 3, 0.8, i % 2 * 1.2 - 0.6); s.Fm(i * 0.07, 0, 69 + i % 5 * 3, 0.13, 1.41, 2, 0.04, i % 2 * 1.2 - 0.6, 0.12, slide: 8); } s.Saws(0, 0.9, 45, 0.3, 6, 0.5, 0.1, 0.3, 500, 1500, 0.5, 1.2); s.Kick(0, 0.6, 40, 0.4); }),
        // The weather of the maps strikes.
        new("thunder", 2, 0.6, s => { s.Noise(0, 0.07, 0.8, 5000, 2000, High, 0.7, 0.001, 3, 0.8); s.Noise(0.02, 1.6, 0.9, 1100, 100, Low, 0.7, 0.006, 4, 0.9); s.Kick(0.02, 0.6, 34, 0.7, 70, 3); }),
        new("pillar", 1.8, 0.7, s => { foreach (int p in (int[])[52, 59, 64, 68]) s.Saws(0, 0.35, p, 0.22, 6, 0.16, 0.004, 0.35, 700, 5000, 0.25); s.Kick(0, 0.8, 38, 0.6, 100, 2.6); s.Noise(0, 0.9, 0.3, 7000, 1500, Band, 0.7, 0.002, 4, 1); }),
        // The axe, the pose, the coin and the leaps of Marombyte.
        new("cleave", 0.6, 0.16, s => { s.Noise(0, 0.3, 0.7, 500, 2200, Band, 1.4, 0.09, 3, 0.8, -0.4); s.Noise(0.1, 0.28, 0.5, 2400, 700, Band, 1.4, 0.05, 3, 0.8, 0.4); s.Metal(0.06, 0.16, 62, 0.3); s.Sub(0.04, 0.1, 38, 0.4, 0.03, 0.08); }),
        new("pose", 1.5, 0.45, s => { s.Kick(0, 0.8, 40, 0.4, 100, 2.6); s.Metal(0.01, 0.24, 57, 0.7); s.Noise(0, 0.4, 0.3, 500, 3400, Band, 0.9, 0.04, 4, 1); },
            () => [(61, Chord(0.02, 0.5, 1, 50, 57, 62, 66), 0.9), (61, Chord(0.26, 0.9, 1, 55, 62, 67, 71), 0.9)]),
        new("flip", 0.9, 0.35, s => { s.Fm(0, 0, 93, 0.4, 2.76, 1.6, 0.12, fall: 0.5); for (int i = 0; i < 7; i++) s.Fm(0.08 + i * 0.075, 0, 96 + i % 2 * 2, 0.12, 2.76, 1.2, 0.03, i % 2 * 0.6 - 0.3, 0.08); s.Fm(0.66, 0, 86, 0.32, 2.76, 1.6, 0.06, fall: 0.2); }),
        new("chop", 1.3, 0.35, s => { s.Kick(0, 1, 34, 0.45, 120, 3.4); s.Metal(0, 0.4, 50, 0.7); s.Noise(0, 0.4, 0.7, 4200, 300, Low, 0.8, 0.002, 4, 0.8); s.Noise(0.05, 0.6, 0.3, 900, 160, Low, 0.7, 0.01, 4, 1); }),
        new("ult_guillotine", 1.9, 0.5, s => { s.Noise(0, 0.5, 0.5, 500, 4200, Band, 1.2, 0.3, 4, 1); s.Metal(0, 0.3, 64, 1); foreach (int p in (int[])[38, 45, 50]) s.Saws(0, 0.4, p, 0.3, 6, 0.24, 0.02, 0.3, 300, 2600, 0.3, 1.1); s.Kick(0, 0.7, 38, 0.4, 100, 3); }),
        new("crash", 1.7, 0.5, s => { s.Kick(0, 0.9, 36, 0.4, 100, 3.5); s.Noise(0, 0.6, 0.6, 2400, 200, Low, 0.7, 0.002, 4, 0.8); foreach (int i in (int[])[0, 1, 2]) s.Metal(i * 0.05, 0.4 - i * 0.1, 55 + i * 6, 0.9, i * 0.5 - 0.5); }),
        // The end.
        new("win", 4.2, 0.6, s => { s.Kick(0, 0.7, 40, 0.6); s.Kick(0.72, 0.8, 37, 0.9); foreach (int p in (int[])[50, 57, 62, 66, 69]) s.Saws(0.72, 1.6, p, 0.14, 7, 0.14, 0.02, 0.6, 900, 3500, 0.6); s.Noise(0.72, 2, 0.2, 8000, 4000, High, 0.7, 0.002, 4, 1); },
            () => [(48, [.. Chord(0, 0.34, 0.8, 62, 67, 71), .. Chord(0.36, 0.34, 0.85, 64, 69, 73), .. Chord(0.72, 2.2, 0.95, 62, 66, 69, 74, 78)], 0.7),
                (60, [.. Chord(0, 0.34, 0.85, 55, 59), .. Chord(0.36, 0.34, 0.9, 57, 61), .. Chord(0.72, 2.2, 1, 50, 57, 62, 66)], 0.7), (46, [.. Run(0.06, 1.6, 0.8, 74, 78, 81, 86, 90, 93).Select(n => n with { At = n.At + 0.74 })], 0.6)]),
        new("lose", 3.6, 0.8, s => { s.Sub(0, 1.4, 26, 0.6, 0.02, 0.6, 2); s.Saws(0, 1.4, 38, 0.3, 6, 0.3, 0.03, 0.7, 250, 1500, 0.7, 0.9, 40); s.Noise(0, 1.6, 0.25, 1500, 200, Low, 0.7, 0.01, 4, 1); },
            () => [(48, [.. Chord(0, 0.7, 0.75, 62, 65, 69), .. Chord(0.7, 0.7, 0.7, 60, 65, 69), .. Chord(1.4, 1.6, 0.65, 57, 62, 65)], 0.7), (0, [new(0, 1, 74, 0.6), new(0.7, 1, 72, 0.55), new(1.4, 2, 69, 0.5)], 0.9)]),
    ];

    public static IEnumerable<string> Names => All.Select(e => e.Name);

    public static Buffer Render(string name)
    {
        Effect effect = All.First(e => e.Name == name);
        var dry = new Buffer((int)(effect.Seconds * Buffer.Rate));
        effect.Play(new Synth(dry, name.Sum(c => c) + name.Length * 31));
        if (effect.Recorded is { } recorded)
            foreach ((int program, Note[] notes, double gain) in recorded()) dry.Add(Files.Play(program, notes), (float)gain);
        dry.Add(Dsp.Reverb(dry, 0.5 + effect.Room * 2.2, 4500, 0.012, loop: false), (float)effect.Room * 0.8f);
        // A soft end, whatever was still ringing.
        int fade = Math.Min(dry.Length / 3, Buffer.Rate / 3);
        for (int i = 0; i < fade; i++) { float g = (float)i / fade; g *= g; dry.L[^(i + 1)] *= g; dry.R[^(i + 1)] *= g; }
        // All peaks end at the same height, rounded a little by the limiter; the game mixes them.
        float peak = Math.Max(dry.L.Max(Math.Abs), dry.R.Max(Math.Abs));
        if (effect.Soft) dry.Filtered(Pass.Low, 7500).Each(x => x / peak * 0.8f);
        else dry.Each(x => (float)Math.Tanh(x / peak * 1.5));
        Dsp.Limit(dry, 0.84f, loop: false);
        return dry;
    }
}
