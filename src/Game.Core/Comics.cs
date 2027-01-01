using System.Runtime.CompilerServices;

namespace Game.Core;

/// <summary>One thing that a panel gives: a hero, a weapon, an improvement, an item, Ouro or something for the looks.</summary>
public readonly record struct Reward(string Type, string Id)
{
    /// <summary>How comics.json and the save name it.</summary>
    public string Key => $"{Type}:{Id}";
    public int Gold => Type == "gold" ? int.Parse(Id) : 0;
    public static Reward Of(string key) => new(key[..key.IndexOf(':')], key[(key.IndexOf(':') + 1)..]);
}

/// <summary>The comics (decision 162): one for each hero, with panels opened in order by the XP of the runs.</summary>
public static class Comics
{
    private static readonly ConditionalWeakTable<Content, Dictionary<string, (string Comic, int Panel)>> Cache = [];

    /// <summary>All that has to be opened, by its key.</summary>
    public static IEnumerable<string> Everything(Content c) =>
        [.. c.Monsters.Select(m => "hero:" + m.Id), .. c.Powers.Select(p => "weapon:" + p.Id), .. c.Protocols.Select(p => "upgrade:" + p.Id),
            .. c.Modules.Select(m => "item:" + m.Id), .. c.Cosmetics.Select(o => $"{o.Type}:{o.Id}")];

    public static ComicDef Of(Content c, string hero) => Array.Find(c.Comics, k => k.Id == hero) ?? throw new ArgumentException($"no comic of {hero}");

    public static Reward[] Panel(Content c, string hero, int panel) => [.. Of(c, hero).Panels[panel].Select(Reward.Of)];

    /// <summary>The panel, counted from 0, that opens something; null for what is open from the start.</summary>
    public static (string Comic, int Panel)? Place(Content c, string type, string id) =>
        Places(c).TryGetValue($"{type}:{id}", out (string, int) at) ? at : null;

    private static Dictionary<string, (string Comic, int Panel)> Places(Content c)
    {
        if (Cache.TryGetValue(c, out Dictionary<string, (string, int)>? known)) return known;
        known = [];
        foreach (ComicDef k in c.Comics)
            for (int i = 0; i < k.Panels.Length; i++)
                foreach (string key in k.Panels[i])
                    if (!key.StartsWith("gold:", StringComparison.Ordinal)) known[key] = (k.Id, i);
        Cache.AddOrUpdate(c, known);
        return known;
    }

    public static bool FromStart(Content c, string type, string id) => type switch
    {
        "weapon" => c.Account.StarterWeapons.Contains(id),
        "upgrade" => c.Account.StarterUpgrades.Contains(id),
        "item" => c.Account.StarterItems.Contains(id),
        _ => false,
    };

    /// <summary>What the next panel costs to who has opened this many, the cover of the first hero included.</summary>
    public static int Cost(Content c, int opened) => opened <= 1 ? c.Account.FirstPanelXp : c.Account.PanelXp;

    public static int SlotPanels(Content c, string shopId) => shopId == "slot_power" ? c.Account.SlotPowerPanels : c.Account.SlotProtocolPanels;
}

/// <summary>What a hero wears, by ids of cosmetics.json; empty is nothing. It travels to the other players and never touches the run.</summary>
public sealed record Outfit(string Color = "", string Hat = "", string Effect = "", string Look = "", string Pet = "")
{
    public static readonly Outfit None = new();

    public string Of(string type) => type switch { "color" => Color, "hat" => Hat, "effect" => Effect, "look" => Look, _ => Pet };

    public Outfit With(string type, string id) => type switch
    {
        "color" => this with { Color = id }, "hat" => this with { Hat = id }, "effect" => this with { Effect = id }, "look" => this with { Look = id }, _ => this with { Pet = id },
    };

    public string Text => this == None ? "" : string.Join(',', Color, Hat, Effect, Look, Pet);

    /// <summary>Reads what came from a save or from another player: what this version does not know, or is of another hero, is left out.</summary>
    public static Outfit Read(Content c, string hero, string? text)
    {
        if (string.IsNullOrEmpty(text)) return None;
        string[] parts = text.Split(',');
        Outfit worn = None;
        for (int i = 0; i < Math.Min(parts.Length, Game.Core.Content.CosmeticTypes.Length); i++)
        {
            string type = Game.Core.Content.CosmeticTypes[i], id = parts[i];
            if (Array.Exists(c.Cosmetics, o => o.Id == id && o.Type == type && (type == "pet" || o.Hero == hero))) worn = worn.With(type, id);
        }
        return worn;
    }
}
