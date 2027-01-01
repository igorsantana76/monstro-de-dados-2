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

string[] monsters = ["brasito", "voltik", "nevi", "glub", "zunzo", "marombyte"];
for (int kind = 0; kind < monsters.Length; kind++)
    for (int form = 0; form < 5; form++) models[$"{monsters[kind]}_{form}"] = Models.Monster(sheet, kind, form);
Models.Cosmetics(sheet, models);
foreach (string id in new[] { "e_skeleton", "e_swarm", "e_exploder", "e_splitter", "e_shooter", "e_popup", "e_tank", "e_bigtank", "e_charger", "e_thief", "e_rage", "e_zombie",
    "boss", "boss_thorn", "boss_pharaoh", "boss_worm", "boss_zero", "boss_cooler" }) models[id] = Models.Enemy(sheet, id);
foreach (string id in Models.CaptainNames) models[id] = Models.Captain(sheet, id);
for (int level = 1; level <= 3; level++) models["armor_" + level] = Models.Armor(sheet, level);
string[] towers = ["mining", "download", "sync", "pirate", "quarantine"];
for (int i = 0; i < towers.Length; i++) models["tower_" + towers[i]] = Models.Tower(sheet, i);
foreach (string world in Models.Worlds) (models["statue_" + world], models["portal_" + world]) = (Models.Statue(sheet, world), Models.Pit(sheet, world));
foreach (string id in new[] { "zip", "cache", "copier", "seller", "goal_node", "goal_backup", "goal_guardian", "p_chest", "chest_boss" }) models[id] = Models.Structure(sheet, id);
foreach (string id in new[] { "p_xp", "p_bits", "p_heal", "p_magnet", "p_bomb", "p_freeze", "p_turbo", "p_overclock", "p_proxy", "p_stonks",
    "shot", "shot_enemy", "boomerang", "saw", "bolt", "orb", "drone", "mine", "meteor", "shard", "crown" }) models[id] = Models.Item(sheet, id);
foreach (string world in Models.Worlds)
{
    for (int v = 0; v < Models.FloorKinds; v++) { int variant = v; models[$"floor_{world}_{v}"] = Models.Tile(sheet, $"{world}_{v}", () => Models.Floor(world, variant)); }
    for (int v = 0; v < Models.LowWalls + Models.TallWalls; v++) models[$"wall_{world}_{v}"] = Models.Wall(sheet, world, v);
    for (int v = 0; v < Models.Props; v++) models[$"prop_{world}_{v}"] = Models.Prop(sheet, world, v);
    for (int v = 0; v < 2; v++) models[$"tuft_{world}_{v}"] = Models.Tuft(sheet, world, v);
    for (int v = 0; v < 3; v++) models[$"far_{world}_{v}"] = Models.Far(sheet, world, v);
    models["base_" + world] = Models.Base(sheet, world);
    models["edge_" + world] = Models.Edge(sheet, world);
    models["critter_" + world] = Models.Critter(sheet, world);
    models["flyer_" + world] = Models.Flyer(sheet, world);
    models["scrap_" + world] = Models.Scrap(sheet, world);
}
foreach (string id in Models.People) models["npc_" + id] = Models.Person(sheet, id);
foreach (string kind in new[] { "shock", "sand", "ice", "fan" }) models["tile_" + kind] = Models.Tile(sheet, kind, () => Models.Special(kind));
models["fan_blades"] = Models.FanBlades(sheet);
models["coin"] = Models.Coin(sheet);
sheet.Material("glow:snow"); // plain light for effects

Dictionary<string, Clip> clips = Clips.All();
Models.PetClips(clips);
Models.HeroClips(clips);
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
