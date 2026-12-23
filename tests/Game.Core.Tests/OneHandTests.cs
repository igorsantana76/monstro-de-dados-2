using System.Numerics;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public class OneHandTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    /// <summary>Asked for by Igor: a hero left against a wall gets off it by itself, on every map, whatever the wall.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Nobody_stays_against_a_wall(int map)
    {
        int rolls = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], seed, map: map);
            var help = new OneHand();
            float a = seed;
            Vector2 way = new(MathF.Cos(a), MathF.Sin(a));
            float still = 0;
            for (int i = 0; i < 60 * 60; i++)
            {
                if (sim.Decision is not null) sim.Choose(0);
                sim.Player.Hp = sim.MaxHp;
                bool roll = false;
                if (help.Unstick(sim, sim.Player, way, Simulation.StepSeconds) is { } off) (way, roll) = (off, true);
                rolls += roll ? 1 : 0;
                sim.Step(new InputSnapshot(way, roll));
                still = OneHand.Pressed(sim.Map, sim.Player.Position, way, sim.Balance.PlayerRadius) ? still + Simulation.StepSeconds : 0;
                // The wait, and at worst the rest of a roll's cooldown.
                Assert.True(still < Data.Controls.WallSeconds + Data.Balance.RollCooldown + 0.1f, $"seed {seed}: stuck at {sim.Player.Position} for {still} s");
            }
        }
        Assert.True(rolls > 10);
    }

    [Fact]
    public void It_waits_one_second_and_ignores_a_wall_it_slides_along()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 1);
        PlayerState p = sim.Player;
        Assert.Equal(1, Data.Controls.WallSeconds);
        // The edge of the world: 6 pixels of body against a wall that starts at 16, open to both sides.
        int row = Enumerable.Range(3, Map.Size - 6).First(y => Enumerable.Range(-2, 5).All(d => sim.Map[1, y + d] == Tile.Floor && sim.Map[2, y + d] == Tile.Floor));
        p.Position = p.Previous = new Vector2(22.01f, Map.Center(1, row).Y);
        Assert.False(OneHand.Pressed(sim.Map, p.Position, Vector2.Normalize(new Vector2(-0.5f, 1)), 6));
        Assert.True(OneHand.Pressed(sim.Map, p.Position, -Vector2.UnitX, 6));
        var help = new OneHand();
        for (int i = 0; i < 58; i++) Assert.Null(help.Unstick(sim, p, -Vector2.UnitX, 1 / 60f));
        Vector2? way = null;
        for (int i = 0; i < 4 && way is null; i++) way = help.Unstick(sim, p, -Vector2.UnitX, 1 / 60f);
        // Nothing lies behind the edge, so it rolls along it.
        Assert.True(MathF.Abs(way!.Value.Y) > 0.7f);
    }

    [Fact]
    public void The_special_waits_for_a_reason()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 1);
        PlayerState p = sim.Player;
        void Enemies(int count, float away)
        {
            sim.Grid.Clear();
            for (int i = 0; i < count; i++)
            {
                Enemy e = Spawning.Make(sim, 0);
                Spawning.At(sim, p.Position + new Vector2(away, i), e);
            }
            sim.Commands.Playback(sim.World);
            GridSystem.Run(sim);
        }
        Enemies(1, 20);
        Assert.False(OneHand.NeedsUlt(sim)); // not unlocked yet
        p.UltRank = 1;
        Assert.False(OneHand.NeedsUlt(sim));
        p.Hp = sim.MaxHp * 0.3f;
        Assert.True(OneHand.NeedsUlt(sim));
        p.Hp = sim.MaxHp;
        Enemies(Data.Controls.UltClose - 1, 20);
        Assert.True(OneHand.NeedsUlt(sim));
        p.UltCooldown = 1;
        Assert.False(OneHand.NeedsUlt(sim));
    }

    [Fact]
    public void A_save_with_the_camera_above_keeps_it()
    {
        Assert.Equal(CameraChoice.Automatic, Profile.Parse("""{"version":1,"topView":false}""").Upright.Camera);
        Profile old = Profile.Parse("""{"version":1,"topView":true,"stickSide":2}""");
        Assert.Equal((CameraChoice.Above, 2), (old.Upright.Camera, old.Upright.StickSide));
        Assert.Equal((CameraChoice.Above, 2), (old.Sideways.Camera, old.Sideways.StickSide));
        old.Upright.Camera = CameraChoice.Behind;
        Profile again = Profile.Parse(old.Serialize());
        Assert.Equal((CameraChoice.Behind, CameraChoice.Above), (again.Upright.Camera, again.Sideways.Camera));
        Assert.Equal(ControlsChoice.Automatic, Profile.Parse("""{"version":1,"upright":{"controls":9},"sideways":null}""").Upright.Controls);
    }
}
