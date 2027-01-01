using Game.Core.Systems;
using Game.Engine;

namespace Game.Core.Tests;

public sealed class QualityPilotTests
{
    private const float Limit = 0.75f / 60;

    /// <summary>Plays the whole test on a machine whose frames take what <paramref name="work"/> says, by choice and number of the frame. Returns the seconds of work.</summary>
    private static float Run(QualityPilot pilot, int[] sizes, Func<int, int, float> work)
    {
        pilot.Start(sizes, 60, 0.75f, 0.05f, 1.5f, 4);
        float spent = 0;
        for (int i = 0; pilot.Testing; i++)
        {
            Assert.True(i < 9000, "the test never ends");
            float frame = work(pilot.Rung, i);
            spent += frame;
            pilot.Update(frame);
        }
        return spent;
    }

    private static int[] Sizes(int sizes, int levels) => [.. Enumerable.Range(0, sizes * levels).Select(i => 100 - i / levels)];

    [Fact]
    public void ItFindsTheFirstChoiceThatHoldsTheRate()
    {
        for (int sizes = 1; sizes <= 4; sizes++)
            for (int levels = 1; levels <= 4; levels++)
                for (int best = 0; best < sizes * levels; best++)
                {
                    var pilot = new QualityPilot();
                    // From the first that holds on, all lighter ones of its size do; other sizes only once theirs come.
                    Run(pilot, Sizes(sizes, levels), (rung, _) => rung >= best ? Limit * 0.95f : Limit * 1.05f);
                    Assert.Equal((best, true), (pilot.Found, pilot.Holds));
                }
    }

    [Fact]
    public void AMachineTooSlowForAnythingGetsTheLightestAndIsToldSo()
    {
        var pilot = new QualityPilot();
        float spent = Run(pilot, Sizes(3, 5), (rung, _) => 0.04f + (14 - rung) * 0.05f);
        Assert.Equal((14, false, 25), (pilot.Found, pilot.Holds, pilot.Rate));
        Assert.Equal(3, pilot.Tests.Count); // only the lightest of each size: the others are certainly heavier
        Assert.InRange(spent, 0, 15);
    }

    [Theory]
    [InlineData(40, 0)] // a stop of the browser now and then says nothing about the graphics
    [InlineData(8, 3)]  // dips all the time are not stable, however good the average is
    public void DipsCountAndNotTheAverage(int every, int found)
    {
        var pilot = new QualityPilot();
        Run(pilot, Sizes(2, 3), (rung, i) => rung < 3 && i % every == 0 ? 0.03f : 0.004f);
        Assert.Equal(found, pilot.Found);
    }

    [Fact]
    public void AChoiceThatTiresInTheLongTestGivesWayToALighterOne()
    {
        var pilot = new QualityPilot();
        Run(pilot, Sizes(2, 4), (rung, _) => pilot.Confirming && rung < 5 ? Limit * 1.3f : Limit * 0.6f);
        Assert.Equal((5, true), (pilot.Found, pilot.Holds));
    }

    [Fact]
    public void WhenTimeIsUpTheBestSoFarStays()
    {
        var pilot = new QualityPilot();
        pilot.Start(Sizes(3, 5), 60, 0.75f, 0.05f, 1.5f, 4);
        pilot.GiveUp();
        Assert.Equal((14, false), (pilot.Found, pilot.Holds));
        pilot.Start(Sizes(3, 5), 60, 0.75f, 0.05f, 1.5f, 4);
        while (pilot.Tests.Count < 2) pilot.Update(pilot.Rung == 4 ? Limit * 0.5f : Limit * 1.2f);
        pilot.GiveUp();
        Assert.Equal((4, true), (pilot.Found, pilot.Holds));
    }

    /// <summary>Asked for by Igor: the size weighs more than the level. By itself a phone gets from 33% to 67% and at most Ultra, and a computer up to 200% and the best.</summary>
    [Fact]
    public void ThePhoneStopsAt67AndTheComputerGoesTo200()
    {
        Content content = Content.Load(SimulationTests.FindContent());
        Graphics g = content.Graphics;
        (int Level, int Percent)[] phone = GameApp.Rungs(content.Quality, g, touch: true), desk = GameApp.Rungs(content.Quality, g, touch: false);
        Assert.Equal([67, 50, 33], phone.Select(r => r.Percent).Distinct());
        Assert.Equal([200, 150, 100, 80, 67, 50], desk.Select(r => r.Percent).Distinct());
        Assert.Equal((12, 30), (phone.Length, desk.Length));
        Assert.Equal([3, 2, 1, 0], phone.Take(4).Select(r => r.Level));
        Assert.Equal((0, 33), phone[^1]);
        Assert.Equal([1, 1, 2, 3, 4], content.Quality.Select(q => q.Sight)); // asked for by Igor
        Assert.Equal(30, g.TrialFps);
    }

    /// <summary>Igor's strong phone, 1440x2760: 44 frames per second on average, one in twelve a little late, and it was given the lightest graphics.</summary>
    [Fact]
    public void AFewLateFramesDoNotFailAGoodPhone()
    {
        Graphics g = Content.Load(SimulationTests.FindContent()).Graphics;
        var pilot = new QualityPilot();
        pilot.Start([3, 2, 1], 30, g.TrialRoom, g.TrialLate, g.TrialSeconds, g.TrialConfirm);
        for (int i = 0; pilot.Testing; i++) pilot.Update(i % 12 == 0 ? 0.036f : 0.0222f);
        Assert.Equal((0, true), (pilot.Found, pilot.Holds));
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
        pilot.Start(Sizes(2, 4), 60, 0.75f, 0.05f, 1.5f, 4);
        for (int i = 0; i < 100; i++) pilot.Update(0.001f);
        Assert.True(pilot.Testing);
        pilot.Cancel();
        Assert.Equal((false, null), (pilot.Testing, pilot.Found));
    }

    /// <summary>The search counts on each level being at least as heavy as the one before.</summary>
    [Fact]
    public void TheLevelsOnlyGetHeavier()
    {
        Content content = Content.Load(SimulationTests.FindContent());
        Assert.Equal([512, 512, 1024, 2048, 4096], content.Quality.Select(q => q.Shadows)); // never off (asked for by Igor)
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
