using System.Text;
using System.Text.Json;
using SpriteGen;

// Writes assets/sprites/atlas.png, atlas.json and the sounds and tunes of assets/audio.
// Usage: dotnet run --project tools/SpriteGen [repository root]
string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string sprites = Path.Combine(root, "assets", "sprites");
string audio = Path.Combine(root, "assets", "audio");
Directory.CreateDirectory(sprites);
Directory.CreateDirectory(audio);

// Only the 2D panel uses sprites; the world's models come from tools/ModelGen.
var entries = new List<(string Name, int Frames, Func<int, Canvas> Draw)>
{
    ("stick_base", 1, _ => Sprites.StickBase()),
    ("stick_knob", 1, _ => Sprites.StickKnob()),
    ("button", 2, Sprites.Button),
};

// Shelf packing: one strip of frames per sprite, tallest rows first.
var atlas = new Canvas(256, 64);
var metadata = new SortedDictionary<string, object>(StringComparer.Ordinal);
int x = 0, row = 0, shelf = 0;
foreach ((string name, int frames, Func<int, Canvas> draw) in entries)
{
    Canvas first = draw(0);
    int width = first.Width * frames;
    if (x + width > atlas.Width) { x = 0; row += shelf + 1; shelf = 0; }
    if (width > atlas.Width || row + first.Height > atlas.Height)
        throw new InvalidOperationException($"{name} does not fit the atlas");
    for (int f = 0; f < frames; f++) atlas.Blit(draw(f), x + f * first.Width, row);
    metadata[name] = new { x, y = row, w = first.Width, h = first.Height, frames };
    x += width + 1;
    shelf = Math.Max(shelf, first.Height);
}
atlas.SavePng(Path.Combine(sprites, "atlas.png"));
File.WriteAllText(Path.Combine(sprites, "atlas.json"),
    JsonSerializer.Serialize(new { image = "atlas.png", sprites = metadata }, new JsonSerializerOptions { WriteIndented = true }) + "\n");

// One short looping tune for the menu and one per map.
// Notes are steps of the scale from the root, one per eighth; "." rests and "-" lets the last one ring.
WriteSong("music_menu", 76, 293.66, [0, 2, 4, 7, 9], [0, -5, -3, -7], "7...4.5. ....2.4. 0...4.3. ....1.2.", "piano", 0, 0.5);
WriteSong("music_cabos", 104, 293.66, [0, 2, 4, 7, 9], [0, -3, -5, -7, 0, 5, -3, -5], "4.5.7..5 4...2.4. 5.4.2..0 2....... 7.5.9..7 5...4.5. 7.5.4..2 0.......", "piano", 1, 0.7);
WriteSong("music_deserto", 112, 220.00, [0, 1, 4, 5, 7, 8, 10], [0, 0, 1, 0, -4, -2, 1, 0], "7-45..42 1-2...0. 5-42..12 4....... 7-89..87 6-75...4 5-42..1- 0.......", "lyre", 2, 0.7);
WriteSong("music_nucleo", 92, 130.81, [0, 2, 3, 7, 8, 11], [0, 0, -4, -4, 3, 3, -1, -1], "0.3.5.7. 8...7... 0.2.5.6. 7....... 3.5.8.9. 9...8... 2.4.5.7. 5.......", "glass", 3, 0.7);
WriteTones(Path.Combine(audio, "tap.wav"), 0.12, 660, 990, 990);
WriteTones(Path.Combine(audio, "hit.wav"), 0.08, 200, 140, 90);
WriteTones(Path.Combine(audio, "level.wav"), 0.4, 523, 659, 1046);
WriteTones(Path.Combine(audio, "warn.wav"), 0.45, 220, 165, 220);
Console.WriteLine($"Wrote {entries.Count} sprites and 4 sounds to {Path.Combine(root, "assets")}");

// Square-wave blips of three notes.
static void WriteTones(string path, double seconds, params int[] notes)
{
    const int rate = 22050;
    int samples = (int)(rate * seconds);
    using var writer = new BinaryWriter(File.Create(path));
    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
    writer.Write(36 + samples * 2);
    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
    writer.Write(16);
    writer.Write((short)1); // PCM
    writer.Write((short)1); // mono
    writer.Write(rate);
    writer.Write(rate * 2);
    writer.Write((short)2);
    writer.Write((short)16);
    writer.Write(Encoding.ASCII.GetBytes("data"));
    writer.Write(samples * 2);
    for (int i = 0; i < samples; i++)
    {
        double frequency = notes[i * notes.Length / samples];
        double fade = 1 - (double)i / samples;
        writer.Write((short)((i * frequency / rate % 1 < 0.5 ? 1 : -1) * 6000 * fade));
    }
}

