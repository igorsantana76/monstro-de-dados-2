using System.Text.Json;
using System.Text.Json.Serialization;
using ModelGen;

// Writes assets/models/models.png and models.json: every 3D body, its pixel-art textures and its animations.
// Usage: dotnet run --project tools/ModelGen [repository root]
string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string folder = Path.Combine(root, "assets", "models");
Directory.CreateDirectory(folder);
var sheet = new Sheet();
var models = new SortedDictionary<string, Rig>(StringComparer.Ordinal);

string[] monsters = ["brasito", "voltik", "nevi", "glub", "zunzo"];
for (int kind = 0; kind < monsters.Length; kind++)
    for (int form = 0; form < 5; form++) models[$"{monsters[kind]}_{form}"] = Models.Monster(sheet, kind, form);
foreach (string id in new[] { "e_chaser", "e_swarm", "e_exploder", "e_splitter", "e_shooter", "e_popup", "e_tank", "e_bigtank", "e_charger", "e_thief", "e_rage", "e_zombie",
    "boss", "boss_thorn", "boss_pharaoh", "boss_worm", "boss_zero", "boss_cooler" }) models[id] = Models.Enemy(sheet, id);
string[] towers = ["upload", "mining", "download", "sync", "pirate", "quarantine"];
for (int i = 0; i < towers.Length; i++) models["tower_" + towers[i]] = Models.Tower(sheet, i);
foreach (string id in new[] { "zip", "cache", "copier", "contact", "goal_node", "goal_backup", "goal_guardian", "portal" }) models[id] = Models.Structure(sheet, id);
foreach (string id in new[] { "p_xp", "p_bits", "p_heal", "p_magnet", "p_bomb", "p_freeze", "p_turbo", "p_overclock", "p_proxy", "p_stonks",
    "shot", "shot_enemy", "boomerang", "saw", "bolt", "orb", "drone", "mine", "meteor", "shard", "crown" }) models[id] = Models.Item(sheet, id);
foreach (string world in new[] { "cabos", "deserto", "nucleo" })
{
    for (int v = 0; v < 5; v++)
    {
        int variant = v;
        models[$"floor_{world}_{v}"] = Models.Tile(sheet, $"{world}_{v}", () => Models.Floor(world, variant));
        models[$"wall_{world}_{v}"] = Models.Wall(sheet, world, v);
        if (v < 3) models[$"prop_{world}_{v}"] = Models.Prop(sheet, world, v);
    }
}
foreach (string kind in new[] { "shock", "sand", "ice", "fan" }) models["tile_" + kind] = Models.Tile(sheet, kind, () => Models.Special(kind));
models["fan_blades"] = Models.FanBlades(sheet);
sheet.Material("glow:snow"); // plain light for effects

Dictionary<string, Clip> clips = Clips.All();
foreach ((string name, Rig rig) in models)
    foreach (string clip in rig.Clips.Values)
        if (clip != "" && !clips.ContainsKey(clip)) throw new InvalidOperationException($"{name}: no clip {clip}");

sheet.Save(Path.Combine(folder, "models.png"));
var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
options.Converters.Add(new Rounded());
File.WriteAllText(Path.Combine(folder, "models.json"),
    JsonSerializer.Serialize(new { image = "models.png", textures = sheet.Regions, models, clips }, options) + "\n");
Console.WriteLine($"{models.Count} models, {clips.Count} clips, {sheet.Regions.Count} textures");

/// <summary>Two decimals are plenty and keep the file readable.</summary>
internal sealed class Rounded : JsonConverter<float>
{
    public override float Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.GetSingle();
    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options) => writer.WriteNumberValue(Math.Round((decimal)value, 3));
}
