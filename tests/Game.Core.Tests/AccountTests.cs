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
        Assert.Equal(Account.MaxLevel(Data), Account.Level(Data, Account.XpForLevel(Data, Account.MaxLevel(Data)) + 9999));
    }

    [Fact]
    public void Only_xp_raises_the_level()
    {
        var profile = new Profile();
        Assert.Equal(1, profile.AccountLevel(Data));
        profile.AccountXp = Account.XpForLevel(Data, 2);
        Assert.Equal(2, profile.AccountLevel(Data));
        profile.Gold = profile.GoldEarned = 5000;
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

    private static Content With(Func<string, string, string> change)
    {
        string folder = SimulationTests.FindContent(), copy = Directory.CreateTempSubdirectory().FullName;
        foreach (string file in Directory.GetFiles(folder))
            File.WriteAllText(Path.Combine(copy, Path.GetFileName(file)), change(Path.GetFileName(file), File.ReadAllText(file)));
        try { return Content.Load(copy); }
        finally { Directory.Delete(copy, true); }
    }

    /// <summary>Asked for by Igor: what arrives later is opened after all the rest, and nobody loses a thing.</summary>
    [Fact]
    public void New_content_goes_to_the_end_of_the_way()
    {
        // As if the last two of the order had just been made, without a place in the file.
        string[] fresh = Data.Account.Order[2..4];
        Content later = With((name, text) => name == "account.json" ? fresh.Aggregate(text, (t, key) => t.Replace($"\"{key}\", ", "")) : text);
        string[] before = [.. Account.Rewards(Data).Select(r => r.Key).Except(fresh)], after = [.. Account.Rewards(later).Select(r => r.Key)];
        Assert.Equal(before, after[..^2]);
        Assert.Equal(fresh.Order(), after[^2..].Order());
    }

    [Fact]
    public void What_was_opened_stays_open_when_the_order_changes()
    {
        var profile = new Profile();
        profile.AccountXp = Account.XpForLevel(Data, 4);
        profile.KeepOpened(Data);
        AccountReward third = Account.Rewards(Data)[2], last = Account.Rewards(Data)[^1];
        // The last one comes first: the third is now of level 5.
        Content moved = With((name, text) => name == "account.json" ? text.Replace($", \"{last.Key}\"", "").Replace("\"order\": [", $"\"order\": [\"{last.Key}\", ") : text);
        Assert.Equal(5, Account.UnlockLevel(moved, third.Type, third.Id));
        Profile read = Profile.Parse(profile.Serialize());
        Assert.Equal(4, read.AccountLevel(moved));
        Assert.True(read.Has(moved, third.Type, third.Id));
        Assert.True(read.Has(moved, last.Type, last.Id));
        Assert.False(new Profile { AccountXp = profile.AccountXp }.Has(moved, third.Type, third.Id));
    }

    /// <summary>Asked for by Igor: XP apart from Ouro. Who already played keeps the level, and the same part of the way to the next.</summary>
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(6, 1, 0.6f)]
    [InlineData(10, 2, 0)]
    [InlineData(51, 4, 0.24f)]
    [InlineData(1885, 27, 0)]
    [InlineData(5000, 27, 0)]
    public void An_account_from_before_keeps_its_level(int gold, int level, float part)
    {
        Profile old = Profile.Parse($$"""{"version":2,"accountVersion":1,"gold":0,"goldEarned":{{gold}}}""");
        Assert.Equal(level, old.AccountLevel(Data));
        int from = Account.XpForLevel(Data, level), next = Account.XpForLevel(Data, level + 1);
        if (level < 27) Assert.InRange((old.XpOf(Data) - from) / (float)(next - from), part - 0.01f, part + 0.01f);
        old.GoldEarned += 1000; // Ouro no longer counts, now or when the save is read again
        int xp = old.XpOf(Data);
        Assert.Equal(xp, Profile.Parse(old.Serialize()).XpOf(Data));
    }

    [Fact]
    public void A_defeat_gives_xp_and_a_harder_win_gives_more()
    {
        int Of(int difficulty, bool won)
        {
            using var sim = new Simulation(Data, Data.Monsters[1], 7, new Profile().Rules(Data), 0, difficulty);
            sim.Player.Kills = 1000;
            for (int i = 0; i < 60 * 30; i++) sim.Step(default);
            if (won) sim.Beaten.Add(0);
            var profile = new Profile { Missions = [.. Data.Missions.Select(m => m.Id)] };
            profile.Finish(sim, Data);
            Assert.Equal(Profile.RunXp(sim, Data), profile.AccountXp);
            Assert.Equal(profile.AccountXp, profile.XpGained);
            return profile.AccountXp;
        }
        Assert.InRange(Of(0, false), 10, Of(0, true) - 1);
        Assert.True(Of(0, true) < Of(1, true) && Of(1, true) < Of(2, true));
    }
}
