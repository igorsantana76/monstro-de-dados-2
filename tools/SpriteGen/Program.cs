using System.Text.Json;
using SpriteGen;

// Writes assets/sprites/atlas.png, and atlas.json, and logo.png. The sounds come from tools/SoundGen.
// Usage: dotnet run --project tools/SpriteGen [repository root]
string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string sprites = Path.Combine(root, "assets", "sprites");
Directory.CreateDirectory(sprites);

// Only the 2D panel uses sprites; the world's models come from tools/ModelGen.
var entries = new List<(string Name, int Frames, Func<int, Canvas> Draw)>
{
    ("stick_base", 1, _ => Sprites.StickBase()),
    ("stick_knob", 1, _ => Sprites.StickKnob()),
    ("button", 2, Sprites.Button),
};
foreach ((string name, Func<Canvas> draw) in Pads.All) entries.Add((name, 1, _ => draw()));

// Shelf packing: one strip of frames per sprite, tallest rows first.
var atlas = new Canvas(256, 128);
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

Logo.Draw().SavePng(Path.Combine(sprites, "logo.png"));

Console.WriteLine($"Wrote {entries.Count} sprites to {Path.Combine(root, "assets")}");
