using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Core;

public sealed record Branch(string Name, string Text, string Stat, float Value, string Stat2, float Value2);
public sealed record MonsterDef(string Id, string Name, string Text, string Power, float MaxHp, string PassiveStat,
    float PassivePerLevel, float SpeedToDamage, Dictionary<string, float> BaseStats, Branch[] Branches);
public sealed record UploadDef(string Stat, float Value);
public sealed record PowerDef(string Id, string Name, string Text, string Behavior, float Damage, float DamagePerLevel,
    float Cooldown, float Range, int Count, int CountEvery);
public sealed record EnemyDef(string Id, string Name, string Sprite, float Hp, float Speed, float Damage, int Xp,
    float Radius, string Behavior, float From, int Weight);
public sealed record ProtocolDef(string Id, string Name, string Stat, float Value, string Text);
public sealed record ModuleDef(string Id, string Name, int Rarity, string Stat, float Value, string Text,
    string? Stat2 = null, float Value2 = 0);

public sealed record ShopDef(string Id, string Name, string Text, int[] Costs, string Stat, float Value);
public sealed record MissionDef(string Id, string Name, string Type, int Target, int Reward);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true,
    // Comments document every value; an unknown field is a typo and is reported.
    ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Balance))]
[JsonSerializable(typeof(Combat))]
[JsonSerializable(typeof(Drops))]
[JsonSerializable(typeof(WorldConfig))]
[JsonSerializable(typeof(Cards))]
[JsonSerializable(typeof(Pilot))]
[JsonSerializable(typeof(Economy))]
[JsonSerializable(typeof(UploadDef[]))]
[JsonSerializable(typeof(MonsterDef[]))]
[JsonSerializable(typeof(PowerDef[]))]
[JsonSerializable(typeof(EnemyDef[]))]
[JsonSerializable(typeof(ProtocolDef[]))]
[JsonSerializable(typeof(ModuleDef[]))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(ShopDef[]))]
[JsonSerializable(typeof(MissionDef[]))]
internal sealed partial class ContentJson : JsonSerializerContext;

/// <summary>Everything read from content/*.json, checked once at start-up.</summary>
public sealed class Content
{
    public static readonly string[] Behaviors = ["arc", "chain", "orbit", "homing", "zone", "beam"];
    public static readonly string[] EnemyBehaviors = ["chase", "explode", "split", "shoot", "popup", "boss"];

    public required Balance Balance { get; init; }
    public required Combat Combat { get; init; }
    public required Drops Drops { get; init; }
    public required WorldConfig World { get; init; }
    public required Cards Cards { get; init; }
    public required Pilot Autopilot { get; init; }
    public required Economy Economy { get; init; }
    public required UploadDef[] Uploads { get; init; }
    public required MonsterDef[] Monsters { get; init; }
    public required PowerDef[] Powers { get; init; }
    public required EnemyDef[] Enemies { get; init; }
    public required ProtocolDef[] Protocols { get; init; }
    public required ModuleDef[] Modules { get; init; }
    public required Dictionary<string, string> Strings { get; init; }
    public required ShopDef[] Shop { get; init; }
    public required MissionDef[] Missions { get; init; }

    public string Text(string key) => Strings.TryGetValue(key, out string? value)
        ? value : throw new InvalidDataException($"content/strings.json: missing field '{key}'");

    public string Text(string key, object argument) => Text(key).Replace("{0}", argument.ToString());

    public int EnemyIndex(string id) => Array.FindIndex(Enemies, e => e.Id == id);

    /// <summary>The files that make up the content, all inside one folder.</summary>
    public static readonly string[] Files =
    [
        "balance.json", "combat.json", "drops.json", "world.json", "cards.json", "autopilot.json", "economy.json", "upload.json",
        "monsters.json", "powers.json", "enemies.json", "protocols.json", "modules.json", "shop.json", "missions.json", "strings.json",
    ];

    public static Content Load(string directory) => Load(file => File.ReadAllText(Path.Combine(directory, file)));

    public static Content Load(Func<string, string> read)
    {
        T Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        {
            try
            {
                return JsonSerializer.Deserialize(read(file), type)
                    ?? throw new InvalidDataException($"{file}: file is empty");
            }
            catch (JsonException error) { throw new InvalidDataException($"{file}: {error.Message}", error); }
        }

        var content = new Content
        {
            Balance = Read("balance.json", ContentJson.Default.Balance),
            Combat = Read("combat.json", ContentJson.Default.Combat),
            Drops = Read("drops.json", ContentJson.Default.Drops),
            World = Read("world.json", ContentJson.Default.WorldConfig),
            Cards = Read("cards.json", ContentJson.Default.Cards),
            Autopilot = Read("autopilot.json", ContentJson.Default.Pilot),
            Economy = Read("economy.json", ContentJson.Default.Economy),
            Uploads = Read("upload.json", ContentJson.Default.UploadDefArray),
            Monsters = Read("monsters.json", ContentJson.Default.MonsterDefArray),
            Powers = Read("powers.json", ContentJson.Default.PowerDefArray),
            Enemies = Read("enemies.json", ContentJson.Default.EnemyDefArray),
            Protocols = Read("protocols.json", ContentJson.Default.ProtocolDefArray),
            Modules = Read("modules.json", ContentJson.Default.ModuleDefArray),
            Strings = Read("strings.json", ContentJson.Default.DictionaryStringString),
            Shop = Read("shop.json", ContentJson.Default.ShopDefArray),
            Missions = Read("missions.json", ContentJson.Default.MissionDefArray),
        };
        content.Validate();
        return content;
    }

