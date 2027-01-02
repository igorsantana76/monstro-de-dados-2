using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: after the boss, survival until the player leaves by the portal; above Normal, the next map first.</summary>
public class JourneyTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static readonly InputSnapshot[] Still = new InputSnapshot[4];

    private static Simulation Beaten(int map, int difficulty, int players = 1)
    {
        var sim = new Simulation(Data, [.. Enumerable.Range(0, players).Select(i => new Entrant(Data.Monsters[i], new RunRules()))], 5, map, difficulty) { Immortal = true };
        Run(sim, 30);
        sim.CheatWin();
        Run(sim, 0.1f);
        return sim;
    }

    private static void Step(Simulation sim)
    {
        foreach (PlayerState p in sim.Players)
        {
            if (p.Decision is null || p.DecisionVoted) continue;
            sim.Use(p.Index);
            if (p.Decision.Group) sim.Choose(0); else sim.Answer();
        }
        sim.Use(sim.Local);
        sim.StepAll(Still.AsSpan(0, sim.Players.Length));
    }

    private static void Run(Simulation sim, float seconds) { for (int i = 0; i < seconds * 60; i++) Step(sim); }

    private static Structure Portal(Simulation sim) => sim.Map.Structures.Single(s => s.Kind == StructureKind.Portal);

    private static void Place(PlayerState p, Vector2 at) => p.Position = p.Previous = at;

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(1, 2, false)]
    [InlineData(2, 1, true)]
    [InlineData(2, 2, true)]
    public void A_beaten_map_leads_to_survival_or_to_the_next_one(int map, int difficulty, bool survives)
    {
        using Simulation sim = Beaten(map, difficulty);
        Assert.Equal([map], sim.Beaten);
        Assert.Equal(survives, sim.Surviving);
        Assert.Equal(!survives, sim.TravelLeft > 0);
        if (survives) { Assert.InRange(sim.Time, 0, 0.2f); Run(sim, 5); Assert.InRange(sim.Time, 4.9f, 5.2f); Assert.Equal(map, sim.MapIndex); return; }
        Run(sim, Data.Survival.TravelSeconds + 0.1f);
        Assert.Equal(map + 1, sim.MapIndex);
        Assert.False(sim.Victorious || sim.BossCalled || sim.Surviving);
        Assert.InRange(sim.Time, 0, 0.3f);
        Assert.Equal(sim.RunLength + Data.Balance.BossGraceSeconds, sim.FormatStart);
        Assert.Equal((0, Data.Maps[map + 1].ObjectiveCount), (sim.ObjectiveDone, sim.ObjectiveTotal));
        Assert.All(sim.Residents, n => Assert.Equal(Data.Maps[map + 1].Id, n.Map));
    }

    [Fact]
    public void The_hero_takes_everything_along_and_the_whole_way_can_be_walked()
    {
        using Simulation sim = Beaten(0, 1);
        PlayerState p = sim.Player;
        // The carry-over test is not about towers: do not let a nearby one spend the Bits while travelling.
        foreach (Structure s in sim.Map.Structures) s.Used = true;
        (p.Level, p.TotalLevel, p.Bits) = (22, 22, 345);
        p.Modules.Add(Data.Modules[0]);
        p.Powers[0].Level = 9;
        Run(sim, Data.Survival.TravelSeconds + 0.1f);
        Assert.Equal((1, 1, 22), (sim.MapIndex, p.Level, p.TotalLevel));
        Assert.True(p.Bits >= 345);
        Assert.Contains(Data.Modules[0], p.Modules);
        Assert.True(p.Powers[0].Level >= 9);
        Assert.False(sim.Map.Blocked(p.Position, Data.Balance.PlayerRadius));
        Run(sim, 20);
        Assert.True(sim.World.CountEntities(in GridSystem.Enemies) > 5);
        sim.CheatWin();
        Run(sim, Data.Survival.TravelSeconds + 0.3f);
        Assert.Equal(2, sim.MapIndex);
        sim.CheatWin();
        Run(sim, 0.3f);
        Assert.True(sim.Surviving);
        Assert.Equal([0, 1, 2], sim.Beaten);
    }

    [Fact]
    public void Survival_gets_harder_each_minute_with_the_strongest_enemies_only()
    {
        using Simulation sim = Beaten(0, 0);
        float hp = SurvivalSystem.Hp(sim), damage = SurvivalSystem.Damage(sim);
        for (int minute = 1; minute <= 4; minute++)
        {
            sim.CheatSkipTime(60);
            Step(sim);
            Assert.Contains("survivalUp", sim.Messages);
            sim.Messages.Clear();
            (float next, float blow) = (SurvivalSystem.Hp(sim), SurvivalSystem.Damage(sim));
            if (minute == 1) { Assert.Equal(hp, next, 2); Assert.Equal(damage, blow, 2); } // frozen until 2:00
            else Assert.True(next > hp * 1.3f && blow > damage);
            (hp, damage) = (next, blow);
        }
        foreach (MapDef map in Data.Maps)
        {
            using Simulation there = Beaten(Array.IndexOf(Data.Maps, map), 0);
            Assert.InRange(map.Enemies.Count(id => SurvivalSystem.Weight(there, id) > 0), 1, Data.Survival.Kinds);
            Assert.Equal(0, SurvivalSystem.Weight(there, "swarm"));
        }
    }

    [Fact]
    public void Survival_enemies_come_in_one_tight_block_from_the_same_side()
    {
        using Simulation sim = Beaten(1, 0);
        sim.Player.Invulnerable = 1e9f;
        sim.CheatKillAll();
        Run(sim, 0.1f);
        Run(sim, 1);
        Vector2 dir = new(MathF.Cos(sim.SurvivalSide), MathF.Sin(sim.SurvivalSide));
        int found = 0;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            Span<Position> positions = chunk.GetSpan<Position>();
            for (int i = 0; i < chunk.Count; i++)
            {
                if (enemies[i].Miniboss) continue;
                Assert.True(enemies[i].Tight);
                Assert.True(Vector2.Dot(positions[i].Value - sim.Player.Position, dir) > 0);
                found++;
            }
        }
        Assert.True(found >= 2);
    }

    [Fact]
    public void Survival_grows_with_the_cube_of_its_steps_and_rises_in_speed_every_minute_to_its_floor()
    {
        using Simulation sim = Beaten(0, 0);
        Survival v = Data.Survival;
        Assert.Equal(v.SpeedSecondsStart, SurvivalSystem.ArrivalSeconds(sim), 4);
        Assert.Equal(v.HpStart, SurvivalSystem.Hp(sim), 2);
        Assert.Equal(v.DamageStart, SurvivalSystem.Damage(sim), 2);
        sim.CheatSkipTime(5 * 60);
        float age = sim.Time - v.FreezeSeconds;
        float n = 1 + (int)(age / v.StepSeconds);
        Assert.Equal(v.HpStart * MathF.Pow(1 + n / v.HpCurve, 3), SurvivalSystem.Hp(sim), 2);
        Assert.Equal(v.DamageStart * MathF.Pow(1 + n / v.DamageCurve, 3), SurvivalSystem.Damage(sim), 2);
        float ring = (Data.Balance.SpawnMinDistance + Data.Balance.SpawnMaxDistance) / 2;
        sim.CheatSkipTime(2 * 60);
        Assert.Equal(v.SpeedSecondsEnd, SurvivalSystem.ArrivalSeconds(sim), 4);
        Assert.Equal(ring / v.SpeedSecondsEnd, SurvivalSystem.Speed(sim), 2);
        sim.CheatSkipTime(30 * 60);
        Assert.Equal(v.SpeedSecondsEnd, SurvivalSystem.ArrivalSeconds(sim), 4);
    }

    [Theory]
    [InlineData(130, 1)]
    [InlineData(190, 2)]
    [InlineData(250, 3)]
    [InlineData(310, 4)]
    [InlineData(370, 5)]
    public void Each_minute_after_the_freeze_rises_one_speed_step(int seconds, int step)
    {
        using Simulation sim = Beaten(0, 0);
        Survival v = Data.Survival;
        sim.CheatSkipTime(seconds);
        int steps = (int)MathF.Round(v.SpeedRampSeconds / v.SpeedStepSeconds);
        Assert.Equal(v.SpeedSecondsStart * MathF.Pow(v.SpeedSecondsEnd / v.SpeedSecondsStart, (float)step / steps), SurvivalSystem.ArrivalSeconds(sim), 4);
    }

    [Fact]
    public void Survival_multipliers_are_frozen_for_the_first_two_minutes_without_a_boss()
    {
        using Simulation sim = Beaten(0, 0);
        Survival v = Data.Survival;
        sim.CheatSkipTime(60);
        Assert.Equal(v.HpStart, SurvivalSystem.Hp(sim), 2);
        Assert.Equal(v.DamageStart, SurvivalSystem.Damage(sim), 2);
        Assert.Equal(v.SpeedSecondsStart, SurvivalSystem.ArrivalSeconds(sim), 4);
        sim.CheatSkipTime(60);
        Assert.True(SurvivalSystem.Hp(sim) > v.HpStart * 1.3f);
        Assert.True(SurvivalSystem.Damage(sim) > v.DamageStart);
    }

    [Fact]
    public void Survival_with_a_boss_starts_at_base_multipliers_and_freezes_until_it_falls_or_three_minutes()
    {
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 5, 0, 0) { Immortal = true };
        sim.CheatSkipTime(sim.RunLength - 10);
        SpawnSystem.CallBoss(sim, sim.Map.Start + new Vector2(150, 0), now: true);
        Run(sim, 11);
        Assert.True(sim.Surviving && sim.SurvivalBossAtStart);
        Assert.Equal(Data.Survival.BossHpStart, SurvivalSystem.Hp(sim), 2);
        Assert.Equal(Data.Survival.BossDamageStart, SurvivalSystem.Damage(sim), 2);
        Run(sim, 60);
        Assert.Equal(Data.Survival.BossHpStart, SurvivalSystem.Hp(sim), 2);
        sim.CheatWin();
        Run(sim, 0.1f);
        Assert.True(SurvivalSystem.Hp(sim) > Data.Survival.BossHpStart * 1.3f);

        using var stuck = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 5, 0, 0) { Immortal = true };
        stuck.CheatSkipTime(stuck.RunLength - 10);
        SpawnSystem.CallBoss(stuck, stuck.Map.Start + new Vector2(150, 0), now: true);
        Run(stuck, 11 + Data.Survival.BossFreezeSeconds);
        Assert.True(stuck.Surviving && stuck.SurvivalBossAtStart && !stuck.BossDefeated);
        Assert.True(SurvivalSystem.Hp(stuck) > Data.Survival.BossHpStart * 1.3f);
    }

    [Fact]
    public void A_test_preset_starts_at_five_fifteen_with_three_powers_and_three_protocols_at_level_ten()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5);
        sim.CheatPreset(3, 10, 3, 10, 5 * 60 + 15);
        Assert.Equal(3, sim.Player.Powers.Count);
        Assert.All(sim.Player.Powers, slot => Assert.Equal(10, slot.Level));
        Assert.Equal(3, sim.Player.Protocols.Count);
        Assert.All(sim.Player.Protocols.Values, level => Assert.Equal(10, level));
        Assert.InRange(sim.Time, 5 * 60 + 15, 5 * 60 + 15.1f);
    }

    [Fact]
    public void Survival_minibosses_rise_in_sight_of_the_hero_before_walking()
    {
        using Simulation sim = Beaten(0, 0);
        Vector2 hero = sim.Player.Position;
        sim.CheatSkipTime(60);
        Step(sim);
        Assert.Contains("survivalUp", sim.Messages);
        List<Entity> bosses = [];
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            foreach (int i in chunk) if (chunk.GetSpan<Enemy>()[i].Miniboss) bosses.Add(chunk.Entity(i));
        Assert.Single(bosses);
        Entity boss = bosses[0];
        Vector2 at = sim.World.Get<Position>(boss).Value;
        Assert.Equal(EnemySystem.Rising, sim.World.Get<Enemy>(boss).State);
        Assert.InRange(Vector2.Distance(at, hero), Data.Survival.MinibossRiseDistance * 0.5f, Data.Survival.MinibossRiseDistance + 8);
        Run(sim, Data.Survival.MinibossRiseSeconds - 0.1f);
        Assert.Equal(EnemySystem.Rising, sim.World.Get<Enemy>(boss).State);
        Assert.Equal(at, sim.World.Get<Position>(boss).Value);
        Run(sim, 0.2f);
        Assert.Equal(0, sim.World.Get<Enemy>(boss).State);
    }

    [Fact]
    public void A_fast_enemy_that_crosses_the_hero_in_one_step_still_touches()
    {
        using Simulation sim = Beaten(0, 0);
        List<Entity> old = [];
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            foreach (int i in chunk) old.Add(chunk.Entity(i));
        foreach (Entity e in old) sim.World.Destroy(e);
        sim.CheatSkipTime(5 * 60);
        sim.Immortal = false;
        (sim.Player.Hp, sim.Player.Invulnerable) = (100, 0);
        float before = sim.Player.Hp;
        Vector2 at = sim.Player.Position + new Vector2(20, 0);
        Enemy enemy = Spawning.Make(sim, Data.EnemyIndex("chaser"));
        Spawning.At(sim, at, enemy);
        sim.Commands.Playback(sim.World);
        Step(sim);
        Assert.True(sim.Player.Hp < before, "the fast body should have touched the hero on its way through");
    }

    [Fact]
    public void The_next_map_takes_the_easiest_numbers_with_the_strength_of_the_trip_falling()
    {
        using Simulation sim = Beaten(0, 2);
        Run(sim, Data.Survival.TravelSeconds + 0.1f);
        Assert.Equal((1, 2, Data.Difficulties[0]), (sim.Travels, sim.DifficultyIndex, sim.Foes));
        Assert.InRange(sim.MapClock, 0, 0.2f);
        Finale f = Data.Finale;
        Assert.Equal(f.TravelHp[0], FinaleSystem.Fade(sim, f.TravelHp, f.TravelHpEnd), 0);
        sim.CheatSkipTime(f.TravelFadeSeconds + 30);
        Assert.Equal(f.TravelHpEnd[0], FinaleSystem.Fade(sim, f.TravelHp, f.TravelHpEnd), 2);
    }

    [Theory]
    [InlineData(0, 0, 1f, 1)]
    [InlineData(0, 1, 1.25f, 1)]
    [InlineData(0, 2, 1.5f, 2)]
    public void The_life_of_a_boss_is_its_base_times_the_fixed_seven_minute_value_and_the_difficulty(int map, int difficulty, float factor, int bosses)
    {
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 5, map, difficulty) { Immortal = true };
        Assert.Equal(40, FinaleSystem.Moment(sim, 0));
        Assert.Equal(40, FinaleSystem.Moment(sim, 29.9f));
        Assert.Equal(60, FinaleSystem.Moment(sim, 360));
        Assert.Equal(60, FinaleSystem.Moment(sim, sim.RunLength));
        Assert.Equal(60, FinaleSystem.Moment(sim, sim.RunLength + 600));
        sim.CheatSkipTime(120);
        SpawnSystem.CallBoss(sim, sim.Map.Start, now: true);
        Assert.Equal(bosses, sim.Bosses.Count);
        foreach (Entity boss in sim.Bosses)
        {
            Enemy e = sim.World.Get<Enemy>(boss);
            float expected = Data.Enemies[e.Type].Hp * Data.Finale.BossHpBase * factor;
            Assert.InRange(e.MaxHp, expected * 0.999f, expected * 1.001f);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void At_the_end_of_the_clock_everything_comes_and_the_walls_fall(int map)
    {
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 5, map, 1) { Immortal = true };
        sim.CheatSkipTime(sim.RunLength - 0.5f);
        Run(sim, 1);
        Assert.True(sim.Surviving && sim.BossCalled && !sim.BossDefeated);
        Assert.Contains("siege", sim.Messages);
        Assert.NotEmpty(sim.Map.Rubble);
        Assert.All(sim.Map.Rubble, w => Assert.False(sim.Map.Solid(w)));
        Assert.True(sim.Map.Solid(new Vector2(1, 1)));
        int minibosses = 0;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            foreach (int i in chunk) if (enemies[i].Miniboss) minibosses++;
        }
        Assert.Equal(10, minibosses);
    }

    [Fact]
    public void A_boss_already_called_brings_no_minibosses_and_keeps_the_walls()
    {
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules())], 5, 0, 0) { Immortal = true };
        sim.CheatSkipTime(sim.RunLength - 10);
        SpawnSystem.CallBoss(sim, sim.Map.Start + new Vector2(150, 0), now: true);
        Run(sim, 11);
        Assert.True(sim.Surviving && sim.BossCalled);
        Assert.Single(sim.Bosses);
        Assert.Empty(sim.Map.Rubble);
    }

    [Fact]
    public void The_portal_ends_the_survival_with_a_win()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5) { Immortal = true };
        Structure portal = Portal(sim);
        Decision? Wait() { for (int i = 0; i < 240; i++) { sim.StepAll(Still.AsSpan(0, 1)); if (sim.Decision is { LevelUp: false } d && d.Cards.Any(c => c.Kind == CardKind.LeaveWin)) return d; sim.Answer(); } return null; }
        // On it already when the survival begins: nothing is asked until the player comes back.
        Place(sim.Player, portal.Position);
        sim.CheatWin();
        Assert.Null(Wait());
        Assert.True(sim.Surviving);
        Place(sim.Player, sim.Map.Start);
        Assert.Null(Wait());
        Place(sim.Player, portal.Position);
        Decision asked = Wait()!;
        sim.Choose(Array.FindIndex(asked.Cards, c => c.Kind == CardKind.Stay));
        Assert.True(sim.Surviving && sim.Outcome == Outcome.Running);
        Assert.Null(Wait());
        Place(sim.Player, sim.Map.Start);
        Assert.Null(Wait());
        Place(sim.Player, portal.Position);
        asked = Wait()!;
        sim.Choose(Array.FindIndex(asked.Cards, c => c.Kind == CardKind.LeaveWin));
        Assert.Equal(Outcome.Won, sim.Outcome);
    }

    [Fact]
    public void In_a_group_everybody_leaves_together_and_a_beaten_map_is_followed_by_survival()
    {
        using Simulation sim = Beaten(0, 0, players: 3);
        Structure portal = Portal(sim);
        foreach (PlayerState p in sim.Players) Place(p, sim.Map.Start);
        Run(sim, 0.1f);
        Place(sim.Players[1], portal.Position);
        sim.Messages.Clear();
        Run(sim, 4);
        Assert.Equal(Outcome.Running, sim.Outcome);
        Assert.Single(sim.Messages, m => m == "waitGroup");
        foreach (PlayerState p in sim.Players) Place(p, portal.Position);
        Run(sim, 4); // the first card is to win
        Assert.Equal(Outcome.Won, sim.Outcome);

        // With friends no difficulty leads to the next map: survival, or leaving.
        using Simulation next = Beaten(0, 1, players: 3);
        Assert.False(next.HasNextMap);
        Run(next, Data.Survival.TravelSeconds + 0.2f);
        Assert.Equal((0, true), (next.MapIndex, next.Surviving));
    }

    [Fact]
    public void Every_phone_of_a_group_makes_the_same_journey()
    {
        using Simulation one = Beaten(0, 2, players: 3), other = Beaten(0, 2, players: 3);
        other.Dispose();
        using Simulation again = Beaten(0, 2, players: 3);
        for (int part = 0; part < 3; part++)
        {
            for (int i = 0; i < 60 * 25; i++)
            {
                Step(one);
                Step(again);
                if (i % 60 == 0) Assert.Equal(one.Checksum(), again.Checksum());
            }
            one.CheatWin();
            again.CheatWin();
        }
        Assert.True(one.Surviving);
        Assert.Equal([0], one.Beaten);
    }

    [Fact]
    public void A_win_is_kept_at_once_and_paid_once()
    {
        using Simulation sim = Beaten(0, 1);
        var profile = new Profile();
        int missions = profile.Secure(sim, Data);
        Assert.True(profile.IsCleared("cabos", 1) && profile.MapOpen(Data, 1));
        Assert.True(missions > 0);
        Assert.Equal(0, profile.Secure(sim, Data));
        // Dying on the second map keeps the first.
        Run(sim, Data.Survival.TravelSeconds + 1);
        sim.Immortal = false;
        sim.CheatDie();
        Step(sim);
        Assert.Equal(Outcome.Lost, sim.Outcome);
        int before = profile.Gold, earned = profile.Finish(sim, Data);
        Assert.Equal(before + earned, profile.Gold);
        Assert.InRange(earned, Data.Economy.WinGold, Data.Economy.MaxRunGold);
        Assert.False(profile.IsCleared("deserto", 1));
        Assert.Equal("cabos:2", Assert.Single(profile.Cleared));
        // Beaten on Hardcore along the way, a map is open there, and on the easier ones.
        profile.Cleared.Add("deserto:3");
        Assert.True(profile.DifficultyOpen(Data, 1, 1) && profile.DifficultyOpen(Data, 1, 2));
    }

    [Fact]
    public void Nobody_is_hurt_on_the_way_to_the_next_map()
    {
        using Simulation sim = Beaten(0, 1);
        sim.Immortal = false;
        sim.Player.Invulnerable = 0;
        float hp = sim.Player.Hp;
        DamageSystem.HurtPlayer(sim, 50);
        Assert.Equal(hp, sim.Player.Hp);
        Run(sim, Data.Survival.TravelSeconds + 1);
        Assert.Equal((1, Outcome.Running), (sim.MapIndex, sim.Outcome));
    }

    [Fact]
    public void A_beaten_map_stops_the_run_until_everybody_has_seen_it()
    {
        Content content = Data;
        Entrant hero = new(content.Monsters[0], new RunRules());
        using var sim = new Simulation(content, [hero, hero], 5) { Cheers = true };
        void Step(int steps) { for (int i = 0; i < steps; i++) sim.StepAll([default, default]); }
        sim.CheatWin();
        Step(1);
        Assert.True(sim.Cheering);
        float time = sim.Time;
        sim.Use(0);
        sim.GoOnPlaying();
        Step(300);
        Assert.True(sim.Cheering); // the other one is still looking
        Assert.Equal(time, sim.Time);
        Step((int)(content.Coop.CheerSeconds * 60) - 290);
        Assert.False(sim.Cheering); // but not for ever
        Step(1);
        Assert.True(sim.Time > 0 && sim.Players.All(p => p.Invulnerable > 1));
    }
}
