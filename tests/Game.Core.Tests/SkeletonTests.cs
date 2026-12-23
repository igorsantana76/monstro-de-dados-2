using System.Numerics;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

public sealed class SkeletonTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static readonly int Type = Data.EnemyIndex("chaser");

    private static Simulation Late(out List<Enemy> all, int count = 4000)
    {
        var sim = new Simulation(Data, Data.Monsters[0], 1) { Idle = true, Immortal = true };
        while (sim.TotalTime < 340)
        {
            Assert.Equal(Outcome.Running, sim.Outcome); // a run already won stands still, and this would never end
            if (sim.Decision is not null) sim.Choose(0);
            sim.Step(default);
        }
        all = [];
        for (int i = 0; i < count; i++) all.Add(Spawning.Make(sim, Type));
        return sim;
    }

    [Fact]
    public void The_first_enemies_are_skeletons_40_percent_slower_than_the_hounds_were()
    {
        EnemyDef first = Data.Enemies[Type];
        Assert.Equal(Skeletons.Behavior, first.Behavior);
        Assert.Equal(32 * 0.6f, first.Speed, 3);
        Assert.Equal(53 * 0.6f, Data.Enemies[Data.EnemyIndex("swarm")].Speed, 3);
    }

    [Fact]
    public void Fewer_legs_are_slower_and_rarer()
    {
        using Simulation sim = Late(out List<Enemy> all);
        float Speed(Func<Lost, bool> legs) => all.Where(e => legs(e.Frame.Lost & Lost.Legs)).Average(e => e.Speed);
        int Count(Func<Lost, bool> legs) => all.Count(e => legs(e.Frame.Lost & Lost.Legs));
        Func<Lost, bool> two = l => l == Lost.None, one = l => l is Lost.LegL or Lost.LegR, none = l => l == Lost.Legs;
        Assert.True(Speed(two) > Speed(one) && Speed(one) > Speed(none) && Speed(none) > 0);
        Assert.True(Count(two) > 3 * (Count(one) + Count(none)) && Count(one) > 0 && Count(none) > 0);
    }

    [Fact]
    public void Bodies_and_armour_vary_but_nothing_hangs_from_a_missing_part()
    {
        using Simulation sim = Late(out List<Enemy> all);
        foreach (Lost arms in new[] { Lost.None, Lost.ArmL, Lost.ArmR, Lost.Arms }) Assert.Contains(all, e => (e.Frame.Lost & Lost.Arms) == arms);
        Assert.Contains(all, e => (e.Frame.Lost & Lost.Head) != 0);
        Assert.DoesNotContain(all, e => (e.Frame.Lost & (Lost.Legs | Lost.Arms)) == (Lost.Legs | Lost.Arms));
        Assert.DoesNotContain(all, e => (e.Frame.Lost & Lost.Head) != 0 && (e.Frame.Worn & Worn.Helmet) != 0);
        Assert.DoesNotContain(all, e => (e.Frame.Lost & Lost.Legs) == Lost.Legs && (e.Frame.Worn & (Worn.Pants | Worn.Boots)) != 0);
        Assert.All(all, e => Assert.Equal(e.Frame.Worn == Worn.None, e.Frame.Level == 0));
        for (int worn = 0; worn < 16; worn++) Assert.Contains(all, e => (int)e.Frame.Worn == worn);
        for (int i = 1; i <= 3; i++)
        {
            Assert.Contains(all, e => e.Frame.Level == i);
            Assert.Contains(all, e => e.Frame.Size == i);
        }
    }

    [Fact]
    public void More_pieces_and_better_ones_take_more_to_kill()
    {
        float before = 0;
        foreach (Worn worn in new[] { Worn.None, Worn.Boots, Worn.Boots | Worn.Pants, Worn.Boots | Worn.Pants | Worn.Helmet, Worn.Boots | Worn.Pants | Worn.Helmet | Worn.Vest })
        {
            float hp = 0;
            for (byte level = 1; level <= 3; level++)
            {
                float next = Skeletons.Hp(Data.Skeletons, new Frame { Worn = worn, Level = worn == Worn.None ? (byte)0 : level, Size = 2 });
                Assert.True(worn == Worn.None ? next == 1 : next > hp);
                if (level == 1) { Assert.True(next > before); before = next; }
                hp = next;
            }
        }
        Assert.True(Skeletons.Hp(Data.Skeletons, new Frame { Size = 3 }) > Skeletons.Hp(Data.Skeletons, new Frame { Size = 1 }));
    }

    [Fact]
    public void The_run_begins_without_armour()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 8);
        for (int i = 0; i < 500; i++) Assert.Equal(Worn.None, Spawning.Make(sim, Type).Frame.Worn);
    }

    /// <summary>Changing a value in Ajustes must not give everyone alive another body.</summary>
    [Fact]
    public void New_files_keep_the_bodies()
    {
        using var sim = new Simulation(Data, Data.Monsters[0], 8);
        Enemy enemy = Spawning.Make(sim, Type);
        enemy.Frame = new Frame { Lost = Lost.Legs, Worn = Worn.Vest, Level = 2, Size = 3 };
        Arch.Core.Entity entity = sim.World.Create(new Position { Value = Vector2.Zero }, new PreviousPosition(), enemy);
        sim.Reload(Content.Load(SimulationTests.FindContent()));
        Enemy after = sim.World.Get<Enemy>(entity);
        Assert.Equal(enemy.Frame, after.Frame);
        Assert.InRange(after.Speed, 0, Data.Enemies[Type].Speed * Data.Skeletons.CrawlerSpeed * 1.11f);
    }
}
