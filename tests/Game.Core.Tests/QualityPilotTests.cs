using Game.Core.Systems;
using Game.Engine;

namespace Game.Core.Tests;

public sealed class QualityPilotTests
{
    private const float Limit = 0.75f / 60;

    /// <summary>Plays the whole test on a machine whose frames take what <paramref name="work"/> says, by choice and number of the frame. Returns the seconds of work.</summary>
    private static float Run(QualityPilot pilot, int rungs, Func<int, int, float> work)
    {
        pilot.Start(rungs, 60, 0.75f, 1.5f, 4);
        float spent = 0;
        for (int i = 0; pilot.Testing; i++)
        {
            Assert.True(i < 5000, "the test never ends");
            float frame = work(pilot.Rung, i);
            spent += frame;
            pilot.Update(frame);
        }
        return spent;
    }

    [Fact]
    public void ItFindsTheHeaviestChoiceThatHoldsTheRate()
    {
        for (int rungs = 1; rungs <= 9; rungs++)
            for (int best = 0; best < rungs; best++)
            {
                var pilot = new QualityPilot();
                Run(pilot, rungs, (rung, _) => rung <= best ? Limit * 0.95f : Limit * 1.05f);
                Assert.Equal((best, true), (pilot.Found, pilot.Holds));
            }
    }

    [Fact]
    public void AMachineTooSlowForAnythingGetsTheLightestAndIsToldSo()
    {
        var pilot = new QualityPilot();
        float spent = Run(pilot, 8, (rung, _) => 0.04f + rung * 0.05f);
        Assert.Equal((0, false, 25), (pilot.Found, pilot.Holds, pilot.Rate));
        Assert.InRange(spent, 0, 15); // a slow choice is given up early
    }

    [Theory]
    [InlineData(40, 5)] // a stop of the browser now and then says nothing about the graphics
    [InlineData(8, 2)]  // dips all the time are not stable, however good the average is
    public void DipsCountAndNotTheAverage(int every, int found)
    {
        var pilot = new QualityPilot();
        Run(pilot, 6, (rung, i) => rung > 2 && i % every == 0 ? 0.03f : 0.004f);
        Assert.Equal(found, pilot.Found);
    }

    [Fact]
    public void AChoiceThatTiresInTheLongTestGivesWayToALighterOne()
    {
        var pilot = new QualityPilot();
        Run(pilot, 8, (rung, _) => pilot.Confirming && rung > 3 ? Limit * 1.3f : Limit * 0.6f);
        Assert.Equal((3, true), (pilot.Found, pilot.Holds));
    }

    [Fact]
    public void NothingIsTestedUntilAsked()
    {
        var pilot = new QualityPilot();
        for (int i = 0; i < 1000; i++) pilot.Update(0.001f);
        Assert.Equal((false, null), (pilot.Testing, pilot.Found));
        pilot.Start(8, 60, 0.75f, 1.5f, 4);
        for (int i = 0; i < 100; i++) pilot.Update(0.001f);
        Assert.True(pilot.Testing);
        pilot.Cancel();
        Assert.Equal((false, null), (pilot.Testing, pilot.Found));
    }

    /// <summary>The search counts on each choice being at least as heavy as the one before.</summary>
    [Fact]
    public void TheChoicesOnlyGetHeavier()
    {
        Content content = Content.Load(SimulationTests.FindContent());
        (int Level, int Percent)[] rungs = GameApp.Rungs(content.Quality);
        Assert.Equal(0, rungs[0].Level);
        Assert.Equal(content.Quality.Length - 1, rungs[^1].Level);
        foreach (((int Level, int Percent) light, (int Level, int Percent) heavy) in rungs.Zip(rungs.Skip(1)))
            Assert.True(heavy.Level >= light.Level && heavy.Percent >= light.Percent && heavy != light, $"{light} before {heavy}");
        foreach ((QualityDef light, QualityDef heavy) in content.Quality.Zip(content.Quality.Skip(1)))
            Assert.True(heavy.Shadows >= light.Shadows && heavy.Lights >= light.Lights && heavy.Glow >= light.Glow && heavy.Outline >= light.Outline
                && heavy.Smooth >= light.Smooth && heavy.Particles >= light.Particles && heavy.Details >= light.Details, $"{light.Id} is heavier than {heavy.Id}");
    }

    [Fact]
    public void TheSceneStaysFullForEveryMonster()
    {
        Content content = Content.Load(SimulationTests.FindContent());
        foreach (MonsterDef monster in content.Monsters)
        {
            using var scene = new LoadScene(content, monster);
            int effects = 0;
            for (int i = 0; i < 60 * 40; i++) // longer than any test
            {
                scene.Step();
                Assert.Equal(Outcome.Running, scene.Sim.Outcome);
                Assert.Null(scene.Sim.Decision);
                if (i < 240) continue;
                Assert.InRange(scene.Sim.World.CountEntities(in GridSystem.Enemies), content.Graphics.TrialEnemies * 0.9f, content.Graphics.TrialEnemies * 1.5f);
                effects += scene.Sim.Effects.Count;
            }
            Assert.True(effects / (60 * 40 - 240) > 20, $"{monster.Id}: few effects");
        }
    }
}
