using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class QuantityTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    public static TheoryData<string> Powers => [.. Data.Powers.Select(p => p.Id)];

    private static Simulation Start(string power, int quantity)
    {
        var sim = new Simulation(Data, Data.Monsters[0], 7) { Immortal = true };
        sim.Player.Xp = -99999; // no cards in the middle of a test
        sim.Player.Powers.Clear();
        sim.Player.Powers.Add(new PowerSlot { Def = Data.Powers.First(p => p.Id == power) });
        sim.Bonus.Add("count", quantity);
        sim.RecomputeStats();
        return sim;
    }

    private static void Put(Simulation sim, Vector2 at)
    {
        Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex("tank"), false);
        (e.Hp, e.MaxHp, e.Speed, e.Damage) = (1e7f, 1e7f, 0, 0);
        sim.World.Create(new Position { Value = at }, new PreviousPosition { Value = at }, e);
    }

    /// <summary>Damage dealt to a ring of sturdy enemies all around the hero.</summary>
    private static float Dealt(string power, int quantity, float seconds = 8)
    {
        using Simulation sim = Start(power, quantity);
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12;
            Put(sim, sim.Player.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 28);
        }
        // A wide circle, for what covers ground: each part of an attack lands apart from the others.
        for (int i = 0; i < 18; i++)
        {
            float a = i * MathF.Tau / 18;
            Put(sim, sim.Player.Position + new Vector2(MathF.Cos(a), MathF.Sin(a)) * 62);
        }
        // And a few close by, for the powers that act at his feet.
        for (int i = 0; i < 3; i++) Put(sim, sim.Player.Position + new Vector2(5 + 6 * i, 0));
        for (int i = 0; i < seconds * 60; i++)
            sim.Step(new InputSnapshot { Move = new Vector2(i / 8 % 2 == 0 ? 1 : -1, 0) }); // the trail only follows who walks
        return sim.Player.DamageBy.GetValueOrDefault(power);
    }

    [Theory, MemberData(nameof(Powers))]
    public void One_more_makes_every_power_stronger(string power)
    {
        float one = Dealt(power, 0), two = Dealt(power, 1);
        Assert.True(one > 0, $"{power} hit nobody");
        Assert.True(two > one * 1.05f, $"{power}: {one} with none, {two} with one more");
    }

    [Theory, MemberData(nameof(Powers))]
    public void The_most_there_is_never_weakens_a_power(string power)
    {
        float some = Dealt(power, 2), all = Dealt(power, Data.Combat.QuantityMax);
        Assert.True(all >= some * 0.98f, $"{power}: {some} with two more, {all} with the most");
    }

    /// <summary>Igor's rule: with quantity 3 there are three attacks on three enemies, never two on the same one.</summary>
    [Theory, MemberData(nameof(Powers))]
    public void Quantity_never_strikes_the_same_enemy_twice(string power)
    {
        float Alone(int quantity)
        {
            using Simulation sim = Start(power, quantity);
            // Mines are laid at the hero's feet; the others aim ahead of the walking hero.
            Put(sim, sim.Player.Position + (power == "mines" ? new Vector2(0, 14) : new Vector2(24, 0)));
            for (int i = 0; i < 480; i++) sim.Step(new InputSnapshot { Move = new Vector2(i / 8 % 2 == 0 ? 1 : -1, 0) });
            // Only what the one enemy took: others arrive meanwhile, and may take their share.
            float taken = 0;
            sim.World.Query(new QueryDescription().WithAll<Enemy>(), (ref Enemy e) => { if (e.MaxHp > 1e6f) taken = e.MaxHp - e.Hp; });
            return taken;
        }
        float one = Alone(0), most = Alone(3);
        Assert.InRange(most, one * 0.7f, one * 1.25f);
    }

    [Theory, InlineData("fire_arc"), InlineData("beam")]
    public void Two_straight_attacks_go_front_and_back(string power)
    {
        using Simulation sim = Start(power, 1);
        Put(sim, sim.Player.Position + new Vector2(30, 0));
        Put(sim, sim.Player.Position - new Vector2(34, 0));
        for (int i = 0; i < 60; i++) sim.Step(default);
        var query = new QueryDescription().WithAll<Enemy, Position>();
        int hurt = 0;
        sim.World.Query(in query, (ref Enemy e) => { if (e.Hp < e.MaxHp && e.MaxHp > 1e6f) hurt++; });
        Assert.Equal(2, hurt);
    }

    [Fact]
    public void It_comes_whole_and_stops_at_its_ceiling()
    {
        using Simulation sim = Start("homing", 0);
        ProtocolDef tome = Data.Protocols.First(p => p.Stat == "count");
        int most = Data.Combat.QuantityMax, seen = 0;
        for (int i = 0; i < 4000 && sim.Player.Quantity < most; i++)
        {
            Decision offer = Offers.LevelUp(sim);
            if (offer.Cards.FirstOrDefault(c => c.Id == tome.Id) is not { } card) continue;
            int before = sim.Player.Quantity;
            Offers.Apply(sim, offer, card);
            int gain = sim.Player.Quantity - before;
            Assert.InRange(gain, 1, 2);
            Assert.StartsWith(tome.Text.Replace("{0}", gain.ToString()), card.Text);
            seen++;
        }
        Assert.InRange(seen, 1, most);
        Assert.Equal(most, sim.Player.Quantity);
        for (int i = 0; i < 300; i++)
        {
            Assert.DoesNotContain(Offers.LevelUp(sim).Cards, c => c.Id == tome.Id || c.Id.EndsWith("|count"));
            Assert.DoesNotContain(Offers.Statue(sim, sim.Map.Structures[0]).Cards, c => c.Id == "count");
            Assert.DoesNotContain(Offers.Download(sim, sim.Map.Structures[0]).Cards.Where(c => c.Kind == CardKind.Buy), c => Data.Modules.First(m => m.Id == c.Id).Stat == "count");
        }
        sim.Bonus.Add("count", 9);
        sim.RecomputeStats();
        Assert.Equal(most, sim.Player.Quantity);
        // An evolution is not lost for having come after the ceiling.
        (sim.Player.First, sim.Player.Stage) = (Array.FindIndex(Data.Monsters[0].Branches, b => b.Stat == "count"), 1);
        sim.RecomputeStats();
        Assert.Equal(most + 1, (int)sim.Stats["count"]);
    }
}
