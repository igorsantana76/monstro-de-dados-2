namespace SoundGen;

/// <summary>The four tunes, all original. General MIDI numbers: 0 piano, 8 celesta, 15 dulcimer, 42 cello, 45 pizzicato, 46 harp, 48 strings, 52 choir, 60 horns, 73 flute...</summary>
public static class Songs
{
    public static readonly (string Name, Func<Song> Write)[] All = [("music_menu", Menu), ("music_cabos", Fields), ("music_deserto", Acropolis), ("music_nucleo", Orbit)];

    /// <summary>Pads: a held chord per bar, voices moving as little as possible.</summary>
    private static List<Note> Pad(Song song, int bar, (int Bass, int[] Tones)[] chords, int middle, double power)
    {
        var notes = new List<Note>();
        for (int i = 0; i < chords.Length; i++)
            foreach (int pitch in Song.Voiced(chords[i].Tones, middle)) notes.Add(new Note(song.At(bar + i), song.Bar * 1.02, pitch, power));
        return notes;
    }

    /// <summary>A chord broken into steps of its own tones, such as "0 2 4 3", one per sixteenths given.</summary>
    private static List<Note> Broken(Song song, int bar, (int Bass, int[] Tones)[] chords, int lowest, string steps, double each, double power, double ring = 1.6)
    {
        string[] order = steps.Split(' ');
        var notes = new List<Note>();
        for (int i = 0; i < chords.Length; i++)
            for (int k = 0; k * each < 16; k++)
                if (order[k % order.Length] is not "." and var step)
                    notes.Add(new Note(song.At(bar + i, k * each), song.Sixteenth * each * ring, Song.Climb(chords[i].Tones, lowest, int.Parse(step)), power + (k % 4 == 0 ? 0.08 : 0) - k % 2 * 0.05));
        return notes;
    }

