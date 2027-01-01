using System.Runtime.CompilerServices;

namespace Game.Core;

/// <summary>One thing unlocked by an account level: a slot, a hero, a weapon or an improvement.</summary>
public sealed record AccountReward(string Type, string Id)
{
    /// <summary>How account.json and the save name it.</summary>
    public string Key => $"{Type}:{Id}";
}

/// <summary>Account progression: XP, which only raises levels, and every level unlocks one thing. Ouro is for the shop (decision 161).</summary>
public static class Account
{
    private static readonly ConditionalWeakTable<Content, List<AccountReward>> Cache = [];

    public static int XpForLevel(Content c, int level)
    {
        AccountDef a = c.Account;
        int total = 0;
        for (int i = 2; i <= level; i++)
            total += a.XpFirstLevel + (i - 2) * a.XpStep;
        return total;
    }

    public static int MaxLevel(Content c) => 1 + Rewards(c).Count;

    public static int Level(Content c, int xp)
    {
        int level = 1;
        while (level < MaxLevel(c) && xp >= XpForLevel(c, level + 1)) level++;
        return level;
    }

    /// <summary>All that the levels open, whatever its turn.</summary>
    public static IEnumerable<AccountReward> Everything(Content c)
    {
        AccountDef a = c.Account;
        return [new("slot_weapon", "slot_power"), new("slot_upgrade", "slot_protocol"),
            .. c.Monsters.Where(m => !a.InitialHeroes.Contains(m.Id)).Select(m => new AccountReward("hero", m.Id)),
            .. c.Powers.Where(p => !a.InitialWeapons.Contains(p.Id)).Select(p => new AccountReward("weapon", p.Id)),
            .. c.Protocols.Where(p => !a.InitialUpgrades.Contains(p.Id)).Select(p => new AccountReward("upgrade", p.Id))];
    }

    public static IReadOnlyList<AccountReward> Rewards(Content c)
    {
        if (Cache.TryGetValue(c, out List<AccountReward>? cached)) return cached;
        // What the file does not name goes to the end: new content never pushes down what somebody has already opened.
        Dictionary<string, AccountReward> left = Everything(c).ToDictionary(r => r.Key);
        var list = new List<AccountReward>();
        foreach (string key in c.Account.Order) if (left.Remove(key, out AccountReward? reward)) list.Add(reward);
        list.AddRange(Everything(c).Where(r => left.ContainsKey(r.Key)));
        Cache.Add(c, list);
        return list;
    }

    public static bool Unlocked(Content c, int level, string type, string id)
    {
        if (type == "hero" && c.Account.InitialHeroes.Contains(id)) return true;
        if (type == "weapon" && c.Account.InitialWeapons.Contains(id)) return true;
        if (type == "upgrade" && c.Account.InitialUpgrades.Contains(id)) return true;
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < Math.Min(rewards.Count, Math.Max(0, level - 1)); i++)
            if (rewards[i].Type == type && rewards[i].Id == id) return true;
        return false;
    }

    public static int UnlockLevel(Content c, string type, string id)
    {
        if ((type == "hero" && c.Account.InitialHeroes.Contains(id)) || (type == "weapon" && c.Account.InitialWeapons.Contains(id)) || (type == "upgrade" && c.Account.InitialUpgrades.Contains(id))) return 1;
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < rewards.Count; i++) if (rewards[i].Type == type && rewards[i].Id == id) return i + 2;
        return int.MaxValue;
    }

    public static int LevelOfSlot(Content c, string shopId)
    {
        string type = shopId == "slot_power" ? "slot_weapon" : "slot_upgrade";
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < rewards.Count; i++) if (rewards[i].Type == type) return i + 2;
        return int.MaxValue;
    }
}
