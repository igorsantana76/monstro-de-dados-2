using System.Numerics;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: ivy, live floor and walls follow the content files, and what the floor does comes in ticks.</summary>
public class GroundTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static Content With(string file, params (string Path, string Value)[] values)
    {
        var store = new ContentStore(f => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), f)));
        foreach ((string path, string value) in values) store.Set(file, path, value);
        return store.Load();
    }

    private static int Count(Content content, int map, Tile tile, ulong seed = 5)
    {
        var made = new Map(seed, content.World, content.Maps[map]);
        int found = 0;
        for (int y = 1; y < Map.Size - 1; y++) for (int x = 1; x < Map.Size - 1; x++) if (made[x, y] == tile) found++;
        return found;
    }

    private static Simulation On(Content content, int map, Tile tile, out Vector2 at)
    {
        var sim = new Simulation(content, content.Monsters[0], 5, map: map);
        sim.Player.Xp = -99999;
        for (int y = 1; y < Map.Size - 1; y++)
            for (int x = 1; x < Map.Size - 1; x++)
                if (sim.Map[x, y] == tile) { sim.Player.Position = at = Map.Center(x, y); return sim; }
        throw new InvalidOperationException($"no {tile}");
    }

    [Theory]
    [InlineData(0, Tile.Shock, "cabos.shockPatches", "40")]
    [InlineData(0, Tile.Shock, "cabos.shockSize", "3")]
    [InlineData(1, Tile.Sand, "deserto.sandPatches", "90")]
    [InlineData(1, Tile.Sand, "deserto.sandSize", "4")]
    [InlineData(2, Tile.Cable, "nucleo.cableRuns", "130")]
    [InlineData(2, Tile.Cable, "nucleo.wallMax", "14")]
    public void How_many_and_how_large_come_from_the_file(int map, Tile tile, string path, string more) =>
        Assert.True(Count(With("maps.json", (path, more)), map, tile) > Count(Data, map, tile) * 1.3f);

    [Fact]
    public void Ivy_holds_for_a_while_after_leaving_and_only_takes_hold_again_on_its_tick()
    {
        WorldConfig world = Data.World with { SandSpeed = 0.5f, SandTick = 2, SandSlowSeconds = 1 };
        var mire = new Mire();
        float Second(bool inside) => Enumerable.Range(0, 60).Sum(_ => mire.Pace(inside, world)) / 60;
        Assert.Equal(1, Second(false), 0.001f);
        Assert.Equal(0.5f, Second(true), 0.02f);   // takes hold on the first step
        Assert.Equal(1, Second(true), 0.02f);      // let go until the next tick
        Assert.Equal(0.5f, Second(true), 0.03f);
        mire = default;
        mire.Pace(true, world);
        Assert.Equal(0.5f, Second(false), 0.02f);  // left at once: it still lasts
        Assert.Equal(1, Second(false), 0.02f);
    }

    [Fact]
    public void As_the_files_are_whoever_stays_in_the_ivy_is_slow_all_the_time()
    {
        var mire = new Mire();
        for (int i = 0; i < 600; i++) Assert.Equal(Data.World.SandSpeed, mire.Pace(true, Data.World));
    }

    [Fact]
    public void The_hero_walks_slower_in_the_ivy()
    {
        using Simulation sim = On(Data, 1, Tile.Sand, out Vector2 at);
        float Speed(Vector2 from)
        {
            for (int i = 0; i < 90; i++) { sim.Player.Position = from; PlayerSystem.Walk(sim, sim.Player, new InputSnapshot(Vector2.UnitX, false)); }
            return Vector2.Distance(sim.Player.Position, from);
        }
        float slow = Speed(at);
        Assert.Equal(Data.World.SandSpeed, slow / Speed(sim.Map.Start), 0.01f);
    }

    [Theory]
    [InlineData("1", 5)]
    [InlineData("2.5", 2)]
    public void Live_floor_shocks_once_for_each_tick(string tick, int expected)
    {
        Content content = With("world.json", ("shockTick", tick));
        using Simulation sim = On(content, 0, Tile.Shock, out Vector2 at);
        int shocks = 0;
        for (int i = 0; i < 60 * 4.9f; i++)
        {
            sim.Player.Position = at;
            float before = sim.Player.Hp;
            PlayerSystem.Run(sim, default);
            if (sim.Player.Hp >= before) continue;
            shocks++;
            Assert.InRange(before - sim.Player.Hp, content.Combat.ShockTileDamage * 0.8f, content.Combat.ShockTileDamage);
        }
        Assert.Equal(expected, shocks);
    }

    /// <summary>The share of the cards of a level that are new powers, over many deals.</summary>
    private static float NewPowers(float at)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 9);
        sim.CheatSkipTime(sim.RunLength * at);
        int found = 0;
        for (int i = 0; i < 20000; i++) found += Offers.LevelUp(sim).Cards.Count(c => c.Kind == CardKind.NewPower);
        return found / 60000f;
    }

    [Fact]
    public void New_powers_appear_with_the_same_weight_throughout_the_run()
    {
        float early = NewPowers(0.1f), late = NewPowers(0.6f);
        Assert.InRange(early / late, 0.95f, 1.05f);
        Assert.Equal(early, NewPowers(0.45f), 0.02f);
    }

    [Fact]
    public void A_deal_never_repeats_a_card()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 9);
        for (int i = 0; i < 2000; i++) Assert.Equal(3, Offers.LevelUp(sim).Cards.Select(c => c.Id).Distinct().Count());
    }
}
