using System.Diagnostics;
using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Perf.Tests;

/// <summary>
/// Opt-in checks for the hot paths. This project is not part of Game.slnx nor tools/test.sh;
/// run it explicitly with: dotnet test tests/Game.Core.Perf.Tests -c Release
/// </summary>
[Trait("Category", "Performance")]
public sealed class PerformanceTests
{
    private static readonly Content Data = Content.Load(FindContent());

    private static string FindContent()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "content"))) directory = directory.Parent!;
        return Path.Combine(directory.FullName, "content");
    }

    [Fact]
    public void TheSpatialGridReturnsTheSameItemsAndOrderAsTheOriginalWalk()
    {
        const float Cell = 32;
        int side = (int)(Map.Pixels / Cell) + 1;
        var bodies = new List<(Entity Entity, Body Body)>();
        var random = new Random(12345);
        for (int i = 0; i < 2500; i++)
        {
            Vector2 at = new(random.NextSingle() * Map.Pixels, random.NextSingle() * Map.Pixels);
            float radius = 2 + random.NextSingle() * 8;
            Body body = i % 97 == 0
                ? new Body(at, radius, [new Box([0, 0, 24, 40, i % 90]), new Box([12, 8, 10, 18, 25])], 0.7f + random.NextSingle() * 0.7f, random.NextSingle() * 360)
                : new Body(at, radius);
            bodies.Add((default, body));
        }
        var grid = new SpatialGrid();
        foreach (var (entity, body) in bodies) grid.Add(entity, body);
        grid.FinishBuild();

        var byCell = new List<int>[side * side];
        for (int i = 0; i < byCell.Length; i++) byCell[i] = [];
        float widest = 0;
        for (int i = 0; i < bodies.Count; i++)
        {
            Body b = bodies[i].Body;
            widest = MathF.Max(widest, b.Boxed ? b.Extent : b.Radius);
            int cell = Math.Clamp((int)(b.Position.Y / Cell), 0, side - 1) * side + Math.Clamp((int)(b.Position.X / Cell), 0, side - 1);
            byCell[cell].Add(i);
        }
        int Reference(Vector2 center, float radius, Span<int> into)
        {
            int found = 0;
            float reach = radius + widest;
            int x0 = Math.Clamp((int)((center.X - reach) / Cell), 0, side - 1), x1 = Math.Clamp((int)((center.X + reach) / Cell), 0, side - 1);
            int y0 = Math.Clamp((int)((center.Y - reach) / Cell), 0, side - 1), y1 = Math.Clamp((int)((center.Y + reach) / Cell), 0, side - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    List<int> list = byCell[y * side + x];
                    for (int k = list.Count - 1; k >= 0; k--)
                    {
                        int i = list[k];
                        if (!bodies[i].Body.Touches(center, radius)) continue;
                        if (found == into.Length) return found;
                        into[found++] = i;
                    }
                }
            return found;
        }

        var expected = new int[96];
        var actual = new int[96];
        for (int q = 0; q < 400; q++)
        {
            Vector2 center = q % 3 == 0 && q < bodies.Count ? bodies[q].Body.Position : new Vector2(random.NextSingle() * Map.Pixels, random.NextSingle() * Map.Pixels);
            float radius = q % 5 == 0 ? 20 + random.NextSingle() * 80 : random.NextSingle() * 20;
            foreach (int size in new[] { 0, 1, 8, 96 })
            {
                int e = Reference(center, radius, expected.AsSpan(0, size));
                int a = grid.Query(center, radius, actual.AsSpan(0, size));
                Assert.Equal(e, a);
                Assert.Equal(expected.AsSpan(0, e).ToArray(), actual.AsSpan(0, a).ToArray());
            }
        }
    }

    [Fact]
    public void TheDenseCrowdKeepsTheSameRulesChecksum()
    {
        using var scene = new LoadScene(Data, Data.Monsters[0], enemies: 1000, health: 1000);
        for (int i = 0; i < 300; i++) scene.Step();
        Assert.Equal(2187346351u, scene.Sim.Checksum());
    }

    [Fact]
    public void TenThousandEnemiesStayInsideACpuBudget()
    {
        using var scene = new LoadScene(Data, Data.Monsters[0], enemies: 10000, health: 1000);
        for (int i = 0; i < 10; i++) scene.Step(); // fill and warm up
        scene.Sim.ProfileSteps = true;
        scene.Sim.ResetStepProfile();
        var watch = Stopwatch.StartNew();
        const int steps = 60;
        for (int i = 0; i < steps; i++) scene.Step();
        watch.Stop();
        double each = watch.Elapsed.TotalMilliseconds / steps;
        Assert.True(each < 20, $"60 steps with 10.000 enemies took {each:0.00} ms each");
        Assert.True(scene.Sim.StepProfileSeconds[4] / steps * 1000 < 18, "EnemySystem took too long");
    }
}
