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
        foreach (PlayerState p in sim.Players) while (p.Decision is not null) { sim.Use(p.Index); sim.Choose(0); }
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
        (p.Level, p.Bits) = (22, 345);
        p.Modules.Add(Data.Modules[0]);
        p.Powers[0].Level = 9;
        Run(sim, Data.Survival.TravelSeconds + 0.1f);
        Assert.Equal((1, 22), (sim.MapIndex, p.Level));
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
        int tank = Data.EnemyIndex("tank");
        float hp = Spawning.Make(sim, tank).Hp, damage = Spawning.Make(sim, tank).Damage;
        for (int minute = 1; minute <= 4; minute++)
        {
            sim.CheatSkipTime(60);
            Step(sim);
            Assert.Contains("survivalUp", sim.Messages);
            sim.Messages.Clear();
            (float next, float blow) = (Spawning.Make(sim, tank).Hp, Spawning.Make(sim, tank).Damage);
            Assert.True(next > hp * Data.Survival.HpGrowth * 0.99f && blow > damage);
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
    public void The_portal_ends_the_survival_with_a_win()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5) { Immortal = true };
        Structure portal = Portal(sim);
        Decision? Wait() { for (int i = 0; i < 240; i++) { sim.StepAll(Still.AsSpan(0, 1)); if (sim.Decision is { LevelUp: false } d && d.Cards.Any(c => c.Kind == CardKind.LeaveWin)) return d; if (sim.Decision is not null) sim.Choose(0); } return null; }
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
    public void In_a_group_everybody_leaves_together_and_the_fallen_get_up_on_the_next_map()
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

        using Simulation next = Beaten(0, 1, players: 3);
        (next.Players[2].Downed, next.Players[2].Hp) = (true, 0);
        Run(next, Data.Survival.TravelSeconds + 0.2f);
        Assert.Equal(1, next.MapIndex);
        Assert.All(next.Players, p => Assert.True(!p.Downed && p.Hp > 0));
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
        Assert.Equal([0, 1, 2], one.Beaten);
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
}
