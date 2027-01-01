using Game.Core;

namespace Game.Core.Tests;

public sealed class RefactorFixTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static ModuleDef Item(string id) => Data.Modules.First(m => m.Id == id);

    [Fact]
    public void Items_use_hyperbolic_chance_unique_and_conditional_effects()
    {
        using (var sim = new Simulation(Data, Data.Monsters[0], 7))
        {
            sim.Player.Modules.Add(Item("frozen"));
            sim.RecomputeStats();
            Assert.Equal(0.08f, sim.Stats["freeze"], 4);
            sim.Player.Modules.Add(Item("frozen"));
            sim.RecomputeStats();
            Assert.Equal(1f - 0.92f * 0.92f, sim.Stats["freeze"], 4);
        }
        using (var sim = new Simulation(Data, Data.Monsters[0], 7))
        {
            sim.Player.Modules.AddRange(Enumerable.Repeat(Item("restore"), 3));
            sim.RecomputeStats();
            Assert.Equal(1f, sim.Stats["revive"], 4); // unique: extra copies do not add
        }
        using (var sim = new Simulation(Data, Data.Monsters[0], 7))
        {
            sim.Player.Modules.AddRange(Enumerable.Repeat(Item("capture"), 2));
            sim.RecomputeStats();
            Assert.Equal(0f, sim.Stats["damage"], 4); // conditional effect is not a plain stat
            Assert.Equal(0.5f, sim.ConditionalBonus("elite"), 4);
        }
        using (var sim = new Simulation(Data, Data.Monsters[0], 7))
        {
            sim.Player.Modules.AddRange(Enumerable.Repeat(Item("kernel"), 2));
            sim.RecomputeStats();
            Assert.Equal(0.2f, sim.Stats["damage"], 4);
            Assert.Contains(sim.Player.Modules, m => m.Effect == "damage" && m.Kind == "stat");
        }
    }

    [Fact]
    public void Hero_passive_effect_selects_its_special_mechanic()
    {
        MonsterDef maro = Data.Monsters.First(m => m.Id == "marombyte");
        Assert.Equal("pose_coin", maro.Passive.Effect);
        Assert.Equal(20f, maro.PoseSeconds);
        Assert.Equal(12f, maro.CoinSeconds);
        MonsterDef disabled = maro with { Passive = maro.Passive with { Effect = "freeze" } };
        Assert.Equal(0f, disabled.PoseSeconds);
        Assert.Equal(0f, disabled.CoinSeconds);
        MonsterDef voltik = Data.Monsters.First(m => m.Id == "voltik");
        Assert.Equal(0.5f, voltik.SpeedToDamage);
        Assert.Equal(0f, (voltik with { Passive = voltik.Passive with { Effect = "freeze" } }).SpeedToDamage);
        Assert.All(Data.Monsters, m => { Assert.NotEmpty(m.Passive.Name); Assert.NotEmpty(m.Passive.Text); Assert.NotEmpty(m.Passive.Trigger); });
    }

    [Fact]
    public void Fractional_quantity_accumulates_until_it_rounds_into_a_whole_count()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        var decision = new Decision("", []);
        Card card = new(CardKind.Protocol, "", "", 0, "multitask") { Gains = [("count", 1.2f)] };
        for (int i = 1; i <= 3; i++)
        {
            Offers.Apply(sim, decision, card);
            sim.RecomputeStats();
            Assert.Equal((int)MathF.Round(1.2f * i), sim.Player.Quantity);
        }
    }

    [Fact]
    public void Backups_of_old_saves_are_migrated_too_and_fresh_saves_are_not_legacy()
    {
        Profile? fromBackup = Backup.Read("""{"game":"monstro-de-dados-2","save":{"version":2,"gold":40,"bought":{"slot_protocol":1}}}""")?.Save;
        Assert.NotNull(fromBackup);
        Assert.True(fromBackup!.LegacyUnlocked);
        Assert.All(Data.Monsters, m => Assert.True(fromBackup.MonsterOpen(Data, m)));
        RunRules rules = fromBackup.Rules(Data);
        Assert.Equal(3, Data.Balance.PowerSlots + rules.ExtraPowerSlots); // legacy 3rd, no bought weapon slot
        Assert.Equal(4, Data.Balance.ProtocolSlots + rules.ExtraProtocolSlots); // legacy 3rd + old bought 4th

        Profile fresh = new();
        Assert.False(fresh.LegacyUnlocked);
        Profile roundTrip = Profile.Parse(fresh.Serialize());
        Assert.False(roundTrip.LegacyUnlocked);
        Assert.Equal(2, Data.Balance.PowerSlots + roundTrip.Rules(Data).ExtraPowerSlots);
        Profile fromFreshBackup = Backup.Read(Backup.Write(fresh, ""))!.Save!;
        Assert.False(fromFreshBackup.LegacyUnlocked);
        Assert.Equal(2, Data.Balance.PowerSlots + fromFreshBackup.Rules(Data).ExtraPowerSlots);

        // A save from before 0.2.0 is zeroed, never made legacy.
        Profile reset = Profile.Parse("""{"version":1,"gold":99}""");
        Assert.False(reset.LegacyUnlocked);
        Assert.Equal(0, reset.Gold);
        Assert.Equal(2, Data.Balance.PowerSlots + reset.Rules(Data).ExtraPowerSlots);
        Profile resetBackup = Backup.Read("""{"game":"monstro-de-dados-2","save":{"version":1,"gold":99}}""")!.Save!;
        Assert.False(resetBackup.LegacyUnlocked);
        Assert.Equal(0, resetBackup.Gold);
    }

    [Fact]
    public void Conditional_bonus_is_rebuilt_by_RecomputeStats()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        Assert.Equal(0f, sim.ConditionalBonus("elite"));
        sim.Player.Modules.Add(Item("capture"));
        sim.RecomputeStats();
        Assert.Equal(0.25f, sim.ConditionalBonus("elite"), 4);
        sim.Player.Modules.Clear();
        sim.RecomputeStats();
        Assert.Equal(0f, sim.ConditionalBonus("elite"));
    }

    [Fact]
    public void Old_saves_keep_all_content_and_bought_slots_and_count_spent_gold()
    {
        Profile old = Profile.Parse("""{"version":2,"gold":25,"bought":{"slot_power":1}}""");
        Assert.True(old.LegacyUnlocked);
        Assert.All(Data.Monsters, m => Assert.True(old.MonsterOpen(Data, m)));
        Assert.All(Data.Powers, p => Assert.True(old.WeaponUnlocked(Data, p.Id)));
        Assert.All(Data.Protocols, p => Assert.True(old.UpgradeUnlocked(Data, p.Id)));
        RunRules rules = old.Rules(Data);
        Assert.Equal(4, Data.Balance.PowerSlots + rules.ExtraPowerSlots); // 2 base + legacy 3rd + old bought 4th
        Assert.Equal(3, Data.Balance.ProtocolSlots + rules.ExtraProtocolSlots); // legacy 3rd, no bought 4th
        var fresh = new Profile();
        Assert.False(fresh.LegacyUnlocked);
        Assert.Equal(1, fresh.AccountLevel(Data));
        fresh.Gold = 0;
        fresh.Bought["slot_power"] = 1;
        Assert.Equal(80, fresh.LifetimeGold(Data));
        Assert.Equal(Account.Level(Data, 80), fresh.AccountLevel(Data));
        Assert.Equal("tigrinho,repair", Builds.MigrateImprovements("malware,algorithm,repair"));
    }
}
