using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public class SimulationTests
{
    private static readonly Content Data = Content.Load(FindContent());

    internal static string FindContent()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "content"))) directory = directory.Parent!;
        return Path.Combine(directory.FullName, "content");
    }

    private static Simulation Start(int monster = 0, ulong seed = 7, bool idle = true) =>
        new(Data, Data.Monsters[monster], seed) { Idle = idle };

    private static void Run(Simulation sim, int steps)
    {
        for (int i = 0; i < steps && sim.Outcome == Outcome.Running; i++)
        {
            sim.Answer();
            sim.Step(default);
        }
    }

    /// <summary>Starts with two slots of each kind; the account unlocks the third and the shop sells the fourth after it.</summary>
    [Fact]
    public void Slots_start_at_two_and_grow_with_account_level_and_shop()
    {
        var profile = new Profile();
        (int, int) Slots()
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 7, profile.Rules(Data));
            return (sim.PowerSlots, sim.ProtocolSlots);
        }
        ShopDef power = Data.Shop.First(s => s.Id == "slot_power"), protocol = Data.Shop.First(s => s.Id == "slot_protocol");
        Assert.Equal((2, 2), Slots());
        profile.AccountXp = Account.XpForLevel(Data, 2); // the 3rd weapon slot, and no Ouro for the 4th
        Assert.Equal((3, 2), Slots());
        Assert.False(profile.Buy(power, Data));
        (profile.AccountXp, profile.Gold) = (Account.XpForLevel(Data, 3), 80);
        Assert.Equal((3, 3), Slots());
        Assert.True(profile.Buy(power, Data));
        Assert.Equal((4, 3), Slots());
        Assert.False(profile.Buy(power, Data));
        Assert.False(profile.Buy(protocol, Data));
        profile.Gold = 80;
        Assert.True(profile.Buy(protocol, Data));
        Assert.Equal((4, 4), Slots());
    }

    /// <summary>Asked for by Igor: 0.2.0 starts everybody's progress over and keeps the options.</summary>
    [Fact]
    public void ProgressFromBeforeThisVersionStartsOverAndOptionsStay()
    {
        const string before = """{"version":1,"gold":77,"chips":10,"kills":9,"cleared":["cabos:2"],"bought":{"perm_hp":2},"missions":["a"],"lastMap":1,"muted":true,"deviceId":5}""";
        Assert.True(Profile.StartsOver(before));
        Profile now = Profile.Parse(before);
        Assert.Equal((0, 0, 0, 0, 0, 0), (now.Gold, now.Kills, now.Cleared.Count, now.Bought.Count, now.Missions.Count, now.LastMap));
        Assert.Equal(((0, 0), 5UL, Profile.CurrentVersion), ((now.SoundVolume, now.MusicVolume), now.DeviceId, now.Version));
        Assert.False(Profile.StartsOver(now.Serialize()));
        now.Gold = 3;
        Assert.Equal(3, Profile.Parse(now.Serialize()).Gold);
        Assert.Equal(0, Backup.Read($$"""{"game":"monstro-de-dados-2","save":{{before}}}""")!.Save!.Gold);
    }

    [Fact]
    public void OnlyPlainAttributesCountAsStatus()
    {
        using Simulation sim = Start();
        ProtocolDef protocol = Data.Protocols.First(p => p.Stat == "damage");
        var decision = new Decision("", []);
        Offers.Apply(sim, decision, new Card(CardKind.Protocol, "", "", 4, protocol.Id) { Gains = [("damage", protocol.Value * 2)] });
        Assert.Equal(0, sim.Player.Gained["damage"]);
        Offers.Apply(sim, decision, new Card(CardKind.Stat, "", "", 0, "damage", 0.08f));
        Assert.Equal(0.08f, sim.Player.Gained["damage"]);
        Assert.Equal(protocol.Value + 0.08f, sim.Player.Bonus["damage"], 3);
    }

    /// <summary>Asked for by Igor: 3 to 5 seconds, more the rarer the tower, and none works while someone only passes by.</summary>
    [Fact]
    public void RarerTowersTakeLonger()
    {
        WorldConfig world = Content.Load(FindContent()).World;
        StructureKind[] kinds = [StructureKind.Statue, StructureKind.Mining, StructureKind.Sync, StructureKind.Download, StructureKind.Quarantine, StructureKind.Pirate];
        float[] times = [.. kinds.Select(k => StructureSystem.ChargeSeconds(world, k))];
        Assert.Equal(3, times[0]);
        Assert.Equal(5, times[^1]);
        Assert.Equal(times.Order(), times);
        Assert.All(kinds, k => Assert.Equal(world.TowerArea, StructureSystem.ReachOf(world, k)));
        Assert.True(StructureSystem.ChargeSeconds(world, StructureKind.Zip) < 1);
    }

    [Fact]
    public void Same_seed_and_input_give_the_same_run()
    {
        static (Vector2, int, int, float) State(ulong seed)
        {
            using Simulation sim = Start(seed: seed);
            Run(sim, 60 * 90);
            return (sim.Player.Position, sim.Player.Kills, sim.World.Size, sim.Player.Hp);
        }
        Assert.Equal(State(7), State(7));
        Assert.NotEqual(State(7), State(8));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Ten_minute_idle_runs_finish_without_leaking(int monster)
    {
        using Simulation sim = Start(monster);
        Run(sim, 60 * 60 * 13);
        Assert.True(sim.World.Size < 1500, $"entities: {sim.World.Size}");
    }

    [Fact]
    public void Every_seed_has_a_reachable_portal_and_towers()
    {
        for (ulong seed = 0; seed < 100; seed++)
        {
            var map = new Map(seed, Data.World, Data.Maps[(int)(seed % 3)]);
            var field = new FlowField();
            field.Build(map, map.Start);
            Assert.Single(map.Structures, s => s.Kind == StructureKind.Portal);
            Assert.True(map.Structures.Count(s => s.Kind == StructureKind.Statue) >= Data.World.StatueCount[0], $"seed {seed}");
            Assert.All(map.Structures, s =>
            {
                (int x, int y) = Map.TileOf(s.Position);
                Assert.True(field.Reaches(x, y), $"seed {seed}");
            });
        }
    }

    [Fact]
    public void A_decision_pauses_the_run_until_chosen()
    {
        using Simulation sim = Start(idle: false);
        sim.Player.Xp = 100;
        sim.Step(default);
        Assert.NotNull(sim.Decision);
        float time = sim.Time;
        for (int i = 0; i < 600; i++) sim.Step(default);
        Assert.Equal(time, sim.Time);
        sim.Choose(0);
        sim.Step(default);
        Assert.True(sim.Time > time);
    }

    [Fact]
    public void Cards_never_offer_a_fourth_power()
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            using Simulation sim = Start(seed: seed, idle: false);
            foreach (PowerDef def in Data.Powers.Skip(1).Take(2)) sim.Player.Powers.Add(new PowerSlot { Def = def });
            Assert.DoesNotContain(Offers.LevelUp(sim).Cards, c => c.Kind == CardKind.NewPower);
        }
    }

    [Fact]
    public void Diagonal_input_is_not_faster()
    {
        using Simulation sim = Start(idle: false);
        for (int i = 0; i < 30; i++) sim.Step(new InputSnapshot(Vector2.One, false)); // time for the body to turn
        float moved = Vector2.Distance(sim.Player.Position, sim.Player.Previous);
        Assert.Equal(Data.Balance.PlayerSpeed * Simulation.StepSeconds, moved, 0.01f);
    }

    [Fact]
    public void Xp_curve_grows()
    {
        Assert.True(LevelSystem.XpFor(Data.Balance, 10) > LevelSystem.XpFor(Data.Balance, 1));
    }
}

