using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: from minute 2 the enemies come in styles drawn by the seed of the run.</summary>
public class HordeStyleTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static List<HordeStyle> Styles(ulong seed)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], seed) { Immortal = true };
        var seen = new List<HordeStyle>();
        sim.CheatSkipTime(Data.Balance.StyleFrom - 1);
        float age = 0;
        InputSnapshot[] still = [default];
        for (int i = 0; i < 60 * 300; i++)
        {
            sim.Decision = null;
            sim.StepAll(still);
            if (sim.Waves.Styles is not null && (seen.Count == 0 || sim.Waves.StyleAge < age)) seen.Add(sim.Waves.Style);
            age = sim.Waves.StyleAge;
        }
        return seen;
    }

    [Fact]
    public void The_style_changes_every_so_often_never_repeating_and_follows_the_seed()
    {
        List<HordeStyle> styles = Styles(7);
        Assert.InRange(styles.Count, 5, 11);
        Assert.All(styles.Zip(styles.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(styles, Styles(7));
    }
}
