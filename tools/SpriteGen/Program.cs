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
string[] monsters = ["brasito", "voltik", "nevi", "glub", "zunzo"];
for (int kind = 0; kind < monsters.Length; kind++)
    for (int form = 0; form < 5; form++)
    {
        int k = kind, m = form;
        entries.Add(($"{monsters[kind]}_{form}", 4, f => World.Monster(k, m, f)));
    }
foreach (string id in new[] { "chaser", "swarm", "exploder", "splitter", "shooter", "popup", "tank", "bigtank", "charger", "thief", "rage", "zombie" })
    entries.Add(($"e_{id}", 2, f => World.Enemy(id, f)));
entries.Add(("copier", 2, World.Copier));
foreach (string id in new[] { "thorn", "pharaoh", "worm", "zero", "cooler" }) entries.Add(($"boss_{id}", 2, f => World.Boss(id, f)));
string[] goals = ["node", "backup", "guardian"];
for (int i = 0; i < goals.Length; i++)
{
    int kind = i;
    entries.Add(($"goal_{goals[i]}", 2, f => World.Objective(kind, f)));
}
entries.Add(("sand", 4, World.Sand));
entries.Add(("ice", 1, _ => World.IceTile()));
entries.Add(("fan", 3, World.Fan));
entries.Add(("boomerang", 2, World.Boomerang));
entries.Add(("saw", 2, World.Saw));
entries.Add(("drone", 2, World.Drone));
entries.Add(("mine", 2, World.Mine));
entries.Add(("button", 2, World.Button));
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
var atlas = new Canvas(512, 1024);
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
WriteLoop(Path.Combine(audio, "music_menu.wav"), 96, 220.00, [0, 3, 7, 10, 7, 3, 5, 8], [0, 0, -4, -2]);
WriteLoop(Path.Combine(audio, "music_cabos.wav"), 128, 196.00, [0, 7, 3, 7, 10, 7, 5, 3], [0, -2, -4, -5]);
WriteLoop(Path.Combine(audio, "music_deserto.wav"), 112, 174.61, [0, 1, 4, 5, 7, 5, 4, 1], [0, 1, 0, -2]);
WriteLoop(Path.Combine(audio, "music_nucleo.wav"), 140, 261.63, [12, 7, 3, 7, 12, 14, 15, 7], [0, -4, -5, -7]);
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

// A square-wave melody over a bass note per bar: 4 bars of 8 eighth notes.
static void WriteLoop(string path, int bpm, double root, int[] melody, int[] bass)
{
    const int rate = 11025;
    int step = rate * 60 / bpm / 2, samples = step * 32;
    using var writer = new BinaryWriter(File.Create(path));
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
    double lead = 0, low = 0;
    for (int i = 0; i < samples; i++)
    {
        int note = i / step, bar = note / 8;
        double frequency = root * Math.Pow(2, (melody[(note + (bar == 3 ? 2 : 0)) % 8] + bass[bar]) / 12.0);
        lead += frequency / rate;
        low += root / 2 * Math.Pow(2, bass[bar] / 12.0) / rate;
        double fade = 1 - (double)(i % step) / step;
        double value = (lead % 1 < 0.25 ? 1 : -1) * 1100 * fade + (Math.Abs(low % 1 - 0.5) * 4 - 1) * 1500 * (note % 2 == 0 ? 1 : 0.6);
        writer.Write((short)value);
    }
}
