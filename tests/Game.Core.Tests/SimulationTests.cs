using System.Numerics;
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
            if (sim.Decision is not null) sim.Choose(0);
            sim.Step(default);
        }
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
            var map = new Map(seed, Content.Load(SimulationTests.FindContent()).World);
            var field = new FlowField();
            field.Build(map, map.Start);
            Assert.Single(map.Structures, s => s.Kind == StructureKind.Portal);
            Assert.True(map.Structures.Count(s => s.Kind == StructureKind.Upload) >= 5, $"seed {seed}");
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
        sim.Step(new InputSnapshot(Vector2.One));
        float moved = Vector2.Distance(sim.Player.Position, sim.Player.Previous);
        Assert.Equal(Data.Balance.PlayerSpeed * Simulation.StepSeconds, moved, 0.01f);
    }

    [Fact]
    public void Xp_curve_grows()
    {
        Assert.True(LevelSystem.XpFor(Data.Balance, 2) > LevelSystem.XpFor(Data.Balance, 1));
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
    public void A_missing_or_damaged_save_starts_fresh(string? json) => Assert.Equal(0, Profile.Parse(json).Chips);

    [Fact]
    public void Profile_and_run_survive_a_round_trip()
    {
        var profile = new Profile { Chips = 500, Unlocked = 3 };
        Assert.True(profile.Buy(Data.Shop.First(s => s.Id == "slot_power")));
        using var sim = new Simulation(Data, Data.Monsters[1], 5, profile.Rules(Data, 3));
        sim.Player.Bits = 77;
        sim.LoadSector(1);
        profile.Run = sim.Save();
        Profile again = Profile.Parse(profile.Serialize());
        Assert.Equal(380, again.Chips);
        using Simulation? loaded = Simulation.Load(Data, again.Run!, again.Rules(Data, 3));
        Assert.NotNull(loaded);
        Assert.Equal((1, 77, 3), (loaded.Sector, loaded.Player.Bits, loaded.AccessLevel));
        Assert.Equal(sim.Map.Structures.Select(s => s.Position), loaded.Map.Structures.Select(s => s.Position));
    }

    [Fact]
    public void Three_sectors_can_be_crossed()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5, new RunRules(3));
        for (int sector = 0; sector < 3; sector++)
        {
            Assert.Equal(sector, sim.Sector);
            sim.BossDefeated = true;
            sim.Decision = null;
            sim.Player.Hp = 1000;
            sim.Step(default);
            while (sim.Decision is { LevelUp: true }) { sim.Choose(0); sim.Step(default); }
            Assert.NotNull(sim.Decision);
            sim.Choose(0);
        }
        Assert.Equal(Outcome.Won, sim.Outcome);
    }
}
