using Game.Core.Net;

namespace Game.Core.Tests;

/// <summary>Builds that put themselves together (decision 146) and the pause of everybody (148).</summary>
public sealed class BuildTests
{
    private static readonly Content Data = Content.Load(f => File.ReadAllText(Path.Combine(SimulationTests.FindContent(), f)));

    private static Simulation Run(string build, string weapons = "", ulong seed = 5, int levels = 20, RunRules? rules = null, string monster = "brasito")
    {
        var sim = new Simulation(Data, Data.Monsters.First(m => m.Id == monster), seed, rules, build: build, weapons: weapons) { Immortal = true, SpawnsPaused = true };
        for (int i = 0; i < levels; i++)
        {
            sim.Player.PendingLevels++;
            for (int s = 0; s < 40; s++)
            {
                sim.Step(default);
                Assert.False(sim.Player.Build is not null && sim.Decision is { Source: null, Group: false }, "a build never leaves the run waiting");
            }
        }
        return sim;
    }

    [Theory]
    [InlineData("damage")]
    [InlineData("tank")]
    [InlineData("agility")]
    [InlineData("random")]
    public void ABuildTakesEveryLevelWithoutStoppingTheRun(string build)
    {
        using Simulation sim = Run(build);
        Assert.Equal(0, sim.Player.PendingLevels);
        Assert.Equal(20 * 40, sim.StepCount);
        Assert.NotEmpty(sim.Player.Picks);
        Assert.Equal(0, sim.Player.DecisionSafety); // nothing stopped, so nothing protects
    }