    private void Validate()
    {
        static void Check(bool ok, string where)
        {
            if (!ok) throw new InvalidDataException($"invalid content: {where}");
        }
        static void Stat(string? stat, string where) => Check(stat is null || Stats.Exists(stat), $"{where}: unknown stat '{stat}'");

        foreach (PowerDef p in Powers)
        {
            Check(Behaviors.Contains(p.Behavior), $"powers.json {p.Id}: behavior");
            Check(p.Cooldown > 0, $"powers.json {p.Id}: cooldown");
        }
        foreach (MonsterDef m in Monsters)
        {
            Check(Powers.Any(p => p.Id == m.Power), $"monsters.json {m.Id}: power");
            Check(m.Branches.Length == 4, $"monsters.json {m.Id}: branches must have 4 entries");
            Stat(m.PassiveStat, $"monsters.json {m.Id}");
            foreach (Branch b in m.Branches) { Stat(b.Stat, $"monsters.json {m.Id}"); Stat(b.Stat2, $"monsters.json {m.Id}"); }
        }
        foreach (EnemyDef e in Enemies)
        {
            Check(EnemyBehaviors.Contains(e.Behavior), $"enemies.json {e.Id}: behavior");
            Check(e.Hp > 0 && e.Radius > 0, $"enemies.json {e.Id}: hp/radius");
        }
        Check(EnemyIndex("root") >= 0, "enemies.json: boss 'root'");
        foreach (ProtocolDef p in Protocols) Stat(p.Stat, $"protocols.json {p.Id}");
        foreach (ModuleDef m in Modules)
        {
            Stat(m.Stat, $"modules.json {m.Id}");
            Stat(m.Stat2, $"modules.json {m.Id}");
            Check(m.Rarity is >= 0 and <= 3, $"modules.json {m.Id}: rarity");
        }
        Check(Balance.ZipPrices.Length > 0, "balance.json: zipPrices");
        Check(Balance.XpBase >= 1 && Balance.XpStep >= 0, "balance.json: xpBase must be at least 1 and xpStep at least 0");
        Check(Balance.EvolutionLevels.Length == 2, "balance.json: evolutionLevels needs 2 entries");
        Check(Balance.SectorSeconds.All(v => v > 0), "balance.json: sectorSeconds");
        Check(Balance.SpawnMaxDistance >= Balance.SpawnMinDistance, "balance.json: spawn distances");
        Check(Combat.CritMultipliers.Length >= 1, "combat.json: critMultipliers");
        Check(Combat.BossRingShots >= 0 && Combat.ZoneTick > 0, "combat.json: bossRingShots/zoneTick");
        Check(Cards.RarityScale.Length == 5 && Cards.RarityChances.Length == 4, "cards.json: rarityScale needs 5 and rarityChances 4 entries");
        Check(Cards.ModuleChances.Length == 3, "cards.json: moduleChances needs 3 entries");
        Check(Autopilot.Fear.Length == 3 && Autopilot.UploadMinHealth.Length == 3 && Autopilot.PortalTime.Length == 3,
            "autopilot.json: fear, uploadMinHealth and portalTime need 3 entries");
        Check(Economy.KillsPerChip > 0, "economy.json: killsPerChip");
        Check(World.ClearStartTiles is >= 1 and <= 20, "world.json: clearStartTiles must be 1 to 20");
        Check(World.QuarantineEnemies > 0 && World.ArenaRadius > 20, "world.json: quarantine");
        Check(Uploads.Length >= 3, "upload.json: at least 3 attributes");
        foreach (UploadDef u in Uploads)
        {
            Stat(u.Stat, "upload.json");
            Check(Strings.ContainsKey("st_" + u.Stat), $"strings.json: st_{u.Stat}");
        }
        foreach (MonsterDef m in Monsters)
            foreach (string stat in m.BaseStats.Keys) Stat(stat, $"monsters.json {m.Id} baseStats");
        Check(Monsters.Length == 3, "monsters.json: the menus expect 3 monsters");
        Check(Modules.Count(m => m.Rarity == 0) >= 3, "modules.json: at least 3 common modules");
        Check(Powers.Length >= 1 && Enemies.Any(e => e.From <= 0 && e.Weight > 0), "enemies.json: one enemy must appear from second 0");
        foreach (string id in (string[])["chaser", "swarm", "tank"]) Check(EnemyIndex(id) >= 0, $"enemies.json: '{id}' is required");
        Check(Balance.SectorSeconds.Length == 3 && Balance.BossScale.Length == 3, "balance.json: sectorSeconds/bossScale need 3 entries");
        foreach (ShopDef s in Shop)
        {
            Check(s.Costs.Length > 0, $"shop.json {s.Id}: costs");
            if (s.Stat != "") Stat(s.Stat, $"shop.json {s.Id}");
        }
    }
}
