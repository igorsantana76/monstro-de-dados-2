using System.Text;
using System.Text.Json;
using SpriteGen;

// Writes assets/sprites/atlas.png, atlas.json and assets/audio/tap.wav.
// Usage: dotnet run --project tools/SpriteGen [repository root]
string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string sprites = Path.Combine(root, "assets", "sprites");
string audio = Path.Combine(root, "assets", "audio");
Directory.CreateDirectory(sprites);
Directory.CreateDirectory(audio);

var entries = new (string Name, int Frames, Func<int, Canvas> Draw)[]
{
    ("ember_walk", 4, Sprites.Monster),
    ("floor", 4, Sprites.Floor),
    ("mote_cyan", 2, f => Sprites.Mote(f, Sprites.Cyan)),
    ("mote_violet", 2, f => Sprites.Mote(f, Sprites.Violet)),
    ("mote_lime", 2, f => Sprites.Mote(f, Sprites.Lime)),
    ("stick_base", 1, _ => Sprites.StickBase()),
    ("stick_knob", 1, _ => Sprites.StickKnob()),
};

// One row of frames per sprite.
var atlas = new Canvas(128, 256);
var metadata = new Dictionary<string, object>();
int row = 0;
foreach ((string name, int frames, Func<int, Canvas> draw) in entries)
{
    Canvas first = draw(0);
    if (first.Width * frames > atlas.Width || row + first.Height > atlas.Height)
        throw new InvalidOperationException($"{name} does not fit the atlas");
    for (int f = 0; f < frames; f++) atlas.Blit(draw(f), f * first.Width, row);
    metadata[name] = new { x = 0, y = row, w = first.Width, h = first.Height, frames };
    row += first.Height;
}
atlas.SavePng(Path.Combine(sprites, "atlas.png"));
File.WriteAllText(Path.Combine(sprites, "atlas.json"),
    JsonSerializer.Serialize(new { image = "atlas.png", sprites = metadata }, new JsonSerializerOptions { WriteIndented = true }) + "\n");

WriteTap(Path.Combine(audio, "tap.wav"));
Console.WriteLine($"Wrote {entries.Length} sprites and 1 sound to {Path.Combine(root, "assets")}");

// A two-note square-wave blip.
static void WriteTap(string path)
{
    const int rate = 22050, samples = rate * 12 / 100;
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
        double frequency = i < samples / 3 ? 660 : 990;
        double fade = 1 - (double)i / samples;
        writer.Write((short)((i * frequency / rate % 1 < 0.5 ? 1 : -1) * 7000 * fade));
    }
}
