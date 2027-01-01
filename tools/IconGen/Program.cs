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
    if (monsters.Any(m => body.Length == m.Length + 2 && body.StartsWith(m + "_", StringComparison.Ordinal) && char.IsDigit(body[^1]))) pictures["body_" + body] = bodies.Portrait(body);
    else if (body is "boss" || body.StartsWith("boss_", StringComparison.Ordinal) || body.StartsWith("e_", StringComparison.Ordinal))
    {
        pictures["body_" + body] = bodies.Face(body, 12, 12);
        pictures["portrait_" + body] = bodies.Face(body, 20, 32);
    }
    else if (body.StartsWith("npc_", StringComparison.Ordinal)) pictures["body_" + body] = bodies.Portrait(body, 14, bust: body != "npc_musgo");
    else if (body is "seller") pictures["body_" + body] = bodies.Portrait(body, 14);

// What the comics give to wear (content/cosmetics.json): its icon is its kind and its id. An effect is the icon of the weapon in the colour of the effect.
var heroes = Read("monsters.json");
foreach (JsonElement o in Read("cosmetics.json").EnumerateArray())
{
    string id = o.GetProperty("id").GetString()!, type = o.GetProperty("type").GetString()!, hero = o.GetProperty("hero").GetString()!;
    pictures[$"{type}_{id}"] = type switch
    {
        "color" => bodies.Portrait(id + "_0"), "look" => bodies.Portrait(id), "hat" => bodies.Portrait("hat_" + id, 30, bust: false), "pet" => bodies.Portrait("pet_" + id, 30, bust: false),
        _ => Recoloured(pictures["power_" + heroes.EnumerateArray().First(m => m.GetProperty("id").GetString() == hero).GetProperty("power").GetString()], o.GetProperty("color").GetString()!),
    };
}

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

JsonElement Read(string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "content", file)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;

// The same drawing in the lights and darks of another colour; outlines and greys stay as they are.
static Canvas Recoloured(Canvas from, string hex)
{
    uint to = Convert.ToUInt32(hex[1..], 16);
    float tr = to >> 16 & 255, tg = to >> 8 & 255, tb = to & 255;
    var c = new Canvas(from.Width, from.Height);
    for (int y = 0; y < from.Height; y++)
        for (int x = 0; x < from.Width; x++)
        {
            uint p = from[x, y];
            float r = p >> 24, g = p >> 16 & 255, b = p >> 8 & 255, most = MathF.Max(r, MathF.Max(g, b)), least = MathF.Min(r, MathF.Min(g, b));
            if ((p & 255) == 0 || most - least < 28) { c[x, y] = p; continue; }
            float light = (most + least) / 510f;
            // Dark of the colour, the colour, and towards white.
            float Tone(float t) => light < 0.55f ? t * (0.25f + light / 0.55f * 0.75f) : t + (255 - t) * (light - 0.55f) / 0.45f * 0.9f;
            c[x, y] = (uint)Tone(tr) << 24 | (uint)Tone(tg) << 16 | (uint)Tone(tb) << 8 | p & 255;
        }
    return c;
}
