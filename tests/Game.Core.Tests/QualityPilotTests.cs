using Game.Core.Systems;
using Game.Engine;

namespace Game.Core.Tests;

public sealed class QualityPilotTests
{
    private const float Limit = 0.75f / 60;

    /// <summary>Plays the whole test on a machine whose frames take what <paramref name="work"/> says, by choice and number of the frame. Returns the seconds of work.</summary>
    private static float Run(QualityPilot pilot, int rungs, Func<int, int, float> work)
    {
        pilot.Start([.. Enumerable.Repeat(60f, rungs)], 0.75f, 0.05f, 1.5f, 4);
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

    /// <summary>Asked for by Igor: at least 30 frames per second and not 60, or the picture gets ugly. Whoever can do more must also be fluid with the heavy levels.</summary>
    [Theory]
    [InlineData(5, 0, 0, 25, true)]    // 5 times too slow for medium: the lightest
    [InlineData(2.4f, 0, 0, 50, true)]
    [InlineData(1.05f, 0, 1, 75, true)] // 30 but not 45: medium, and not the lightest for the sake of 60
    [InlineData(0.5f, 0, 2, 75, true)]
    [InlineData(0.1f, 0, 4, 100, true)]
    [InlineData(0.5f, 30, 3, 100, true)] // someone who chose a limit of 30 gets the picture for it
    [InlineData(12, 0, 0, 25, false)]
    public void WeakDevicesKeepThirtyAndStrongOnesAreFluid(float slowness, int limit, int level, int percent, bool holds)
    {
        Content content = Content.Load(SimulationTests.FindContent());
        (int Level, int Percent)[] rungs = GameApp.Rungs(content.Quality);
        float[] rates = GameApp.Rates(content.Quality, rungs, limit);
        Assert.True(rates.Zip(rates.Skip(1)).All(r => r.First <= r.Second));
        // Work of a frame on a device that takes exactly as long as 30 frames per second allow for medium at 75%.
        float[] cost = [0.16f, 0.38f, 0.7f, 0.92f, 1.2f, 1.45f, 1.9f, 2.4f];
        Assert.Equal(cost.Length, rungs.Length);
        var pilot = new QualityPilot();
        pilot.Start(rates, content.Graphics.TrialRoom, content.Graphics.TrialLate, content.Graphics.TrialSeconds, content.Graphics.TrialConfirm);
        while (pilot.Testing) pilot.Update(content.Graphics.TrialRoom / 30 * cost[pilot.Rung] * slowness);
        Assert.Equal(((level, percent), holds), (rungs[pilot.Found!.Value], pilot.Holds));
        Assert.Equal((pilot.Found.Value, holds), (pilot.Tests[^1].Rung, pilot.Tests[^1].Passed));
    }

    /// <summary>Igor's strong phone, 1440x2760: 44 frames per second on average, one in twelve a little late, and it was given the lightest graphics.</summary>
    [Fact]
    public void AFewLateFramesDoNotFailAGoodPhone()
    {
        Graphics g = Content.Load(SimulationTests.FindContent()).Graphics;
        var pilot = new QualityPilot();
        pilot.Start([30, 30, 30], g.TrialRoom, g.TrialLate, g.TrialSeconds, g.TrialConfirm);
        for (int i = 0; pilot.Testing; i++) pilot.Update(i % 12 == 0 ? 0.036f : 0.0222f);
        Assert.Equal((2, true), (pilot.Found, pilot.Holds));
    }

    [Fact]
    public void TheFrameLogTellsTheSlowOnes()
    {
        var log = new FrameLog();
        for (int i = 0; i < 100; i++) log.Add(i < 90 ? 0.016 : 0.05);
        Assert.Equal((100, 16, 50, 10.0), (log.Frames, log.Within(0.5), log.Within(0.95), log.Above(34)));
        Assert.InRange(log.Rate, 51, 52);
        log.Clear();
        Assert.Equal((0, 0.0, 0.0), (log.Frames, log.Rate, log.Above(34)));
    }

    [Fact]
    public void NothingIsTestedUntilAsked()
    {
        var pilot = new QualityPilot();
        for (int i = 0; i < 1000; i++) pilot.Update(0.001f);
        Assert.Equal((false, null), (pilot.Testing, pilot.Found));
        pilot.Start([.. Enumerable.Repeat(60f, 8)], 0.75f, 0.05f, 1.5f, 4);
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
            Assert.True(effects / (60 * 40 - 240) >= 18, $"{monster.Id}: few effects");
        }
    }
}