// A tune that loops without a seam: melody, chords broken in eighths, bass and drums. Tails that pass the end ring on at the start.
void WriteSong(string name, int bpm, double root, int[] scale, int[] chords, string melody, string voice, int beat, double loud)
{
    const int rate = 11025;
    int step = rate * 60 / bpm / 2, samples = step * 8 * chords.Length;
    var mix = new double[samples];
    var noise = new Random(7);
    string notes = melody.Replace(" ", "");
    for (int i = 0; i < chords.Length * 8; i++)
    {
        int bar = i / 8, at = i * step;
        double floor = root * Math.Pow(2, chords[bar] / 12.0);
        if (i < notes.Length && char.IsDigit(notes[i])) Note(at, Pitch(notes[i] - '0'), voice, 0.32, voice == "glass" ? 2.4 : 1.5);
        // Broken chord, softer.
        int[] shape = voice switch { "piano" => [0, 7, 12, 16, 12, 7, 12, 7], "lyre" => [0, 7, 12, 7, 0, 7, 13, 12], _ => [0, 12, 7, 15, 0, 12, 19, 7] };
        if (beat != 0 || i % 2 == 0) Note(at, floor / (voice == "glass" ? 1 : 2) * Math.Pow(2, shape[i % 8] / 12.0), voice == "lyre" ? "lyre" : "soft", 0.13, 0.7);
        // Bass.
        if (beat switch { 0 => i % 8 == 0, 1 => i % 4 == 0, 2 => i % 8 is 0 or 3 or 6, _ => i % 8 is 0 or 5 }) Note(at, floor / 4 * (voice == "glass" ? 2 : 1), beat == 1 || beat == 0 ? "soft" : "saw", 0.3, beat == 2 ? 0.5 : 1.4);
        // Drums.
        if (beat == 2 && i % 4 == 0 || beat == 3 && i % 8 is 0 or 7 || beat == 1 && i % 8 == 0) Drum(at, 120, 0.34, 0.16);
        if (beat >= 2 && i % 8 == 4) Hiss(at, 0.16, 0.12);
        if (beat is 1 or 2 && i % 2 == 1) Hiss(at, 0.045, 0.03);
    }
    Save();

    double Pitch(int degree) => root * Math.Pow(2, (scale[degree % scale.Length] + 12 * (degree / scale.Length)) / 12.0);

    void Note(int from, double frequency, string kind, double power, double seconds)
    {
        int length = (int)(rate * seconds * 1.6);
        for (int i = 0; i < length; i++)
        {
            double t = (double)i / rate, w = Math.Tau * frequency * t, fade = Math.Exp(-t * 3.2 / seconds) * Math.Min(1, i / 40.0) * Math.Min(1, (length - i) / 200.0);
            double v = kind switch
            {
                "piano" => Math.Sin(w) + 0.45 * Math.Sin(2 * w) * Math.Exp(-t * 3) + 0.2 * Math.Sin(3 * w) * Math.Exp(-t * 6),
                "lyre" => 0.8 * Math.Sin(w) + 0.5 * Math.Sin(2 * w + 0.4) * Math.Exp(-t * 4) + 0.35 * Math.Sin(3 * w) * Math.Exp(-t * 7) + 0.25 * Math.Sin(5 * w) * Math.Exp(-t * 12),
                "glass" => Math.Sin(w + 1.6 * Math.Sin(w * 3.01) * Math.Exp(-t * 2.4)) * (0.85 + 0.15 * Math.Sin(t * 30)),
                "saw" => 0.7 * Math.Sin(w) + 0.4 * Math.Sin(2 * w) + 0.28 * Math.Sin(3 * w) + 0.2 * Math.Sin(4 * w),
                _ => Math.Sin(w) + 0.15 * Math.Sin(2 * w),
            };
            mix[(from + i) % samples] += v * power * fade;
        }
        // An echo gives the places some air.
        if (power < 0.3 || kind is "saw" or "soft") return;
        for (int k = 1; k <= 2; k++) for (int i = 0; i < length; i++) { double t = (double)i / rate; mix[(from + i + k * step * 3 / 2) % samples] += Math.Sin(Math.Tau * frequency * t) * power * 0.24 / k * Math.Exp(-t * 4 / seconds) * Math.Min(1, i / 60.0) * Math.Min(1, (length - i) / 200.0); }
    }

    void Drum(int from, double frequency, double power, double seconds)
    {
        double phase = 0;
        for (int i = 0; i < rate * seconds * 2; i++) { double t = (double)i / rate; phase += (45 + frequency * Math.Exp(-t * 30)) / rate; mix[(from + i) % samples] += Math.Sin(Math.Tau * phase) * power * Math.Exp(-t * 3 / seconds); }
    }

    void Hiss(int from, double power, double seconds)
    {
        for (int i = 0; i < rate * seconds * 2; i++) mix[(from + i) % samples] += (noise.NextDouble() * 2 - 1) * power * Math.Exp(-(double)i / rate * 3 / seconds);
    }

    void Save()
    {
        double most = mix.Max(Math.Abs);
        using var writer = new BinaryWriter(File.Create(Path.Combine(audio, name + ".wav")));
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + samples * 2);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(samples * 2);
        foreach (double v in mix) writer.Write((short)(v / most * 5200 * loud));
    }
}