    /// <summary>Calm: a sparse piano in a wide room, warm strings coming and going.</summary>
    private static Song Menu()
    {
        var song = new Song("music_menu", 72, 20, 3) { RoomSeconds = 4.2, RoomBright = 3800, EchoSixteenths = 6, Lufs = -20 };
        var a = Song.Chords("Gmaj9 D/F# Em9 Bm7 Gmaj9 D/F# A7sus4 A");
        var b = Song.Chords("Gmaj9 A/G F#m7 Bm9 Em9 F#m7 Gmaj9 A7sus4");
        var end = Song.Chords("Gmaj9 Em9 Dadd9 Dadd9");
        const string theme = "r/4 F#5/2 A5/2 D6/8 | r/8 A5/4 E5/4 | r/4 G5/2 B5/2 F#5/8 | r/8 D5/2 E5/2 A5/4 | r/4 F#5/2 A5/2 E6/8 | D6/4 A5/12 | r/4 D5/2 E5/2 G5/8 | E5/16";
        const string answer = "D6/6 B5/2 F#5/8 | E6/6 C#6/2 A5/8 | r/4 C#6/4 A5/4 E5/4 | D5/4 F#5/4 C#6/8 | B5/6 G5/2 F#5/8 | r/4 A5/2 C#6/2 E6/8 | D6/4 B5/4 A5/4 F#5/4 | E5/8 D5/8";
        song.Record(0, [.. song.Line(0, theme, 0.5, hold: 1.5), .. song.Line(8, answer, 0.56, hold: 1.4), .. song.Line(16, "r/4 F#5/2 A5/2 D6/8 | r/8 B5/8 | r/4 A5/2 E5/2 F#5/8 | r/16", 0.42, hold: 1.6)], 0, 0.6, 0.25);
        // Left hand: open, slow arpeggios.
        song.Record(0, [.. Broken(song, 0, a, 43, "0 2 4 . 3 . . .", 2, 0.36, 5), .. Broken(song, 8, b, 43, "0 2 4 5 3 . 4 .", 2, 0.4, 5), .. Broken(song, 16, end, 43, "0 2 4 . . . . .", 2, 0.32, 6)], -6, 0.5);
        song.Record(48, [.. Pad(song, 4, a[4..], 62, 0.34), .. Pad(song, 8, b, 62, 0.44), .. Pad(song, 16, end, 62, 0.34)], -9, 0.7);
        song.Record(42, song.Line(8, "G3/16 | A3/12 B3/4 | A3/16 | F#3/12 A3/4 | B3/16 | C#4/8 A3/8 | B3/12 D4/4 | E4/8 D4/8", 0.5), -9, 0.7);
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in ((int, (int Bass, int[] Tones)[])[])[(0, a), (8, b), (16, end)])
                for (int i = 0; i < chords.Length; i++)
                {
                    foreach (int p in Song.Voiced(chords[i].Tones, 57)) s.Saws(song.At(bar + i), song.Bar * 0.9, p, 0.09, 6, 0.12, 1.4, 1.1, 620, 0, q: 0.6);
                    s.Sub(song.At(bar + i), song.Bar * 0.9, chords[i].Bass + 12, 0.16, 0.25, 0.4, 1.1);
                }
        }, -10, 0.6);
        // Far lights.
        song.Record(8, Broken(song, 8, b, 79, ". 0 . . 3 . . 1", 2, 0.24, 3), -14, 0.9, 0.6);
        return song;
    }

    /// <summary>Campos da Aurora: an open-air adventure. Flute and strings over piano, plucked strings and soft drums.</summary>
    private static Song Fields()
    {
        var song = new Song("music_cabos", 102, 44, 5) { RoomSeconds = 2.6, RoomBright = 5200, EchoSixteenths = 3, Lufs = -17 };
        var a = Song.Chords("D A/C# Bm7 G D F#m7 G A");
        var b = Song.Chords("Bm7 G D A Bm7 G Em7 A");
        var calm = Song.Chords("Gmaj7 A/G F#m7 Bm7");
        var end = Song.Chords("G A Bm7 A7sus4");
        const string theme = "A4/6 D5/2 E5/4 F#5/4 | E5/6 C#5/2 A4/8 | B4/4 D5/4 F#5/6 E5/2 | D5/12 r/4 | A4/6 D5/2 F#5/4 A5/4 | A5/6 F#5/2 E5/4 C#5/4 | B4/4 D5/4 G5/4 F#5/4 | E5/12 r/4";
        const string rise = "F#5/8 B5/6 A5/2 | B5/4 A5/4 G5/4 D5/4 | F#5/8 A5/6 F#5/2 | E5/12 C#5/4 | D5/4 F#5/4 B5/6 C#6/2 | D6/6 B5/2 G5/4 B5/4 | B5/6 A5/2 G5/4 E5/4 | A5/8 E5/4 A4/4";
        const string under = "F#4/8 A4/8 | E4/8 C#4/8 | D4/8 F#4/8 | G4/4 F#4/4 D4/8 | F#4/8 D4/8 | C#4/8 E4/8 | D4/8 B3/8 | C#4/4 E4/4 A4/8";

        song.Record(73, [.. song.Line(4, theme, 0.72), .. song.Line(12, theme, 0.76), .. song.Line(24, "D5/8 F#5/8 | E5/16 | A5/8 E5/8 | D5/12 r/4", 0.6), .. song.Line(28, theme, 0.8, 12)], 0, 0.55, 0.22);
        song.Record(48, song.Line(28, theme, 0.78), -4, 0.45);
        song.Record(49, [.. Pad(song, 12, a, 62, 0.45), .. Pad(song, 20, b[..4], 62, 0.55), .. Pad(song, 24, calm, 62, 0.4), .. Pad(song, 28, a, 62, 0.6), .. Pad(song, 36, b[4..], 62, 0.62), .. Pad(song, 40, end, 62, 0.5)], -9, 0.5, duck: 0.15);
        song.Record(48, [.. song.Line(20, string.Join('|', rise.Split('|')[..4]), 0.74), .. song.Line(36, string.Join('|', rise.Split('|')[4..]), 0.82), .. song.Line(40, "B5/8 D6/8 | C#6/12 A5/4 | F#5/16 | E5/16", 0.66)], 0, 0.5);
        song.Record(60, [.. song.Line(12, under, 0.5), .. song.Line(20, "D4/16 | B3/8 D4/8 | A3/8 D4/8 | C#4/16", 0.62), .. song.Line(28, under, 0.62), .. song.Line(36, "F#4/16 | G4/8 D4/8 | E4/8 G4/8 | A4/16", 0.68)], -7, 0.5);
        // The motor: piano and plucked strings.
        song.Record(0, [.. Broken(song, 0, end, 50, "0 2 4 2 5 4 2 4", 2, 0.5), .. Broken(song, 4, a, 50, "0 2 4 2 5 4 2 4", 2, 0.5), .. Broken(song, 12, a, 50, "0 2 4 2 5 4 2 4", 2, 0.54),
            .. Broken(song, 20, b[..4], 47, "0 3 5 3 6 5 3 5", 2, 0.58), .. Broken(song, 24, calm, 47, "0 2 4 . 5 . 3 .", 2, 0.4, 4), .. Broken(song, 28, a, 50, "0 2 4 2 5 4 2 4", 2, 0.58),
            .. Broken(song, 36, b[4..], 47, "0 3 5 3 6 5 3 5", 2, 0.62), .. Broken(song, 40, end, 50, "0 2 4 2 5 4 2 4", 2, 0.52)], -7, 0.25, 0.08, lowCut: 120);
        song.Record(45, [.. Broken(song, 4, a, 50, "0 . 2 1 . 2 . 3", 2, 0.6, 0.8), .. Broken(song, 12, a, 50, "0 . 2 1 . 2 . 3", 2, 0.66, 0.8), .. Broken(song, 28, a, 50, "0 . 2 1 3 2 . 3", 2, 0.7, 0.8)], -7, 0.35);
        song.Record(46, [.. Broken(song, 24, calm, 55, "0 1 2 3 4 5 6 7 8 7 6 5 4 3 2 1", 1, 0.5, 4), .. Broken(song, 0, end, 62, "0 . 2 . 4 . 6 .", 2, 0.42, 4)], -8, 0.6, 0.2);
        // Bass: a real one, with a deep tone under it.
        var bass = new List<Note>();
        var low = new List<(double At, double Length, int Note)>();
        foreach ((int bar, var chords, bool drive) in ((int, (int Bass, int[] Tones)[], bool)[])[(4, a, false), (12, a, true), (20, b[..4], true), (24, calm, false), (28, a, true), (36, b[4..], true), (40, end, true)])
            for (int i = 0; i < chords.Length; i++)
            {
                int note = chords[i].Bass;
                if (drive) foreach ((double t, double p) in song.Hits(bar + i, 1, "X..x..x.x..x..x.")) { bass.Add(new Note(t, song.Sixteenth * 2.4, note + 12, 0.55 + p * 0.25)); }
                else bass.Add(new Note(song.At(bar + i), song.Bar * 0.9, note + 12, 0.6));
                low.Add((song.At(bar + i), song.Bar * 0.88, note + (note < 33 ? 12 : 0)));
            }
        song.Record(33, bass, -5, 0.05, duck: 0.35);
        song.Electronic(s => { foreach (var n in low) s.Sub(n.At, n.Length, n.Note, 0.2, 0.03, 0.12); }, -5, 0, duck: 0.55);
        // Drums: soft and modern below, skins and wood above.
        song.Kicks([.. song.Hits(8, 4, "X.........x.....").Select(h => h.Time), .. song.Hits(12, 12, "X.....x...X.....").Select(h => h.Time), .. song.Hits(28, 16, "X.....x...X..x..").Select(h => h.Time)], -1, 50, 0.24, 1.4);
        song.Electronic(s =>
        {
            foreach ((double t, double p) in song.Hits(12, 12, "....X.......X...").Concat(song.Hits(28, 16, "....X.......X..o"))) { s.Clap(t, 0.16 * p); s.Snare(t, 0.2 * p, 0.16, 180, 2200); }
            foreach ((double t, double p) in song.Hits(4, 20, "x.oox.oox.oox.oo").Concat(song.Hits(28, 16, "xoxoxoxoxoxoxoxo"))) s.Shaker(t, 0.2 * p);
            foreach ((double t, double p) in song.Hits(28, 14, "..x...x...x...x.")) s.Hat(t, 0.12 * p, 0.12);
            // Wind that swells into each part.
            foreach (int bar in (int[])[3, 11, 19, 27, 35]) s.Noise(song.At(bar), song.Bar, 0.1, 500, 5000, Pass.Band, 0.8, song.Bar * 0.95, 3, 1);
        }, -5, 0.2);
        song.Record(116, [.. song.Hits(20, 4, "X..x..x.X..x..xx").Concat(song.Hits(36, 4, "X..x..x.X..x..xx")).Select(h => new Note(h.Time, 0.5, 45, 0.4 + 0.4 * h.Power)), new Note(song.At(12), 1, 41, 0.9), new Note(song.At(28), 1, 41, 0.95)], -5, 0.45);
        song.Record(0, [.. new[] { 12, 20, 28, 36 }.Select(bar => new Note(song.At(bar), 2, 49, 0.6))], -12, 0.4, kit: true);
        return song;
    }

    /// <summary>Acrópole Neon: lyre, santur and choir of an old Greek hall over a synthwave engine.</summary>
    private static Song Acropolis()
    {
        var song = new Song("music_deserto", 116, 48, 7) { RoomSeconds = 2.3, RoomBright = 4800, EchoSixteenths = 3, Lufs = -16.5 };
        var hall = Song.Chords("E5 E5 F E5");
        var a = Song.Chords("E E F E E Dm F E");
        var b = Song.Chords("Am G F E Am G F E");
        const string theme = "E5/3 F5/1 E5/2 D5/2 E5/4 B4/4 | G#4/2 A4/2 B4/4 A4/2 G#4/2 E4/4 | F4/2 A4/2 C5/4 D5/3 C5/1 A4/4 | B4/3 C5/1 B4/2 A4/2 G#4/8 | E5/3 F5/1 G#5/2 F5/2 E5/4 D5/4 | D5/2 E5/2 F5/4 E5/2 D5/2 A4/4 | C5/3 D5/1 C5/2 A4/2 F4/4 A4/4 | G#4/2 A4/2 B4/2 C5/2 B4/8";
        const string lead = "A5/6 B5/2 C6/4 E5/4 | B5/6 A5/2 G5/4 D5/4 | A5/6 G5/2 F5/4 C5/4 | G#5/8 B5/8 | C6/6 B5/2 A5/4 E5/4 | D6/6 B5/2 G5/8 | C6/4 A5/4 F5/4 A5/4 | B5/12 G#5/4";
        const string chant = "E4/8 A4/8 | D4/8 G4/8 | C4/8 F4/8 | E4/16 | A4/8 C5/8 | B4/8 G4/8 | A4/8 F4/8 | G#4/16";

        // Plucked strings of three ages: santur for the tune, lyre for the chords, a bouzouki that trembles.
        song.Record(15, [.. song.Line(4, theme, 0.74), .. song.Line(12, theme, 0.8), .. song.Line(32, theme, 0.84)], 0, 0.35, 0.22, lowCut: 180);
        song.Record(46, [.. Broken(song, 0, hall, 52, "0 1 2 3 4 3 2 1", 2, 0.62, 3), .. Broken(song, 4, a, 52, "0 . 2 . 3 . 2 .", 2, 0.5, 2.4), .. Broken(song, 28, hall, 52, "0 1 2 3 4 5 4 3 2 3 4 3 2 1 2 1", 1, 0.6, 3), .. Broken(song, 40, b, 57, "0 1 2 3 4 3 2 1", 2, 0.5, 2.4)], -6, 0.5, 0.2);
        var tremble = new List<Note>();
        foreach (Note n in song.Line(12, theme, 0.55, -12).Concat(song.Line(32, theme, 0.6, -12)))
            for (double t = 0; t < n.Length - 0.02; t += song.Sixteenth / 2) tremble.Add(new Note(n.At + t, song.Sixteenth * 0.45, n.Pitch, n.Power - (t > 0 ? 0.12 : 0)));
        song.Record(25, tremble, -8, 0.25, lowCut: 150);
        // The hall: men in open fifths, then the whole choir.
        song.Record(52, [.. Pad(song, 0, hall, 50, 0.6), .. Pad(song, 28, hall, 50, 0.66), .. Pad(song, 12, a, 60, 0.42), .. song.Line(20, chant, 0.66), .. song.Line(32, "E4/16 | E4/16 | F4/16 | E4/16 | E4/16 | F4/16 | F4/16 | E4/16", 0.55), .. song.Line(40, chant, 0.74), .. song.Line(40, chant, 0.6, -12)], -6, 0.7, duck: 0.2);
        song.Record(48, [.. Pad(song, 20, b, 60, 0.5), .. Pad(song, 40, b, 60, 0.6)], -10, 0.45, duck: 0.35);
        song.Record(60, [.. song.Line(40, chant, 0.72, -12)], -9, 0.5);

        // The engine: pulsing bass, broken chords in sixteenths and wide stabs, all breathing with the kick.
        (int Bar, (int Bass, int[] Tones)[] Chords)[] parts = [(4, a), (12, a), (20, b), (32, a), (40, b)];
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in parts)
                for (int i = 0; i < chords.Length; i++)
                    for (int k = 0; k < 16; k++)
                        if (k % 4 != 0 || bar == 4) s.Saws(song.At(bar + i, k), song.Sixteenth * 0.7, chords[i].Bass + (k % 8 == 7 ? 24 : 12), 0.24, 2, 0.06, 0.003, 0.03, 260, bar == 4 ? 500 : 1500, 0.07, 1.6);
        }, -5, 0.03, duck: 0.5);
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in parts)
                for (int i = 0; i < chords.Length; i++) s.Sub(song.At(bar + i), song.Bar * 0.95, chords[i].Bass + (chords[i].Bass < 33 ? 12 : 0), 0.22, 0.02, 0.05);
        }, -6, 0, duck: 0.75);
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in parts[1..])
                for (int i = 0; i < chords.Length; i++)
                    for (int k = 0; k < 16; k++)
                    {
                        int[] walk = [0, 2, 1, 3, 2, 4, 3, 5];
                        double open = 700 + 1900 * (0.5 - 0.5 * Math.Cos(Math.Tau * (i + k / 16.0) / 8));
                        s.Saws(song.At(bar + i, k), song.Sixteenth * 0.5, Song.Climb(chords[i].Tones, 64, walk[k % 8]), 0.1, 2, 0.1, 0.002, 0.05, 300, open, 0.09, 1.3);
                    }
        }, -11, 0.2, 0.35, duck: 0.4, lowCut: 250);
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in ((int, (int Bass, int[] Tones)[])[])[(20, b), (40, b)])
                for (int i = 0; i < chords.Length; i++)
                    foreach (int p in Song.Voiced(chords[i].Tones, 62)) s.Saws(song.At(bar + i), song.Bar * 0.96, p, 0.12, 7, 0.16, 0.03, 0.15, 1500, 900, 0.5, 0.6);
            foreach (Note n in song.Line(20, lead, 0.7).Concat(song.Line(40, lead, 0.8))) s.Saws(n.At, n.Length * 0.92, n.Pitch, 0.24, 5, 0.09, 0.012, 0.12, 2300, 2200, 0.25, 0.9, n.Pitch - 1, 0.16);
        }, -2, 0.28, 0.25, duck: 0.4, lowCut: 160);

        song.Kicks([.. song.Hits(4, 24, "X...X...X...X...").Select(h => h.Time), .. song.Hits(32, 16, "X...X...X...X...").Select(h => h.Time)], -3, 48, 0.26, 2.2);
        song.Electronic(s =>
        {
            foreach ((double t, double p) in song.Hits(12, 16, "....X.......X...").Concat(song.Hits(32, 16, "....X.......X...")))
            {
                s.Snare(t, 0.42 * p, 0.2, 185, 2300);
                s.Clap(t, 0.22 * p);
                s.Noise(t, 0.26, 0.2 * p, 1900, 1500, Pass.Band, 0.5, 0.004, 0.6, 1); // the room of the eighties, shut at once
            }
            foreach ((double t, double p) in song.Hits(4, 24, "..x...x...x...x.").Concat(song.Hits(32, 16, "oox.oox.oox.ooxo"))) s.Hat(t, 0.2 * p, p > 0.5 ? 0.11 : 0.04);
            foreach (int bar in (int[])[11, 19, 31, 39]) s.Noise(song.At(bar), song.Bar, 0.16, 400, 7000, Pass.Band, 1, song.Bar * 0.96, 3, 1);
            foreach (int bar in (int[])[4, 12, 20, 32, 40]) s.Noise(song.At(bar), 2.2, 0.2, 7000, 2500, Pass.High, 0.7, 0.002, 4, 0.9);
        }, -6, 0.18);
        // Frame drums and finger cymbals keep the feast going.
        song.Record(116, [.. song.Hits(0, 4, "X.....x...x.....").Concat(song.Hits(28, 4, "X..x..x.X..x.xxx")).Concat(song.Hits(40, 8, "X.....x...X..x..")).Select(h => new Note(h.Time, 0.5, 43, 0.4 + 0.45 * h.Power))], -6, 0.5);
        song.Record(0, [.. song.Hits(4, 44, "x..ox.o.x..ox.oo").Select(h => new Note(h.Time, 0.2, h.Power > 0.5 ? 64 : 63, 0.3 + 0.4 * h.Power))], -12, 0.25, kit: true);
        return song;
    }

    /// <summary>Órbita Partida: a wrecked station. Slow broken beat, growling bass, glass, cello and far voices.</summary>
    private static Song Orbit()
    {
        var song = new Song("music_nucleo", 88, 36, 11) { RoomSeconds = 4.4, RoomBright = 5000, EchoSixteenths = 3, Lufs = -17 };
        var drift = Song.Chords("Cm Cm Abmaj7 Gsus4");
        var a = Song.Chords("Cm9 Cm9 Abmaj7 Abmaj7 Fm9 Fm9 Dbmaj7 G");
        var b = Song.Chords("Cm Gm/Bb Abmaj7 Eb Fm9 Cm Dbmaj7 G");
        const string theme = "G4/8 C5/4 D5/4 | Eb5/10 D5/2 C5/4 | C5/8 G4/8 | r/4 Ab4/4 Bb4/4 C5/4 | G4/8 Ab4/4 C5/4 | Eb5/6 C5/2 Ab4/8 | F5/8 C5/4 Ab4/4 | B4/12 D5/4";
        const string rise = "Eb5/6 G5/2 C6/8 | Bb5/8 G5/4 D5/4 | C6/6 Bb5/2 Ab5/4 G5/4 | G5/12 Bb5/4 | Ab5/6 G5/2 F5/4 C5/4 | Eb5/8 G5/8 | F5/6 Ab5/2 C6/8 | B5/8 G5/4 D5/4";

        song.Record(42, [.. song.Line(4, theme, 0.68, -12), .. song.Line(12, theme, 0.76, -12), .. song.Line(24, rise, 0.7, -24)], 0, 0.5, 0.12);
        song.Record(48, [.. song.Line(24, rise, 0.8), .. Pad(song, 12, a, 60, 0.45), .. song.Line(12, theme, 0.55)], -4, 0.55, duck: 0.15);
        song.Record(52, [.. Pad(song, 0, drift, 60, 0.46), .. Pad(song, 20, drift, 60, 0.5), .. Pad(song, 24, b, 60, 0.6), .. Pad(song, 32, drift, 60, 0.46)], -8, 0.9);
        // Heavy brass, like a hull bending.
        song.Record(58, [.. new[] { (12, 36), (16, 41), (24, 36), (28, 41), (30, 37) }.SelectMany(x => new[] { new Note(song.At(x.Item1), song.Bar * 0.8, x.Item2, 0.8), new Note(song.At(x.Item1), song.Bar * 0.8, x.Item2 + 7, 0.7) })], -7, 0.5);
        // Glass: a pattern of five over the four of the bar, so it never falls in the same place.
        int[] steps = [0, 2, 1, 0, 3];
        song.Electronic(s =>
        {
            foreach ((int bar, var chords, double power) in ((int, (int Bass, int[] Tones)[], double)[])[(0, drift, 0.13), (4, a, 0.13), (12, a, 0.15), (20, drift, 0.17), (24, b, 0.14), (32, drift, 0.12)])
                for (int i = 0; i < chords.Length; i++)
                    for (int k = 0; k < 8; k++)
                    {
                        int turn = (i * 8 + k) % 5;
                        if (turn == 3) continue;
                        s.Fm(song.At(bar + i, k * 2), 0.05, Song.Climb(chords[i].Tones, 72, steps[turn]), power, 3.5, 1.4, 0.12, turn * 0.3 - 0.6, 0.7);
                    }
        }, -6, 0.6, 0.5);
        // A slow cold pad and the growl under everything.
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in ((int, (int Bass, int[] Tones)[])[])[(0, drift), (4, a), (12, a), (20, drift), (24, b), (32, drift)])
                for (int i = 0; i < chords.Length; i++)
                    foreach (int p in Song.Voiced(chords[i].Tones, 55)) s.Saws(song.At(bar + i), song.Bar * 0.92, p, 0.1, 6, 0.18, 0.7, 0.6, 700, 0, q: 0.7);
        }, -10, 0.5, duck: 0.3);
        song.Electronic(s =>
        {
            foreach ((int bar, var chords) in ((int, (int Bass, int[] Tones)[])[])[(4, a), (12, a), (24, b)])
                for (int i = 0; i < chords.Length; i++)
                {
                    int note = chords[i].Bass + (chords[i].Bass < 31 ? 12 : 0);
                    foreach ((double t, double p) in song.Hits(bar + i, 1, "X.........x..x..")) s.Saws(t, song.Sixteenth * (p > 0.8 ? 8 : 2.4), note + 12, 0.26, 3, 0.22, 0.01, 0.08, 190, 1100 * p, 0.22, 1.5);
                    s.Sub(song.At(bar + i), song.Bar * 0.94, note, 0.26, 0.02, 0.06, 2);
                }
            foreach (int bar in (int[])[0, 20, 32]) for (int i = 0; i < 4; i++) s.Sub(song.At(bar + i), song.Bar * 0.98, drift[i].Bass < 31 ? drift[i].Bass + 12 : drift[i].Bass, 0.2, 0.3, 0.2, 1.2);
        }, -4, 0.06, duck: 0.6);
        // The beat staggers, half as slow as the pulse.
        song.Kicks([.. song.Hits(4, 8, "X.........x.....").Select(h => h.Time), .. song.Hits(12, 8, "X..x......x.....X.....x...x..x..").Select(h => h.Time), .. song.Hits(24, 8, "X..x......x.....X.....x...x..x..").Select(h => h.Time)], -1, 43, 0.36, 2.6);
        song.Electronic(s =>
        {
            foreach ((double t, double p) in song.Hits(4, 16, "........X.......").Concat(song.Hits(24, 8, "........X......o"))) { s.Snare(t, 0.5 * p, 0.28, 160, 1900); s.Metal(t, 0.12 * p, 62, 0.5); }
            foreach ((double t, double p) in song.Hits(12, 8, "x.xox.xxx.xox.oo").Concat(song.Hits(24, 8, "x.xox.xxx.xoxooo"))) s.Hat(t, 0.15 * p, 0.045, 0.25);
            foreach ((double t, double p) in song.Hits(4, 28, "......x.......o...o.......x....."))  s.Metal(t, 0.16 * p, 74, 0.35, 0.6);
            // Something still calls from the wreck.
            for (int bar = 0; bar < 36; bar += 4) s.Fm(song.At(bar, 12), 0.1, 96, 0.05, 1, 0.3, 0.1, -0.5, 0.35);
            foreach (int bar in (int[])[11, 19, 23]) s.Noise(song.At(bar), song.Bar, 0.13, 200, 3500, Pass.Band, 1.4, song.Bar * 0.97, 3, 1);
            foreach (int bar in (int[])[4, 12, 24, 32]) { s.Kick(song.At(bar), 0.5, 32, 1.4, 60, 3); s.Noise(song.At(bar), 2.6, 0.2, 2600, 300, Pass.Low, 0.7, 0.002, 4, 1); }
        }, -2, 0.3, 0.1);
        return song;
    }
}
