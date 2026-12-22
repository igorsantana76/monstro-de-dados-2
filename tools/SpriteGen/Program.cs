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

var entries = new List<(string Name, int Frames, Func<int, Canvas> Draw)>
{
    ("floor", 4, Sprites.Floor),
    ("cable", 1, _ => World.Cable()),
    ("shock", 2, World.Shock),
    ("stick_base", 1, _ => Sprites.StickBase()),
    ("stick_knob", 1, _ => Sprites.StickKnob()),
    ("boss", 2, World.Boss),
    ("portal", 4, World.Portal),
    ("zip", 1, _ => World.Zip()),
    ("cache", 1, _ => World.Cache()),
    ("orb", 2, World.Orb),
    ("shot", 2, f => World.Shot(false, f)),
    ("shot_enemy", 2, f => World.Shot(true, f)),
    ("crown", 1, _ => World.Crown()),
    ("font", 1, _ => Font.Sheet()),
};
string[] monsters = ["brasito", "voltik", "nevi"];
for (int kind = 0; kind < monsters.Length; kind++)
    for (int form = 0; form < 5; form++)
    {
        int k = kind, m = form;
        entries.Add(($"{monsters[kind]}_{form}", 4, f => World.Monster(k, m, f)));
    }
foreach (string id in new[] { "chaser", "swarm", "exploder", "splitter", "shooter", "popup", "tank", "bigtank" })
    entries.Add(($"e_{id}", 2, f => World.Enemy(id, f)));
entries.Add(("copier", 2, World.Copier));
entries.Add(("contact", 2, World.Contact));
string[] towers = ["upload", "mining", "download", "sync", "pirate", "quarantine"];
for (int i = 0; i < towers.Length; i++)
{
    int kind = i;
    entries.Add(($"tower_{towers[i]}", 3, f => World.Tower(kind, f)));
}
foreach (string id in new[] { "xp", "bits", "heal", "magnet", "bomb", "freeze", "turbo", "overclock", "proxy", "stonks" })
    entries.Add(($"p_{id}", 2, f => World.Pickup(id, f)));

// Shelf packing: one strip of frames per sprite, tallest rows first.
var atlas = new Canvas(512, 512);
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
