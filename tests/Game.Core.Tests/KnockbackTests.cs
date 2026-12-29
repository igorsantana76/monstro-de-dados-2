using System.Numerics;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: a blow throws the hero back, and whoever gave it slows down for a moment.</summary>
public class KnockbackTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    [Fact]
    public void Whoever_hits_all_but_stops_and_picks_the_pace_up_again()
    {
        Combat c = Data.Combat;
        float whole = c.HitSlowSeconds + c.HitRecoverSeconds;
        Assert.Equal(0.05f, EnemySystem.HitPace(c, whole, false), 3);
        Assert.Equal(0.525f, EnemySystem.HitPace(c, whole, true), 3);
        Assert.InRange(EnemySystem.HitPace(c, c.HitRecoverSeconds / 2, false), 0.5f, 0.55f);
        Assert.Equal(1, EnemySystem.HitPace(c, 0, false));
    }

    [Fact]
    public void Knockback_grows_with_enemy_speed_up_to_its_ceiling()
    {
        Combat c = Data.Combat;
        Assert.Equal(c.KnockbackPixels, EnemySystem.KnockbackDistance(c, c.KnockbackSpeedFrom * 0.5f));
        Assert.Equal(c.KnockbackPixels, EnemySystem.KnockbackDistance(c, c.KnockbackSpeedFrom));
        Assert.Equal(c.KnockbackPixels * 2, EnemySystem.KnockbackDistance(c, c.KnockbackSpeedFrom * 2), 2);
        Assert.Equal(c.KnockbackMaxPixels, EnemySystem.KnockbackDistance(c, c.KnockbackSpeedFrom * 100));
    }

    [Fact]
    public void A_blow_throws_the_hero_away_from_the_enemy()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5);
        Vector2 start = sim.Map.Start;
        Enemy tank = Spawning.Make(sim, Data.EnemyIndex("tank"));
        Spawning.At(sim, start - new Vector2(8, 0), tank);
        InputSnapshot[] still = [default];
        float hp = sim.Player.Hp;
        for (int i = 0; i < 30; i++) sim.StepAll(still);
        Assert.True(sim.Player.Hp < hp);
        Assert.InRange(sim.Player.Position.X - start.X, Data.Combat.KnockbackPixels - 1, Data.Combat.KnockbackPixels + 1);
    }

    [Fact]
    public void Immortal_keeps_the_hero_life_from_falling_but_the_blow_still_throws()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5) { Immortal = true };
        Vector2 start = sim.Map.Start;
        Spawning.At(sim, start - new Vector2(8, 0), Spawning.Make(sim, Data.EnemyIndex("tank")));
        InputSnapshot[] still = [default];
        float hp = sim.Player.Hp;
        for (int i = 0; i < 30; i++) sim.StepAll(still);
        Assert.Equal(hp, sim.Player.Hp);
        Assert.InRange(sim.Player.Position.X - start.X, Data.Combat.KnockbackPixels - 1, Data.Combat.KnockbackPixels + 1);
    }

    [Fact]
    public void A_wall_stops_the_throw()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 5);
        sim.Player.Position = sim.Player.Previous = new Vector2(Map.TileSize + Data.Balance.PlayerRadius + 1, sim.Map.Start.Y);
        (sim.Player.Knock, sim.Player.KnockLeft) = (new Vector2(-100, 0), 0.18f);
        InputSnapshot[] still = [default];
        for (int i = 0; i < 20; i++) sim.StepAll(still);
        Assert.False(sim.Map.Blocked(sim.Player.Position, Data.Balance.PlayerRadius));
    }
}
