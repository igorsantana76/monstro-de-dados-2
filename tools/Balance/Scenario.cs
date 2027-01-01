using System.Text.Json;

namespace BalanceTool;

/// <summary>One balance scenario: who plays, where, with which fixed build, and how many seeds.</summary>
public sealed class Scenario
{
    public string Name { get; set; } = "scenario";
    public int Map { get; set; }
    public int Difficulty { get; set; }
    /// <summary>Hero ids, or empty (or "all") for every hero in monsters.json.</summary>
    public string[] Heroes { get; set; } = [];
    /// <summary>Explicit seeds; when empty, SeedStart, SeedStart + 1 ... SeedStart + SeedCount - 1 are used.</summary>
    public ulong[] Seeds { get; set; } = [];
    public ulong SeedStart { get; set; } = 1;
    public int SeedCount { get; set; } = 5;
    /// <summary>0 cautious, 1 balanced, 2 greedy.</summary>
    public int Autopilot { get; set; } = 1;
    /// <summary>Desired powers, in priority order. Empty = play with whatever the run offers.</summary>
    public string[] Powers { get; set; } = [];
    /// <summary>Desired protocols, in priority order. Empty = play with whatever the run offers.</summary>
    public string[] Protocols { get; set; } = [];
    /// <summary>Which evolution branch to pick at each stage (0 or 1).</summary>
    public int[] Branches { get; set; } = [0, 0];
    /// <summary>Stop counting a run as over after this many simulated seconds.</summary>
    public float MaxSeconds { get; set; } = 900;
    /// <summary>Lab mode: spawns, cards, loot and combat draw from separate random streams.</summary>
    public bool SeparateStreams { get; set; } = true;
    /// <summary>Makes the hero stand still: no autopilot movement, dash or ult, but attacks and card picks still happen.</summary>
    public bool StandStill { get; set; }
    /// <summary>Automatic build id (damage, tank, agility, random); empty = the scripted lab policy answers cards.</summary>
    public string Build { get; set; } = "";
    /// <summary>Extra weapon slots on top of balance.json powerSlots (2 plus this = total slots, up to 4).</summary>
    public int ExtraPowerSlots { get; set; }
    /// <summary>Extra improvement slots on top of balance.json protocolSlots.</summary>
    public int ExtraProtocolSlots { get; set; }
    /// <summary>The first run of a new account: only the starting kit, and how many panels of the comic the run opens.</summary>
    public bool NewAccount { get; set; }
    /// <summary>Keep playing after the map is won, choosing to stay in survival instead of leaving by the portal.</summary>
    public bool PlayOn { get; set; }

    public static Scenario Load(string path)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        return JsonSerializer.Deserialize<Scenario>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException($"{path}: empty scenario");
    }

    public ulong[] EffectiveSeeds()
    {
        if (Seeds.Length > 0) return Seeds;
        return [.. Enumerable.Range(0, Math.Max(1, SeedCount)).Select(i => SeedStart + (ulong)i)];
    }
}
