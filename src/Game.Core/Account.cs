using System.Runtime.CompilerServices;

namespace Game.Core;

/// <summary>One thing unlocked by an account level: a slot, a hero, a weapon or an improvement.</summary>
public sealed record AccountReward(string Type, string Id);

/// <summary>Account progression: permanent Ouro buys levels, and every level unlocks one thing.</summary>
public static class Account
{
    private static readonly ConditionalWeakTable<Content, List<AccountReward>> Cache = [];

    public static int GoldForLevel(Content c, int level)
    {
        AccountDef a = c.Account;
        int total = 0;
        for (int i = 2; i <= level; i++)
            total += a.GoldFirstLevel + (i - 2) * a.GoldStep;
        return total;
    }

    public static int MaxLevel(Content c) => 1 + Rewards(c).Count;

    public static int Level(Content c, int goldEarned)
    {
        int level = 1;
        while (level < MaxLevel(c) && goldEarned >= GoldForLevel(c, level + 1)) level++;
        return level;
    }

    public static IReadOnlyList<AccountReward> Rewards(Content c)
    {
        if (Cache.TryGetValue(c, out List<AccountReward>? cached)) return cached;
        AccountDef a = c.Account;
        var heroes = c.Monsters.Select(m => m.Id).Where(id => !a.InitialHeroes.Contains(id)).ToList();
        var weapons = c.Powers.Select(p => p.Id).Where(id => !a.InitialWeapons.Contains(id)).ToList();
        var upgrades = c.Protocols.Select(p => p.Id).Where(id => !a.InitialUpgrades.Contains(id)).ToList();
        int hi = 0, wi = 0, ui = 0;
        bool weaponSlot = false, upgradeSlot = false;
        var list = new List<AccountReward>();
        int guard = 0;
        while ((hi < heroes.Count || wi < weapons.Count || ui < upgrades.Count || !weaponSlot || !upgradeSlot) && guard++ < 1000)
        {
            bool added = false;
            foreach (string token in a.Cycle)
            {
                AccountReward? reward = token switch
                {
                    "slot_weapon" when !weaponSlot => new AccountReward("slot_weapon", "slot_power"),
                    "slot_upgrade" when !upgradeSlot => new AccountReward("slot_upgrade", "slot_protocol"),
                    "hero" when hi < heroes.Count => new AccountReward("hero", heroes[hi]),
                    "weapon" when wi < weapons.Count => new AccountReward("weapon", weapons[wi]),
                    "upgrade" when ui < upgrades.Count => new AccountReward("upgrade", upgrades[ui]),
                    _ => null,
                };
                if (reward is null) continue;
                if (token == "slot_weapon") weaponSlot = true;
                else if (token == "slot_upgrade") upgradeSlot = true;
                else if (token == "hero") hi++;
                else if (token == "weapon") wi++;
                else if (token == "upgrade") ui++;
                list.Add(reward);
                added = true;
            }
            if (!added) break;
        }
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

    public static bool HasSlotBonus(Content c, int level, string shopId)
    {
        string type = shopId == "slot_power" ? "slot_weapon" : "slot_upgrade";
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < Math.Min(rewards.Count, Math.Max(0, level - 1)); i++)
            if (rewards[i].Type == type) return true;
        return false;
    }

    public static int UnlockLevel(Content c, string type, string id)
    {
        if ((type == "hero" && c.Account.InitialHeroes.Contains(id)) || (type == "weapon" && c.Account.InitialWeapons.Contains(id)) || (type == "upgrade" && c.Account.InitialUpgrades.Contains(id))) return 1;
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < rewards.Count; i++) if (rewards[i].Type == type && rewards[i].Id == id) return i + 2;
        return MaxLevel(c);
    }

    public static int LevelOfSlot(Content c, string shopId)
    {
        string type = shopId == "slot_power" ? "slot_weapon" : "slot_upgrade";
        IReadOnlyList<AccountReward> rewards = Rewards(c);
        for (int i = 0; i < rewards.Count; i++) if (rewards[i].Type == type) return i + 2;
        return MaxLevel(c) + 1;
    }
}
