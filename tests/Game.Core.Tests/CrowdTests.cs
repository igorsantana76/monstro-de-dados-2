using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>How the swarm walks: not in a line, never through walls, and the same on every device.</summary>
public class CrowdTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    /// <summary>The share of the swarm with somebody right in front, on exactly the same line.</summary>
    private static double Queued(Content content, int map)
    {
        double sum = 0;
        int seen = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            using var sim = new Simulation(content, content.Monsters[0], seed, map: map) { Immortal = true };
            for (int i = 0; i < 60 * 80; i++)
            {
                if (sim.Decision is not null) sim.Choose(0);
                // A slow walk around, as somebody playing does.
                sim.Step(new InputSnapshot(new Vector2(MathF.Cos(sim.Time * 0.3f), MathF.Sin(sim.Time * 0.3f)), false, false));
                if (i < 60 * 20 || i % 60 != 0) continue;
                (Vector2 At, Vector2 Way)[] all = Bodies(sim);
                foreach ((Vector2 at, Vector2 way) in all)
                {
                    if (Vector2.Distance(sim.Player.Position, at) < 70) continue;
                    seen++;
// Somebody right in front, less those who would be there by chance: as many as a little to the side.
                    var side = new Vector2(-way.Y, way.X);
                    bool In(float from, float to) => all.Any(o => o.At != at && Vector2.Dot(o.At - at, way) is > 2 and < 22 && Vector2.Dot(o.At - at, side) is var off && off > from && off < to);
                    sum += (In(-2, 2) ? 1 : 0) - ((In(8, 12) ? 0.5 : 0) + (In(-12, -8) ? 0.5 : 0));
                }
            }
        }
        return sum / seen;
    }

    private static (Vector2, Vector2)[] Bodies(Simulation sim)
    {
        var all = new List<(Vector2, Vector2)>();
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            for (int i = 0; i < chunk.Count; i++)
            {
                Vector2 at = chunk.GetSpan<Position>()[i].Value, step = at - chunk.GetSpan<PreviousPosition>()[i].Value;
                if (!chunk.GetSpan<Enemy>()[i].Tight && step != Vector2.Zero) all.Add((at, Vector2.Normalize(step)));
            }
        return [.. all];
    }

    [Fact]
    public void The_swarm_does_not_walk_in_a_line()
    {
        var old = Content.Load(SimulationTests.FindContent());
        typeof(Content).GetProperty(nameof(Content.Combat))!.SetValue(old, old.Combat with { EnemyLane = 0, EnemySeparation = 0, EnemySpace = 0.6f, EnemySight = 0 });
        double was = Queued(old, 0), now = Queued(Data, 0);
        Assert.True(now < was * 0.7, $"{was:0.000} before, {now:0.000} now");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Nobody_gets_stuck_behind_a_wall(int map)
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 11, map: map) { Immortal = true };
        sim.Step(default);
        var rng = new Random(map);
        for (int placed = 0; placed < 80;)
        {
            Vector2 at = sim.Player.Position + new Vector2(rng.Next(-260, 260), rng.Next(-260, 260));
            (int x, int y) = Map.TileOf(at);
            if (Vector2.Distance(at, sim.Player.Position) < 120 || x < 1 || y < 1 || x >= Map.Size - 1 || y >= Map.Size - 1 || sim.Map.Blocked(at, 5) || !sim.Player.Field.Reaches(x, y)) continue;
            Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex("swarm"));
            (e.Hp, e.Speed, e.Nick) = (1e9f, 40, 77);
            Spawning.At(sim, at, e);
            placed++;
        }
        for (int i = 0; i < 60 * 25; i++) { if (sim.Decision is not null) sim.Choose(0); sim.Step(default); }
        int far = 0;
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            for (int i = 0; i < chunk.Count; i++)
                if (chunk.GetSpan<Enemy>()[i].Nick == 77 && Vector2.Distance(chunk.GetSpan<Position>()[i].Value, sim.Player.Position) > 90) far++;
        Assert.True(far == 0, $"{far} never arrived");
    }

    [Fact]
    public void A_wall_in_between_is_not_a_clear_way()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 3);
        for (int y = 2; y < Map.Size - 2; y++)
            for (int x = 2; x < Map.Size - 2; x++)
                if (sim.Map[x, y] == Tile.Cable && sim.Map[x - 1, y] != Tile.Cable && sim.Map[x + 1, y] != Tile.Cable)
                {
                    Assert.False(sim.Map.Clear(Map.Center(x - 1, y), Map.Center(x + 1, y), 3));
                    return;
                }
    }
}
