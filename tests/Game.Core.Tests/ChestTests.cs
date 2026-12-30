using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class ChestTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static List<(Vector2 At, int Kind)> Chests(Simulation sim)
    {
        var found = new List<(Vector2, int)>();
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
            for (int i = 0; i < chunk.Count; i++)
                if (chunk.GetSpan<Pickup>()[i].Kind == PickupKind.Chest) found.Add((chunk.GetSpan<Position>()[i].Value, chunk.GetSpan<Pickup>()[i].Value));
        return found;
    }

    private static void Kill(Simulation sim, Func<Enemy, bool> which)
    {
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            for (int i = 0; i < chunk.Count; i++)
                if (which(chunk.GetSpan<Enemy>()[i])) sim.AddHit(chunk.Entity(i), 1e9f, false, false);
    }

    private static bool IsBoss(Enemy e) => Data.Enemies[e.Type].Behavior == "boss";

    /// <summary>One step of a hero that nothing can hurt, with level-up cards put away.</summary>
    private static void Step(Simulation sim)
    {
        foreach (PlayerState p in sim.Players) { p.Hp = 1000; p.Xp = 0; }
        if (sim.Decision is { LevelUp: true }) sim.Decision = null;
        sim.StepAll(new InputSnapshot[sim.Players.Length]);
    }

    [Fact]
    public void A_miniboss_leaves_a_chest_that_opens_when_reached()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 3);
        SpawnSystem.SpawnNear(sim, Data.EnemyIndex(sim.Area.Miniboss), miniboss: true);
        sim.Commands.Playback(sim.World);
        Kill(sim, e => e.Miniboss);
        Step(sim);
        (Vector2 at, int kind) = Assert.Single(Chests(sim));
        Assert.Equal(2, kind); // alone miniboss: powers and improvements
        for (int i = 0; i < 60; i++) Step(sim);
        Assert.Null(sim.Decision); // it stays there and is never pulled
        Assert.Equal(at, Assert.Single(Chests(sim)).At);
        sim.Player.Position = sim.Player.Previous = at;
        Step(sim);
        Assert.True(sim.Decision is { Chest: true, PickOne: true });
        Assert.Empty(Chests(sim));
        Card[] cards = sim.Decision!.Cards;
        Assert.Equal(Data.Drops.ChestOptions, cards.Length);
        Assert.All(cards, c => Assert.True(c.Kind is CardKind.PowerUp or CardKind.NewPower or CardKind.Protocol or CardKind.Stat));
        int before = sim.Player.Powers.Count + sim.Player.Powers.Sum(p => p.Level) + sim.Player.Protocols.Count + sim.Player.Protocols.Values.Sum();
        sim.Choose(0);
        int after = sim.Player.Powers.Count + sim.Player.Powers.Sum(p => p.Level) + sim.Player.Protocols.Count + sim.Player.Protocols.Values.Sum();
        Assert.True(after > before);
    }

    [Fact]
    public void A_boss_leaves_a_better_chest_and_the_run_waits_for_it()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed);
            sim.CheatBoss();
            Kill(sim, IsBoss);
            Step(sim);
            Assert.True(sim.BossDefeated);
            (Vector2 at, int kind) = Assert.Single(Chests(sim));
            Assert.Equal((1, 1), (kind, sim.BossChests));
            sim.Player.Position = sim.Player.Previous = at + new Vector2(0, 300);
            for (int i = 0; i < 60; i++) { Step(sim); Assert.True(sim.Decision is null, "asked before the chest was opened"); }
            int bits = sim.Player.Bits;
            sim.Player.Position = sim.Player.Previous = at;
            Step(sim);
            Assert.True(sim.Decision is { Chest: true, PickOne: true });
            Card[] cards = sim.Decision!.Cards;
            Assert.Equal(Data.Drops.ChestOptions, cards.Length);
            Assert.All(cards, c =>
            {
                Assert.True(c.Kind is CardKind.PowerUp or CardKind.NewPower or CardKind.Protocol or CardKind.Stat);
                if (c.Kind != CardKind.NewPower) Assert.True(c.Rarity >= Data.Drops.BossChestMinRarity, $"{c.Title}: rarity {c.Rarity}");
            });
            Assert.Equal(bits + Data.Drops.BossChestBits, sim.Player.Bits);
            sim.Choose(0);
            Assert.Null(sim.Decision);
            Step(sim);
            Assert.True(sim.Surviving);
        }
    }

    [Fact]
    public void Nobody_is_held_by_a_chest_they_leave_behind()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 4);
        sim.CheatBoss();
        Kill(sim, IsBoss);
        Step(sim);
        sim.Player.Position = sim.Player.Previous = Chests(sim)[0].At + new Vector2(0, 300);
        for (int i = 0; i < Data.Drops.BossChestWait * 60 + 5 && !sim.Surviving; i++) Step(sim);
        Assert.True(sim.Surviving);
    }

    [Fact]
    public void A_chest_never_lands_where_nobody_can_walk()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5);
        int walls = 0;
        for (int y = 2; y < Map.Size - 2; y += 3)
            for (int x = 2; x < Map.Size - 2; x += 3)
                if (sim.Map[x, y] == Tile.Cable) { walls++; Spawning.Chest(sim, Map.Center(x, y), 0); }
        sim.Commands.Playback(sim.World);
        var chests = Chests(sim);
        Assert.True(walls > 20);
        Assert.Equal(walls, chests.Count);
        Assert.All(chests, c => { (int x, int y) = Map.TileOf(c.At); Assert.True(sim.Player.Field.Reaches(x, y)); });
    }

    [Fact]
    public void In_a_group_everyone_gets_a_share_and_two_chests_open_one_after_the_other()
    {
        using var sim = new Simulation(Data, [new Entrant(Data.Monsters[0], new RunRules()), new Entrant(Data.Monsters[1], new RunRules())], 6);
        Spawning.Chest(sim, sim.Player.Position, 0);
        Spawning.Chest(sim, sim.Player.Position, 0);
        sim.Commands.Playback(sim.World);
        for (int left = 1; left >= 0; left--)
        {
            Step(sim);
            Assert.Equal(left, Chests(sim).Count);
            Assert.All(sim.Players, p => Assert.True(p.Decision is { Chest: true, PickOne: true }));
            Assert.All(sim.Players, p => Assert.Equal(Data.Drops.ChestOptions, p.Decision!.Cards.Length));
            foreach (PlayerState p in sim.Players) { sim.Use(p.Index); sim.Choose(0); }
            sim.Use(sim.Local);
        }
        float StatSum(PlayerState p)
        {
            float sum = 0;
            foreach (string stat in Stats.All) sum += p.Gained[stat];
            return sum;
        }
        Assert.All(sim.Players, p => Assert.True(p.Modules.Count > 0 || StatSum(p) > 0));
    }

    [Fact]
    public void The_draw_knows_the_best_rarity_that_is_coming()
    {
        Decision Of(params Card[] cards) => new("", cards);
        Card Stat(int rarity) => new(CardKind.Stat, "", "", rarity);
        Assert.Equal(3, Of(Stat(0), Stat(3), Stat(1)).Luck(Data.Cards));
        Assert.Equal(Data.Cards.NewPowerRarity, Of(Stat(0), new Card(CardKind.NewPower, "", "")).Luck(Data.Cards));
        Assert.Equal(-1, Of(new Card(CardKind.Buy, "", "", 4), new Card(CardKind.Leave, "", "")).Luck(Data.Cards)); // a shop hides nothing
        Assert.Equal(0, (Of(new Card(CardKind.Heal, "", "")) with { LevelUp = true }).Luck(Data.Cards));
        Assert.Equal([0, 2, 3, 4], Data.Modules.Select(Offers.RarityOf).Distinct().Order());
    }
}