    [Fact]
    public void ByHandTheRunStillWaitsForThePlayer()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5) { Immortal = true, SpawnsPaused = true };
        sim.Player.PendingLevels++;
        for (int s = 0; s < 40; s++) sim.Step(default);
        Assert.NotNull(sim.Decision);
        Assert.Empty(sim.Player.Picks);
    }

    [Fact]
    public void EachBuildEndsStrongerInWhatItIsFor()
    {
        float Of(string build, Func<Stats, float> what)
        {
            float all = 0;
            for (ulong seed = 1; seed <= 6; seed++) { using Simulation sim = Run(build, seed: seed, levels: 25); all += what(sim.Stats); }
            return all;
        }
        float Tough(Stats s) => s["maxHp"] / 100 + s["armor"] / 10 + s["shield"] / 50 + s["regen"] / 5;
        float Quick(Stats s) => s["attackSpeed"] + s["moveSpeed"] + s["evasion"];
        float Strong(Stats s) => s["damage"] + s["crit"] + s["doubleAttack"];
        Assert.True(Of("tank", Tough) > Of("damage", Tough));
        Assert.True(Of("agility", Quick) > Of("tank", Quick));
        Assert.True(Of("damage", Strong) > Of("tank", Strong));
    }

    [Fact]
    public void TheWeaponsAskedForComeFirst()
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            using Simulation sim = Run("damage", "saw,mines", seed, rules: new RunRules(ExtraPowerSlots: 2));
            Assert.Equal(["fire_arc", "mines", "saw"], sim.Player.Powers.Take(3).Select(p => p.Def.Id).Order());
            Assert.Equal(4, sim.Player.Powers.Count); // the last place is of the build
        }
    }

    [Fact]
    public void OnlyWhatFitsIsAskedForAndTheOwnWeaponIsNotAChoice()
    {
        using Simulation sim = Run("tank", "fire_arc,nothing,saw,mines,rain,saw", levels: 25, rules: new RunRules(ExtraPowerSlots: 1));
        Assert.Equal(["saw", "mines", "rain"], sim.Player.Weapons);
        // More were asked for than there are places: all that came are among them.
        Assert.Equal(3, sim.Player.Powers.Count);
        Assert.All(sim.Player.Powers.Skip(1), p => Assert.Contains(p.Def.Id, sim.Player.Weapons));
    }

    /// <summary>With friends six of each are chosen for four places: what comes is always among them.</summary>
    [Fact]
    public void ACustomBuildWithMoreThanFitsFillsItsPlacesOnlyWithWhatWasChosen()
    {
        const string improvements = "repair,drain,potency,precision,clock,crypto";
        string[] six = [.. Data.Powers.Select(p => p.Id).Where(id => id != Data.Monsters[0].Power).Take(6)], more = [.. improvements.Split(',')];
        for (ulong seed = 1; seed <= 4; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed, new RunRules(ExtraPowerSlots: 2, ExtraProtocolSlots: 2), build: Builds.Custom, weapons: string.Join(',', six), improvements: improvements) { Immortal = true, SpawnsPaused = true };
            for (int s = 0; s < 1600; s++)
            {
                if (s % 40 == 0) sim.Player.PendingLevels++;
                sim.Step(default);
            }
            Assert.Equal((4, 4), (sim.Player.Powers.Count, sim.Player.Protocols.Count));
            Assert.All(sim.Player.Powers.Skip(1), p => Assert.Contains(p.Def.Id, six));
            Assert.All(sim.Player.Protocols.Keys, d => Assert.Contains(d.Id, more));
        }
    }

    [Fact]
    public void ACustomBuildLooksForWhatThePersonChose()
    {
        float Speed(string focus)
        {
            float all = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                using var sim = new Simulation(Data, Data.Monsters[0], seed, new RunRules(ExtraPowerSlots: 1, ExtraProtocolSlots: 1), build: Builds.Custom, weapons: "saw,mines", improvements: "repair,drain", focus: focus) { Immortal = true, SpawnsPaused = true };
                for (int s = 0; s < 1200; s++)
                {
                    if (s % 40 == 0) sim.Player.PendingLevels++;
                    sim.Step(default);
                }
                Assert.Equal(0, sim.Player.PendingLevels);
                Assert.Equal(["fire_arc", "mines", "saw"], sim.Player.Powers.Select(p => p.Def.Id).Order());
                Assert.Superset(new HashSet<string> { "repair", "drain" }, sim.Player.Protocols.Keys.Select(d => d.Id).ToHashSet());
                all += sim.Stats["attackSpeed"] - sim.Stats["maxHp"] / 200;
            }
            return all;
        }
        Assert.True(Speed("attackSpeed") > Speed("maxHp"));
    }

    [Fact]
    public void WithFriendsACustomBuildIsOnlyItsWeapons()
    {
        using Simulation sim = Run(Builds.Custom, "saw,mines", levels: 25, monster: "nevi");
        Assert.Contains(sim.Player.Powers, p => p.Def.Id == "saw");
        Assert.Equal(Data.Builds.Builds.First(b => b.Id == "tank").Stats, sim.Player.Build!.Stats);
    }

    [Fact]
    public void ChoosingByHandOfBeforeIsNotACustomBuild()
    {
        Assert.Equal(Builds.Manual, Profile.Parse("""{"version":2,"soloBuild":"custom"}""").SoloBuild);
        Assert.Equal(Builds.Custom, Profile.Parse("""{"version":2,"soloBuild":"custom","myBuilds":[{"name":"A","weapons":"saw"}]}""").SoloBuild);
    }

    [Fact]
    public void TheSameRunIsTheSameEverywhere()
    {
        using Simulation one = Run("random", "saw"), two = Run("random", "saw");
        Assert.Equal(one.Checksum(), two.Checksum());
    }

    [Fact]
    public void AnUnknownBuildIsByHandAndNoneIsTheSuggestedOne()
    {
        Assert.Equal(Builds.Manual, Builds.Resolve(Data, "gone", "nevi"));
        Assert.Equal(Builds.Custom, Builds.Resolve(Data, "custom", "nevi"));
        Assert.Equal("tank", Builds.Resolve(Data, "", "nevi"));
        Assert.All(Data.Monsters, m => Assert.NotEqual(Builds.Manual, Builds.Resolve(Data, "", m.Id)));
    }

    [Fact]
    public void AloneTheyOpenWithTwoDifficultiesOfThatMap()
    {
        var profile = new Profile();
        string map = Data.Maps[1].Id;
        Assert.False(profile.SoloBuildOpen(Data, 1));
        profile.Cleared.Add($"{map}:1");
        Assert.False(profile.SoloBuildOpen(Data, 1));
        profile.Cleared.Add($"{map}:3");
        Assert.True(profile.SoloBuildOpen(Data, 1));
        Assert.False(profile.SoloBuildOpen(Data, 0));
    }
}