public class ProgressTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("{\"version\":99,\"chips\":5}")]
    [InlineData("{\"version\":1,\"bought\":null}")]
    public void A_missing_or_damaged_save_starts_fresh(string? json) => Assert.Equal(0, Profile.Parse(json).Gold);

    [Fact]
    public void The_stick_floats_by_default_even_for_saves_from_when_it_was_fixed()
    {
        Assert.False(new Profile().FixedStick);
        Profile old = Profile.Parse("""{"version":2,"gold":7,"floatingStick":false}""");
        Assert.False(old.FixedStick);
        Assert.Equal(7, old.Gold);
        old.FixedStick = true;
        Assert.True(Profile.Parse(old.Serialize()).FixedStick);
    }

    [Fact]
    public void A_profile_survives_a_round_trip()
    {
        var profile = new Profile { Gold = 100 };
        profile.AccountXp = Account.XpForLevel(Data, 2);
        profile.Cleared.Add("cabos:2");
        Assert.True(profile.Buy(Data.Shop.First(s => s.Id == "slot_power"), Data));
        Profile again = Profile.Parse(profile.Serialize());
        Assert.Equal(20, again.Gold);
        Assert.True(again.IsCleared("cabos", 1));
    }

    [Fact]
    public void A_map_opens_only_by_beating_the_challenge_of_the_one_before()
    {
        var profile = new Profile();
        Assert.True(profile.MapOpen(Data, 0));
        Assert.False(profile.MapOpen(Data, 1));
        profile.AllMapsOpen = true; // the qa page
        Assert.True(profile.DifficultyOpen(Data, 2, 2));
        Assert.False(profile.MapReached(Data, 1));
        Assert.DoesNotContain("allMapsOpen", profile.Serialize(), StringComparison.OrdinalIgnoreCase);
        profile.AllMapsOpen = false;
        Assert.False(profile.DifficultyOpen(Data, 0, 1));
        profile.Cleared.Add("cabos:1");
        Assert.True(profile.DifficultyOpen(Data, 0, 1));
        Assert.False(profile.DifficultyOpen(Data, 0, 2));
        Assert.False(profile.MapOpen(Data, 1));
        profile.Cleared.Add("cabos:2");
        Assert.True(profile.MapOpen(Data, 1));
        Assert.True(profile.DifficultyOpen(Data, 0, 2));
        Assert.False(profile.MapOpen(Data, 2));
        Assert.All(Data.Monsters, m => Assert.Equal(Data.Account.InitialHeroes.Contains(m.Id), profile.MonsterOpen(Data, m)));
        profile.AccountXp = Account.XpForLevel(Data, Account.MaxLevel(Data));
        Assert.All(Data.Monsters, m => Assert.True(profile.MonsterOpen(Data, m)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Each_difficulty_calls_its_bosses(int difficulty, int bosses)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5, map: 1, difficulty: difficulty) { Immortal = true };
        sim.CheatBoss();
        sim.Step(default);
        Assert.Equal(bosses, sim.Bosses.Count(sim.World.IsAlive));
        Assert.Equal(difficulty == 0 ? 0 : Data.Maps[1].ObjectiveCount, sim.ObjectiveTotal);
    }

    [Fact]
    public void Above_normal_the_objective_is_needed_to_win()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5, difficulty: 1) { Immortal = true };
        sim.BossDefeated = true;
        sim.Step(default);
        Assert.Null(sim.Decision);
        Assert.False(sim.Victorious);
        sim.CheatObjective();
        sim.Step(default);
        Assert.True(sim.TravelLeft > 0);
        var profile = new Profile();
        profile.Finish(sim, Data);
        Assert.True(profile.MapOpen(Data, 1));
    }

    [Fact]
    public void A_roll_goes_through_a_thin_wall_but_not_a_thick_one()
    {
        Balance balance = Data.Balance;
        var map = new Map(3, Data.World, Data.Maps[0]);
        // The outer wall has nothing behind it, so a roll towards it must stop inside the map.
        Vector2 edge = new(Map.TileSize * 2, map.Start.Y);
        Assert.True(PlayerSystem.RollTarget(map, edge, -Vector2.UnitX, balance).X >= Map.TileSize);

        int crossed = 0;
        for (int y = 4; y < Map.Size - 4; y++)
            for (int x = 4; x < Map.Size - 4; x++)
            {
                if (map[x, y] != Tile.Cable || map[x - 1, y] == Tile.Cable || map[x + 1, y] == Tile.Cable) continue;
                Vector2 from = Map.Center(x - 1, y);
                if (map.Blocked(from, balance.PlayerRadius)) continue;
                Vector2 to = PlayerSystem.RollTarget(map, from, Vector2.UnitX, balance);
                Assert.False(map.Blocked(to, balance.PlayerRadius));
                if (to.X > (x + 1) * Map.TileSize) crossed++;
            }
        Assert.True(crossed > 0);
    }

    [Fact]
    public void Rolling_gives_a_moment_of_safety()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5);
        sim.Step(new InputSnapshot(Vector2.UnitX, Roll: true));
        float hp = sim.Player.Hp;
        DamageSystem.HurtPlayer(sim, 50);
        Assert.Equal(hp, sim.Player.Hp);
    }

    [Fact]
    public void The_blizzard_freezes_common_enemies_but_not_bosses()
    {
        var nevi = Data.Monsters.First(m => m.Id == "nevi");
        using var sim = new Simulation(Data, nevi, 5) { Immortal = true };
        sim.Player.UltRank = 1;
        sim.Player.UltCooldown = 0;
        Spawning.At(sim, sim.Player.Position + new Vector2(30, 0), Spawning.Make(sim, Data.EnemyIndex("chaser")));
        Spawning.At(sim, sim.Player.Position + new Vector2(0, -40), Spawning.Make(sim, Data.EnemyIndex("root")));
        sim.Commands.Playback(sim.World);
        GridSystem.Run(sim);
        UltSystem.Cast(sim);
        bool sawSmall = false, sawBoss = false, frozeSmall = false, frozeBoss = false;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++)
            {
                Enemy e = enemies[i];
                if (e.Type == Data.EnemyIndex("chaser")) { sawSmall = true; frozeSmall |= e.Freeze > 0; }
                if (e.Type == Data.EnemyIndex("root")) { sawBoss = true; frozeBoss |= e.Freeze > 0; }
            }
        }
        Assert.True(sawSmall && sawBoss);
        Assert.True(frozeSmall);
        Assert.False(frozeBoss);
    }

    [Fact]
    public void Every_monster_unlocks_grows_and_casts_its_ult()
    {
        foreach (MonsterDef monster in Data.Monsters)
        {
            using var sim = new Simulation(Data, monster, 5) { Immortal = true };
            for (int i = 0; i < 600; i++) sim.Step(default);
            Assert.False(UltSystem.Ready(sim));
            sim.CheatUlt();
            while (sim.Decision is not null) sim.Answer(); // a level gained on the way would hold the run
            sim.Step(new InputSnapshot(Vector2.Zero, false, Ult: true));
            Assert.True(sim.Player.UltCooldown > 0, monster.Id);
            for (int i = 0; i < 600; i++) { sim.Answer(); sim.Step(default); }
            Assert.True(sim.DamageBy.GetValueOrDefault("ult") > 0, monster.Id);
        }
    }

    [Fact]
    public void Every_power_deals_damage()
    {
        foreach (PowerDef def in Data.Powers)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 11) { Immortal = true };
            sim.Player.Powers.Clear();
            sim.Player.Powers.Add(new PowerSlot { Def = def, Level = 5 });
            for (int i = 0; i < 60 * 40; i++)
            {
                if (sim.Decision is not null) { sim.Decision = null; continue; }
                sim.Step(new InputSnapshot(new Vector2(MathF.Cos(i / 60f), MathF.Sin(i / 60f)), false));
            }
            Assert.True(sim.DamageBy.GetValueOrDefault(def.Id) > 0, def.Id);
        }
    }

    [Fact]
    public void Every_map_and_difficulty_runs_to_the_end()
    {
        for (int map = 0; map < Data.Maps.Length; map++)
            for (int difficulty = 0; difficulty < 3; difficulty++)
            {
                using var sim = new Simulation(Data, Data.Monsters[(map * 3 + difficulty) % Data.Monsters.Length], 9, map: map, difficulty: difficulty)
                    { Idle = true, Immortal = true };
                for (int i = 0; i < 60 * 60 * 11 && sim.Outcome == Outcome.Running; i++)
                {
                    sim.Answer();
                    sim.Step(default);
                }
                Assert.True(sim.World.Size < 2500, $"{map}/{difficulty}: {sim.World.Size}");
            }
    }

    /// <summary>Asked for by Igor: the shield is back whole after 15 s without damage, and not before.</summary>
    [Fact]
    public void The_shield_comes_back_whole_after_fifteen_quiet_seconds()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 3) { Idle = true };
        sim.Bonus.Add("shield", 40);
        void Wait(float seconds) { for (int i = 0; i < (int)(seconds * 60); i++) { sim.Answer(); sim.Step(default); } }
        sim.RecomputeStats();
        Wait(0.5f);
        sim.Player.Invulnerable = 0;
        DamageSystem.HurtPlayer(sim, 1000);
        sim.Player.Hp = sim.MaxHp;
        sim.Immortal = true; // nothing else may restart the wait
        Wait(14.5f);
        Assert.Equal(0, sim.Player.Shield);
        Wait(2);
        Assert.Equal(sim.Stats["shield"], sim.Player.Shield);
    }

    /// <summary>Asked for by Igor: at level 1, five attacks of one enemy are the end. Nevi, the one with more life, and Marombyte, whose pose blocks the first, take one more.</summary>
    [Fact]
    public void Five_hits_of_any_enemy_kill_at_level_one()
    {
        foreach (EnemyDef enemy in Data.Enemies.Where(e => e.Weight > 0))
            for (int monster = 0; monster < Data.Monsters.Length; monster++)
            {
                using var sim = new Simulation(Data, Data.Monsters[monster], 3);
                int hits = 0;
                float wait = Data.Balance.HurtSafetySeconds;
                while (sim.Player.Hp > 0)
                {
                    sim.Player.Hp = Math.Min(sim.MaxHp, sim.Player.Hp + (hits > 0 ? Data.Balance.BaseRegen * wait : 0));
                    sim.Player.Invulnerable = 0;
                    DamageSystem.HurtPlayer(sim, enemy.Damage);
                    hits++;
                }
                Assert.InRange(hits, 3, Data.Monsters[monster].MaxHp > 100 || Data.Monsters[monster].PoseSeconds > 0 ? 6 : 5);
                if (enemy.Id == "chaser") Assert.True(hits >= 5, $"{Data.Monsters[monster].Id}: {hits}");
            }
    }
}

internal static class Answers
{
    /// <summary>Answers what is asked with the first choice, or with the last, which refuses, when it cannot be paid.</summary>
    public static void Answer(this Simulation sim)
    {
        if (sim.Decision is not { } asked) return;
        sim.Choose(0);
        if (sim.Decision == asked) sim.Choose(asked.Cards.Length - 1);
    }
}
