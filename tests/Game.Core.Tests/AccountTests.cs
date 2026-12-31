using Game.Core;

namespace Game.Core.Tests;

public sealed class AccountTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void Account_starts_with_initial_content_and_cycle_unlocks_one_thing_per_level()
    {
        AccountDef def = Data.Account;
        Assert.Equal(2, def.InitialHeroes.Length);
        Assert.InRange(def.InitialWeapons.Length, Data.Powers.Length / 2 - 1, Data.Powers.Length / 2 + 1);
        Assert.InRange(def.InitialUpgrades.Length, Data.Protocols.Length / 2 - 1, Data.Protocols.Length / 2 + 1);
        IReadOnlyList<AccountReward> rewards = Account.Rewards(Data);
        Assert.Equal("slot_weapon", rewards[0].Type);
        Assert.Equal("slot_upgrade", rewards[1].Type);
        Assert.Equal("hero", rewards[2].Type);
        Assert.Equal("weapon", rewards[3].Type);
        Assert.Equal("upgrade", rewards[4].Type);
        Assert.Equal(1 + rewards.Count, Account.MaxLevel(Data));
        Assert.Equal(Account.MaxLevel(Data), Account.Level(Data, Account.GoldForLevel(Data, Account.MaxLevel(Data)) + 9999));
    }

    [Fact]
    public void Gold_earned_raises_level_and_spending_does_not_lower_it()
    {
        var profile = new Profile();
        Assert.Equal(1, profile.AccountLevel(Data));
        profile.Gold = profile.GoldEarned = Account.GoldForLevel(Data, 2);
        Assert.Equal(2, profile.AccountLevel(Data));
        profile.Gold = 0;
        Assert.Equal(2, profile.AccountLevel(Data));
        Assert.All(Data.Monsters, m => Assert.Equal(Data.Account.InitialHeroes.Contains(m.Id) || Account.UnlockLevel(Data, "hero", m.Id) <= 2, profile.MonsterOpen(Data, m)));
    }

    [Fact]
    public void Rules_hide_locked_weapons_and_improvements_from_offers()
    {
        var profile = new Profile();
        RunRules rules = profile.Rules(Data);
        Assert.Equal((2, 2), (Data.Balance.PowerSlots + rules.ExtraPowerSlots, Data.Balance.ProtocolSlots + rules.ExtraProtocolSlots));
        Assert.NotEmpty(rules.LockedIds);
        using var sim = new Simulation(Data, Data.Monsters[0], 7, rules);
        Assert.Contains(Data.Powers.First(p => !profile.WeaponUnlocked(Data, p.Id)).Id, sim.Banned);
        Assert.DoesNotContain("fire_arc", sim.Banned);
    }
}
