using System.Numerics;
using Arch.Core;
using Game.Core.Systems;
using Xunit;

namespace Game.Core.Tests;

/// <summary>Bosses are made of boxes that turn with them; what takes the blows is what hurts to touch.</summary>
public class BossBodyTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    private static Body Of(string id, float yaw = 0, Vector2 at = default, float scale = 1) => new(at, 22, Data.Bosses.First(b => b.Id == id).Body, scale, yaw);

    [Fact]
    public void The_big_ones_have_three_to_five_boxes_and_the_rest_one_circle()
    {
        foreach (BossDef boss in Data.Bosses)
        {
            EnemyDef def = Data.Enemies[Data.EnemyIndex(boss.Id)];
            bool boxed = def.Behavior == "boss" || boss.Id.StartsWith("young_") || boss.Id.StartsWith("titan_");
            if (boxed) Assert.InRange(boss.Boxes.Length, 3, 5);
            else Assert.Empty(boss.Boxes);
        }
    }

    [Fact]
    public void The_marked_blows_around_a_boss_reach_past_its_body()
    {
        Combat c = Data.Combat;
        foreach (BossDef boss in Data.Bosses.Where(b => b.Boxes.Length > 0))
        {
            Body body = Of(boss.Id);
            foreach (string attack in boss.Attacks)
            {
                float reach = boss.Reach * attack switch
                {
                    "cone" => c.BossConeReach, "slam" => c.BossSlamReach, "halo" => c.BossHaloReach, "petals" => c.BossPetalReach, "square" => c.SquareReach,
                    "plus" => c.PlusReach, "spears" or "fan" => c.SpearReach, _ => 1000,
                };
                Assert.True(reach >= body.Extent, $"{boss.Id} {attack}: {reach} against {body.Extent}");
            }
        }
    }

    [Fact]
    public void The_boxes_turn_with_the_body()
    {
        Body ahead = Of("cooler"), aside = Of("cooler", MathF.PI / 2);
        // The wings of Dona Roca go to her sides.
        Assert.Equal(0, ahead.Gap(new Vector2(50, -5)));
        Assert.True(ahead.Gap(new Vector2(0, 50)) > 20);
        Assert.Equal(0, aside.Gap(new Vector2(-5, -50)));
        Assert.True(aside.Gap(new Vector2(50, 0)) > 20);
        Assert.Equal(ahead.Extent * 0.5f, Of("cooler", scale: 0.5f).Extent, 3);
    }

    [Fact]
    public void A_ray_hits_a_wing_and_not_the_air_beside_it()
    {
        Body body = Of("cooler");
        Assert.True(body.Crossed(new Vector2(45, 60), -Vector2.UnitY, 100, 2));
        Assert.False(body.Crossed(new Vector2(45, 60), -Vector2.UnitY, 40, 2)); // too short
        Assert.False(body.Crossed(new Vector2(70, 60), -Vector2.UnitY, 100, 2));
        Assert.False(body.Crossed(new Vector2(45, 60), Vector2.UnitY, 100, 2)); // the other way
    }

    [Fact]
    public void The_grid_finds_a_wing_from_afar_and_each_body_once()
    {
        var grid = new SpatialGrid();
        var middle = new Vector2(500, 500);
        grid.Add(default, Of("cooler", at: middle));
        grid.Add(default, new Body(middle + new Vector2(300, 0), 5));
        Span<int> found = stackalloc int[8];
        Assert.Equal(1, grid.Query(middle + new Vector2(56, -5), 3, found)); // the tip
        Assert.Equal(1, grid.Query(middle, 90, found)); // over all its boxes
        Assert.Equal(0, grid.Query(middle + new Vector2(45, 25), 8, found)); // empty floor in front of the wing
        Assert.Equal(0, grid.Nearest(middle + new Vector2(70, 0), 40, default));
        Assert.Equal(-1, grid.Nearest(middle + new Vector2(100, 0), 40, default));
    }

    /// <summary>A blast over the whole boss touches several of its boxes and still counts once.</summary>
    [Fact]
    public void A_blow_on_two_boxes_hurts_once()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 1) { Immortal = true };
        SpawnSystem.CallBoss(sim, sim.Player.Position + new Vector2(0, -60), now: true);
        sim.Commands.Playback(sim.World);
        GridSystem.Run(sim);
        sim.Player.Powers.Clear();
        sim.Hits.Clear();
        int bodies = sim.Bosses.Count(b => sim.World.IsAlive(b));
        EventSystem.Land(sim, new Zone { Position = sim.Player.Position, Radius = 200, EnemyDamage = 1 });
        Assert.Equal(bodies, sim.Hits.Count(h => sim.Bosses.Contains(h.Target)));
    }
}
