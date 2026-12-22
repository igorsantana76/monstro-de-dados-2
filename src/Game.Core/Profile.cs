using System.Text.Json;

namespace Game.Core;

/// <summary>What a run is allowed to use, decided by the shop and the run setup.</summary>
public sealed record RunRules(int AccessLevel = 1, int ExtraPowerSlots = 0, int ExtraProtocolSlots = 0,
    bool CanReroll = false, bool CanSkip = false, bool CanBan = false)
{
    public Dictionary<string, float> Bonus { get; init; } = [];
}

/// <summary>A run between sectors.</summary>
public sealed record RunSave(ulong Seed, string Monster, int AccessLevel, int Sector, int Level, int Xp, int Bits, int Kills,
    int ZipsOpened, int Stage, int First, int Second, float Hp, float TotalTime, bool Revived, int Rerolls,
    Dictionary<string, int> Powers, Dictionary<string, int> Protocols, string[] Modules, Dictionary<string, float> Bonus,
    string[] Banned);

[System.Text.Json.Serialization.JsonSourceGenerationOptions(PropertyNamingPolicy = System.Text.Json.Serialization.JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true)]
[System.Text.Json.Serialization.JsonSerializable(typeof(Profile))]
internal sealed partial class ProfileJson : System.Text.Json.Serialization.JsonSerializerContext;

/// <summary>Everything kept between runs, as versioned JSON.</summary>
public sealed class Profile
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;
    public int Chips { get; set; }
    public int Kills { get; set; }
    /// <summary>Highest access level that may be chosen.</summary>
    public int Unlocked { get; set; } = 1;
    public Dictionary<string, int> Bought { get; set; } = [];
    public List<string> Missions { get; set; } = [];
    public bool Muted { get; set; }
    public bool HideNumbers { get; set; }
    public bool Debug { get; set; }
    public RunSave? Run { get; set; }

    public int Owned(string id) => Bought.GetValueOrDefault(id);

    public string Serialize() => JsonSerializer.Serialize(this, ProfileJson.Default.Profile);

    /// <summary>A missing, damaged or newer save starts fresh instead of failing.</summary>
    public static Profile Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Profile();
        try
        {
            Profile? p = JsonSerializer.Deserialize(json, ProfileJson.Default.Profile);
            if (p is not { Version: CurrentVersion } || p.Bought is null || p.Missions is null) return new Profile();
            p.Unlocked = Math.Clamp(p.Unlocked, 1, 3);
            return p;
        }
        catch (JsonException) { return new Profile(); }
    }

    public bool Buy(ShopDef item)
    {
        int owned = Owned(item.Id);
        if (owned >= item.Costs.Length || Chips < item.Costs[owned]) return false;
        Chips -= item.Costs[owned];
        Bought[item.Id] = owned + 1;
        return true;
    }

    public RunRules Rules(Content content, int accessLevel)
    {
        var bonus = new Dictionary<string, float>();
        foreach (ShopDef item in content.Shop)
            if (item.Stat != "" && Owned(item.Id) > 0) bonus[item.Stat] = item.Value * Owned(item.Id);
        return new RunRules(Math.Min(accessLevel, Unlocked), Owned("slot_power"), Owned("slot_protocol"),
            Owned("reroll") > 0, Owned("skip") > 0, Owned("ban") > 0) { Bonus = bonus };
    }

    /// <summary>Banks a finished run: chips, unlocks and missions. Returns the chips earned.</summary>
    public int Finish(Simulation sim, Content content)
    {
        bool won = sim.Victorious;
        float overtime = MathF.Max(0, sim.Time - sim.FormatStart) / 60;
        Economy e = content.Economy;
        float earned = sim.Player.Kills / e.KillsPerChip + sim.TotalTime / 60 * e.ChipsPerMinute + sim.Player.Level * e.ChipsPerLevel +
                       overtime * e.ChipsPerFormationMinute + (won ? e.WinChips * sim.AccessLevel : e.SectorChips * sim.Sector);
        int chips = (int)(earned * (1 + sim.Stats["chips"]));
        Kills += sim.Player.Kills;
        if (won) Unlocked = Math.Max(Unlocked, Math.Min(3, sim.AccessLevel + 1));
        int monster = Array.IndexOf(content.Monsters, sim.Monster);
        foreach (MissionDef m in content.Missions)
        {
            if (Missions.Contains(m.Id)) continue;
            bool met = m.Type switch
            {
                "kills" => Kills >= m.Target,
                "level" => sim.Player.Level >= m.Target,
                "win" => won && sim.AccessLevel >= m.Target,
                "winMonster" => won && monster == m.Target,
                _ => false,
            };
            if (!met) continue;
            Missions.Add(m.Id);
            chips += m.Reward;
        }
        Chips += chips;
        Run = null;
        return chips;
    }
}
