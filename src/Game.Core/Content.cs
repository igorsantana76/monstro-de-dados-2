using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Core;

public sealed record Balance(float[] SectorSeconds, float[] BossScale, float PlayerSpeed, float PickupRadius, float DashSpeed, float DashSeconds,
    float DashCooldown, int PowerSlots, int ProtocolSlots, int MaxPowerLevel, int MaxProtocolLevel, int EnemyCap,
    float HpPerMinute, float DamagePerMinute, int XpBase, int XpStep, int[] ZipPrices, float SpawnStart, float SpawnEnd,
    float[] MinibossTimes, float[] HordeTimes);

public sealed record Branch(string Name, string Text, string Stat, float Value, string Stat2, float Value2);
public sealed record MonsterDef(string Id, string Name, string Text, string Power, float MaxHp, string PassiveStat,
    float PassivePerLevel, Branch[] Branches);
public sealed record PowerDef(string Id, string Name, string Text, string Behavior, float Damage, float DamagePerLevel,
    float Cooldown, float Range, int Count, int CountEvery);
public sealed record EnemyDef(string Id, string Name, string Sprite, float Hp, float Speed, float Damage, int Xp,
    float Radius, string Behavior, float From, int Weight);
public sealed record ProtocolDef(string Id, string Name, string Stat, float Value, string Text);
public sealed record ModuleDef(string Id, string Name, int Rarity, string Stat, float Value, string Text,
    string? Stat2 = null, float Value2 = 0);

public sealed record ShopDef(string Id, string Name, string Text, int[] Costs, string Stat, float Value);
public sealed record MissionDef(string Id, string Name, string Type, int Target, int Reward);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(Balance))]
[JsonSerializable(typeof(MonsterDef[]))]
[JsonSerializable(typeof(PowerDef[]))]
[JsonSerializable(typeof(EnemyDef[]))]
[JsonSerializable(typeof(ProtocolDef[]))]
[JsonSerializable(typeof(ModuleDef[]))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(ShopDef[]))]
[JsonSerializable(typeof(MissionDef[]))]
[JsonSerializable(typeof(Profile))]
internal sealed partial class ContentJson : JsonSerializerContext;

/// <summary>Everything read from content/*.json, checked once at start-up.</summary>
public sealed class Content
{
    private static readonly string[] Behaviors = ["arc", "chain", "orbit", "homing", "zone", "beam"];
    private static readonly string[] EnemyBehaviors = ["chase", "explode", "split", "shoot", "popup", "boss"];

    public required Balance Balance { get; init; }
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

    public static Content Load(string directory)
    {
        T Read<T>(string file, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        {
            string path = Path.Combine(directory, file);
            try
            {
                return JsonSerializer.Deserialize(File.ReadAllText(path), type)
                    ?? throw new InvalidDataException($"{path}: file is empty");
            }
            catch (JsonException error) { throw new InvalidDataException($"{path}: {error.Message}", error); }
        }

        var content = new Content
        {
            Balance = Read("balance.json", ContentJson.Default.Balance),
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
        Check(Balance.SectorSeconds.Length == 3 && Balance.BossScale.Length == 3, "balance.json: sectorSeconds/bossScale need 3 entries");
        foreach (ShopDef s in Shop)
        {
            Check(s.Costs.Length > 0, $"shop.json {s.Id}: costs");
            if (s.Stat != "") Stat(s.Stat, $"shop.json {s.Id}");
        }
    }
}
