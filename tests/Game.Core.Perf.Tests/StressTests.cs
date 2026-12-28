using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Perf.Tests;

public sealed class StressTests
{
    private static readonly Content Data = Content.Load(FindContent());

    private static string FindContent()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "content"))) directory = directory.Parent!;
        return Path.Combine(directory.FullName, "content");
    }

    [Fact]
    public void TheSafetyCeilingOfEnemiesIsOneThousand()
    {
        Assert.Equal(1000, Data.Balance.EnemyCap);
    }

    [Fact]
    public void TheStressSceneTakesACrowdAndALifeMultiplier()
    {
        using var scene = new LoadScene(Data, Data.Monsters[0], enemies: 350, health: 500);
        Assert.Equal(350, scene.Crowd);
        Assert.Equal(500, scene.Health);
        for (int i = 0; i < 10; i++) scene.Step();
        int alive = scene.Sim.World.CountEntities(in GridSystem.Enemies);
        Assert.InRange(alive, 340, 370);
        float highest = 0;
        foreach (ref Chunk chunk in scene.Sim.World.Query(in GridSystem.Enemies))
        {
            Span<Enemy> enemies = chunk.GetSpan<Enemy>();
            for (int i = 0; i < chunk.Count; i++) highest = MathF.Max(highest, enemies[i].MaxHp);
        }
        Assert.True(highest > 1000, $"no enemy has the multiplied life ({highest})");
        while (scene.Sim.Decision is not null) scene.Sim.Choose(0);
    }

    [Fact]
    public void TheStepProfileOnlyCountsWhenTurnedOn()
    {
        using var scene = new LoadScene(Data, Data.Monsters[0], enemies: 20);
        scene.Sim.ResetStepProfile();
        scene.Step();
        Assert.All(scene.Sim.StepProfileSeconds, v => Assert.Equal(0, v));

        scene.Sim.ProfileSteps = true;
        scene.Sim.ResetStepProfile();
        scene.Step();
        double total = scene.Sim.StepProfileSeconds.Sum();
        Assert.True(total > 0, "no time was counted");
        Assert.True(scene.Sim.StepProfileSeconds[4] > 0, "EnemySystem was not counted");
        scene.Sim.ProfileSteps = false;
        scene.Sim.ResetStepProfile();
        scene.Step();
        Assert.All(scene.Sim.StepProfileSeconds, v => Assert.Equal(0, v));
        while (scene.Sim.Decision is not null) scene.Sim.Choose(0);
    }
}
