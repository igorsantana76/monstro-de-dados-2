using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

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
        using (var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == "nevi"), 7))
        {
            sim.Player.Modules.Add(Item("kernel"));
            sim.RecomputeStats();
            Assert.Equal(0f, sim.Stats["damage"], 4); // level 1 gives no level bonus
            sim.Player.TotalLevel = 41;
            sim.RecomputeStats();
            Assert.Equal(0.005f * 40f, sim.Stats["damage"], 4);
            sim.Player.Modules.Add(Item("kernel"));
            sim.RecomputeStats();
            Assert.Equal(0.005f * 40f * 2f, sim.Stats["damage"], 4);
            Assert.Contains(sim.Player.Modules, m => m.Effect == "damagePerLevel" && m.Kind == "passive");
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
        Assert.True(voltik.SpeedToDamage > 0);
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
        Assert.Equal(1, fresh.AccountLevel(Data)); // what was spent is no longer worth a level
        Assert.Equal(5, Profile.Parse("""{"version":2,"accountVersion":1,"bought":{"slot_power":1}}""").AccountLevel(Data)); // 80 of Ouro spent, before decision 161
        Assert.Equal("tigrinho,repair", Builds.MigrateImprovements("malware,algorithm,repair"));
    }
    [Fact]
    public void Enemy_damage_has_no_map_time_and_uses_the_new_mode_multipliers()
    {
        Assert.Equal([0.75f, 1f, 1.25f], Data.Difficulties.Select(d => d.EnemyDamage));
        int chaser = Data.EnemyIndex("chaser");
        float baseDamage = Data.Enemies[chaser].Damage;
        for (int difficulty = 0; difficulty < Data.Difficulties.Length; difficulty++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 7, difficulty: difficulty) { Immortal = true };
            sim.CheatSkipTime(200);
            float expected = baseDamage * Data.Difficulties[difficulty].EnemyDamage;
            Assert.Equal(expected, Spawning.Make(sim, chaser).Damage, 3);
            sim.CheatSkipTime(240);
            Assert.Equal(expected, Spawning.Make(sim, chaser).Damage, 3);
        }
        using (var sim = new Simulation(Data, Data.Monsters[0], 7) { Immortal = true })
        {
            sim.Bonus.Add("difficulty", 0.05f);
            sim.RecomputeStats();
            sim.CheatSkipTime(200);
            Assert.Equal(baseDamage * Data.Difficulties[0].EnemyDamage * 1.05f, Spawning.Make(sim, chaser).Damage, 3);
        }
    }

    [Fact]
    public void Boss_life_is_fixed_at_the_seven_minute_value_and_ignores_call_time()
    {
        Enemy Spawn(Simulation sim)
        {
            SpawnSystem.CallBoss(sim, sim.Map.Start, now: true);
            return sim.World.Get<Enemy>(sim.Bosses[0]);
        }
        using var early = new Simulation(Data, Data.Monsters[0], 7) { Immortal = true };
        early.CheatSkipTime(60);
        Enemy first = Spawn(early);
        using var late = new Simulation(Data, Data.Monsters[0], 7) { Immortal = true };
        late.CheatSkipTime(400);
        Enemy second = Spawn(late);
        float expected = Data.Enemies[first.Type].Hp * Data.Finale.BossHpBase * Data.Difficulties[0].BossHp;
        Assert.Equal(expected, first.MaxHp, 1f);
        Assert.Equal(expected, second.MaxHp, 1f);
    }

    [Fact]
    public void Normal_enemies_gain_ten_percent_life_and_minibosses_keep_the_moment_bonus()
    {
        int swarm = Data.EnemyIndex("swarm");
        using var sim = new Simulation(Data, Data.Monsters[0], 7) { Immortal = true };
        sim.CheatSkipTime(200);
        Enemy normal = Spawning.Make(sim, swarm);
        float expected = Data.Enemies[swarm].Hp * Data.Balance.NormalHp * (1 + Data.Balance.HpPerMinute * (200f / 60f)) * Data.Difficulties[0].EnemyHp;
        Assert.Equal(expected, normal.MaxHp, 1f);

        int tank = Data.EnemyIndex(sim.Area.Miniboss);
        Enemy miniboss = Spawning.Make(sim, tank, miniboss: true);
        float moment = FinaleSystem.Moment(sim, 200);
        float minibossExpected = Data.Enemies[tank].Hp * (moment / Data.Finale.MinibossMomentDivisor)
            * Data.Finale.MinibossHpBonus * Data.Difficulties[0].BossHp * Data.Balance.MinibossHp;
        Assert.Equal(minibossExpected, miniboss.MaxHp, 1f);
    }

    [Fact]
    public void Armor_is_capped_below_one_hundred_percent_and_every_level_gives_one_max_hp()
    {
        using var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == "brasito"), 7);
        sim.Bonus.Add("armor", 100);
        sim.RecomputeStats();
        Assert.Equal(Data.Combat.ArmorMax, sim.Stats["armor"], 4);
        float levelOne = sim.MaxHp;
        sim.Player.TotalLevel = 4;
        sim.RecomputeStats();
        Assert.Equal(levelOne + Data.Balance.HpPerLevel * 3, sim.MaxHp, 3);
    }

    [Fact]
    public void Ult_cooldown_item_shortens_the_special_cooldown_in_seconds()
    {
        using var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == "brasito"), 7);
        sim.Player.UltRank = 1;
        sim.Player.UltCooldown = 0;
        sim.Player.Modules.Add(Item("turbo"));
        sim.RecomputeStats();
        Assert.Equal(2f, sim.Stats["ultCooldown"], 4);
        UltSystem.Cast(sim);
        Assert.Equal(Data.Ults.First(u => u.Id == "brasito").Cooldown - 2f, sim.Player.UltCooldown, 2);
    }

    [Fact]
    public void Attack_range_is_nerfed_and_area_scales_it_less()
    {
        Assert.InRange(Data.Combat.RangeScale, 0.1f, 0.9f);
        Assert.InRange(Data.Combat.AreaRangeScale, 0f, 0.5f);
        Assert.InRange(Data.Cards.RangeUpgradeScale, 0.1f, 0.9f);
        Assert.InRange(Data.Combat.ChainJumpRange, 1f, 40f);
        Assert.InRange(Data.Combat.ChainReach, Data.Combat.ChainJumpRange, 100f);
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        Assert.Equal(1f, WeaponSystem.RangeArea(sim), 3);
        sim.Bonus.Add("area", 1f);
        sim.RecomputeStats();
        Assert.Equal(1.25f, WeaponSystem.RangeArea(sim), 3);
    }

    [Fact]
    public void Player_damage_shows_a_negative_number_and_the_killer_stays_exposed()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        sim.Player.Hp = 10;
        Assert.True(DamageSystem.HurtPlayer(sim, 5));
        Assert.Contains(sim.Effects, e => e.Kind == EffectKind.Number && e.Value < 0);

        sim.Player.Invulnerable = 0;
        sim.Player.Hp = 1;
        int type = Data.EnemyIndex("chaser");
        Entity enemy = sim.World.Create(new Position { Value = sim.Player.Position + new Vector2(10, 0) }, new PreviousPosition { Value = sim.Player.Position }, Spawning.Make(sim, type));
        Assert.True(DamageSystem.HurtPlayer(sim, 50, source: enemy));
        sim.Step(default);
        Assert.Equal(Outcome.Lost, sim.Outcome);
        Assert.True(sim.HasKiller);
        Assert.Equal(enemy, sim.Killer);
        Assert.True(sim.World.Get<Enemy>(enemy).Killer);
        sim.AddHit(enemy, 1e9f, false, false);
        DamageSystem.Run(sim);
        DeathSystem.Run(sim);
        Assert.True(sim.World.IsAlive(enemy));
        Assert.True(sim.World.Get<Enemy>(enemy).Hp > 0);
    }

    [Fact]
    public void Lifesteal_heals_whole_points_and_rolls_the_fraction()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 7);
        Assert.Equal(0, DamageSystem.LifestealPoints(sim, 0f));
        Assert.Equal(1, DamageSystem.LifestealPoints(sim, 1f));
        Assert.Equal(2, DamageSystem.LifestealPoints(sim, 2f));
        int total = 0;
        for (int i = 0; i < 1000; i++) total += DamageSystem.LifestealPoints(sim, 1.4f);
        Assert.InRange(total, 1300, 1500);

        sim.Bonus.Add("lifesteal", 1f);
        sim.RecomputeStats();
        sim.Player.Hp = 50;
        Entity target = sim.World.Create(new Position { Value = sim.Player.Position + new Vector2(10, 0) },
            new PreviousPosition { Value = sim.Player.Position }, Spawning.Make(sim, Data.EnemyIndex("chaser")));
        sim.AddHit(target, 1f, false, false);
        DamageSystem.Run(sim);
        Assert.Equal(51, sim.Player.Hp, 3);
    }

}
