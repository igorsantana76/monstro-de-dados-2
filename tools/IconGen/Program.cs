using System.Text.Json;
using IconGen;
using SpriteGen;

// Writes assets/sprites/icons.png and icons.json: a 24x24 icon for every weapon, protocol, item, offer, character and challenge.
// Run it after tools/ModelGen, whose bodies become the portraits.
// Usage: dotnet run --project tools/IconGen [repository root]
string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string sprites = Path.Combine(root, "assets", "sprites");
var bodies = new Bodies(Path.Combine(root, "assets", "models"));
var icons = new SortedDictionary<string, Art>(StringComparer.Ordinal);
Icons.Draw(icons, name => bodies.Portrait(name));

var pictures = new SortedDictionary<string, Canvas>(StringComparer.Ordinal);
foreach ((string name, Art art) in icons) pictures[name] = art.Canvas;
// The same names as the models: monster and form, npc_ and the person, e_ or boss_ and the enemy.
// Bosses and minibosses carry two faces drawn straight at their card pixels: a square one for the short cards
// of two rows, and a tall portrait for the full-height single line of up to three bosses.
string[] monsters = ["brasito", "voltik", "nevi", "glub", "zunzo", "marombyte"];
foreach (string body in bodies.Names)
    if (monsters.Any(m => body.StartsWith(m + "_", StringComparison.Ordinal))) pictures["body_" + body] = bodies.Portrait(body);
    else if (body is "boss" || body.StartsWith("boss_", StringComparison.Ordinal) || body.StartsWith("e_", StringComparison.Ordinal))
    {
        pictures["body_" + body] = bodies.Face(body, 12, 12);
        pictures["portrait_" + body] = bodies.Face(body, 20, 32);
    }
    else if (body.StartsWith("npc_", StringComparison.Ordinal)) pictures["body_" + body] = bodies.Portrait(body, 14, bust: body != "npc_musgo");
    else if (body is "seller") pictures["body_" + body] = bodies.Portrait(body, 14);

const int columns = 16, cellWidth = 24, cellHeight = 32;
var sheet = new Canvas(columns * cellWidth, (pictures.Count + columns - 1) / columns * cellHeight);
var places = new SortedDictionary<string, object>(StringComparer.Ordinal);
int next = 0;
foreach ((string name, Canvas picture) in pictures)
{
    int x = next % columns * cellWidth, y = next++ / columns * cellHeight;
    sheet.Blit(picture, x, y);
    places[name] = new { x, y, w = picture.Width, h = picture.Height, frames = 1 };
}
sheet.SavePng(Path.Combine(sprites, "icons.png"));
File.WriteAllText(Path.Combine(sprites, "icons.json"), JsonSerializer.Serialize(new { image = "icons.png", sprites = places }) + "\n");
Console.WriteLine($"Wrote {pictures.Count} icons to {sprites}");
