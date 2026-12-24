using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: bosses that can be dodged. They touch less, and mark the floor before striking a cone or an area.</summary>
public class BossAreaTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static readonly string[] Marked = ["cone", "slam", "halo", "petals"];
    /// <summary>Time to notice a warning.</summary>
    private const float Reaction = 0.4f;

    public static TheoryData<string> Everyone => [.. Data.Bosses.Select(b => b.Id)];

    private static (Simulation Sim, Entity Boss) Fight(string id, float away = 60, ulong seed = 3)
    {
        int map = Array.FindIndex(Data.Maps, m => m.Boss1 == id || m.Boss2 == id), difficulty = Data.Maps[map].Boss1 == id ? 0 : 1;
        var sim = new Simulation(Data, Data.Monsters[0], seed, map: map, difficulty: difficulty) { Immortal = true };
        SpawnSystem.CallBoss(sim, sim.Player.Position + new Vector2(0, -away), now: true);
        return (sim, sim.Bosses[0]);
    }

    private static void Step(Simulation sim, Vector2 move = default)
    {
        sim.Player.PendingLevels = sim.Player.Xp = 0;
        sim.Decision = null;
        sim.Player.Powers.Clear();
        sim.Step(new InputSnapshot(move, false, false));
    }

    [Fact]
    public void Every_boss_uses_cones_or_areas_most_of_the_time()
    {
        foreach (BossDef boss in Data.Bosses)
        {
            Assert.True(boss.Attacks.Count(a => Marked.Contains(a) || a is "strikes" or "charge") * 2 > boss.Attacks.Length, boss.Id);
            Assert.True(boss.Attacks.Count(Marked.Contains) >= 2, boss.Id);
            Assert.True(boss.Attacks.Contains("cone"), boss.Id);
            Assert.True(boss.Hitbox < Data.Enemies[Data.EnemyIndex(boss.Id)].Radius, boss.Id);
        }
    }

    /// <summary>
    /// The real warnings of every boss, calm and angry: from wherever the player is, noticing 0.4 s late, with the whole body to turn and walking on sand, there is a way out
    /// without a roll, so it also works with one hand.
    /// </summary>
    [Theory]
    [MemberData(nameof(Everyone))]
    public void Every_marked_blow_can_be_walked_out_of(string id)
    {
        (Simulation sim, Entity boss) = Fight(id);
        using (sim)
        {
            float speed = Data.Balance.PlayerSpeed * Data.World.SandSpeed;
            var seen = new HashSet<AreaKind>();
            var rounds = 0;
            for (int i = 0; i < 60 * 60; i++)
            {
                if (i == 60 * 30) sim.World.Get<Enemy>(boss).Hp = sim.World.Get<Enemy>(boss).MaxHp * 0.3f;
                Step(sim);
                Area[] fresh = [.. sim.Areas.Where(a => !a.Struck)];
                if (fresh.Length == 0 || fresh[0].Life < fresh[0].Warning - 1.5f * Simulation.StepSeconds) continue;
                rounds++;
                float walk = (fresh[0].Warning - Reaction - TurnWeightTests.LongestDelay(Data)) * speed, touch = Data.BossOf(Data.Enemies[Data.EnemyIndex(id)])!.Hitbox + Data.Balance.PlayerRadius;
                foreach (Area area in fresh) seen.Add(area.Kind);
                for (float far = touch; far < 130; far += 3)
                    for (int k = 0; k < 72; k++)
                    {
                        Vector2 at = fresh[0].Position + Way(k * MathF.Tau / 72) * far;
                        bool Free(Vector2 p) => !fresh.Any(a => a.Covers(p));
                        bool saved = Free(at);
                        for (int d = 0; d < 48 && !saved; d++)
                            saved = Free(at + Way(d * MathF.Tau / 48) * walk) && Vector2.Distance(at + Way(d * MathF.Tau / 48) * walk, fresh[0].Position) > touch;
                        Assert.True(saved, $"{id}: {fresh[0].Kind} at {far}, {k * 5} degrees");
                    }
            }
            Assert.True(rounds >= 6, $"{id}: {rounds}");
            foreach ((string attack, AreaKind kind) in new[] { ("cone", AreaKind.Cone), ("petals", AreaKind.Cone), ("slam", AreaKind.Circle), ("halo", AreaKind.Halo), ("charge", AreaKind.Lane) })
                if (Data.Bosses.First(b => b.Id == id).Attacks.Contains(attack)) Assert.Contains(kind, seen);
        }
    }

    private static Vector2 Way(float angle) => new(MathF.Sin(angle), MathF.Cos(angle));

    [Fact]
    public void A_blow_hurts_who_stays_and_spares_who_left()
    {
        foreach (bool leaves in (bool[])[false, true])
        {
            (Simulation sim, Entity boss) = Fight("root");
            using (sim)
            {
                while (sim.Areas.Count == 0) Step(sim);
                Area cone = sim.Areas[0];
                Assert.Equal(AreaKind.Cone, cone.Kind);
                Assert.True(cone.Covers(sim.Player.Position));
                Vector2 body = sim.World.Get<Position>(boss).Value;
                sim.Immortal = false;
                float before = sim.Player.Hp;
                while (sim.Areas.Any(a => !a.Struck))
                {
                    if (leaves) sim.Player.Position = cone.Position + Way(cone.Yaw + MathF.PI) * 60;
                    foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
                    {
                        Span<Enemy> all = chunk.GetSpan<Enemy>();
                        for (int i = 0; i < chunk.Count; i++) if (all[i].Type != Data.EnemyIndex("root")) all[i].Damage = 0;
                    }
                    Step(sim);
                }
                Assert.True(Vector2.Distance(body, sim.World.Get<Position>(boss).Value) < 4); // it stands still for the warning
                Assert.Equal(leaves, sim.Player.Hp >= before);
            }
        }
    }

    /// <summary>It used to turn after the player until the last instant, with a warning much narrower than what hurt.</summary>
    [Fact]
    public void A_charge_runs_where_its_warning_pointed()
    {
        (Simulation sim, Entity boss) = Fight("worm", 70);
        using (sim)
        {
            while (!sim.Areas.Any(a => a.Kind == AreaKind.Lane)) Step(sim);
            Area lane = sim.Areas[0];
            Assert.True(lane.Half >= Data.Bosses.First(b => b.Id == "worm").Hitbox + Data.Balance.PlayerRadius - 1);
            while (sim.Areas.Count > 0) Step(sim, new Vector2(lane.Yaw is > -1.6f and < 1.6f ? 1 : -1, 0));
            Vector2 from = sim.World.Get<Position>(boss).Value;
            for (int i = 0; i < 20; i++) Step(sim, Vector2.UnitX);
            Vector2 way = Vector2.Normalize(sim.World.Get<Position>(boss).Value - from);
            Assert.True(Vector2.Dot(way, Way(lane.Yaw)) > 0.95f);
        }
    }

    [Fact]
    public void Two_bosses_never_mark_the_floor_together()
    {
        for (int map = 0; map < 3; map++)
        {
            using var sim = new Simulation(Data, Data.Monsters[0], 5, map: map, difficulty: 2) { Immortal = true };
            SpawnSystem.CallBoss(sim, sim.Player.Position + new Vector2(0, -60), now: true);
            var struck = new HashSet<Entity>();
            for (int i = 0; i < 60 * 60; i++)
            {
                Step(sim);
                Entity[] marking = [.. sim.Areas.Where(a => !a.Struck).Select(a => a.Boss).Distinct()];
                Assert.True(marking.Length <= 1);
                struck.UnionWith(marking);
            }
            Assert.Equal(2, struck.Count); // and both get their turn
        }
    }

    [Fact]
    public void A_fallen_boss_takes_its_warnings_along()
    {
        (Simulation sim, Entity boss) = Fight("root");
        using (sim)
        {
            while (sim.Areas.Count == 0) Step(sim);
            sim.AddHit(boss, 1e9f, false, false);
            Step(sim);
            Step(sim);
            Assert.Empty(sim.Areas);
        }
    }

    [Fact]
    public void Touching_a_boss_hurts_only_close_to_its_body()
    {
        float touch = Data.Bosses.First(b => b.Id == "root").Hitbox + Data.Balance.PlayerRadius - 1;
        foreach ((float far, bool hurts) in ((float, bool)[])[(touch - 2, true), (touch + 2, false)])
        {
            (Simulation sim, Entity _) = Fight("root", far);
            using (sim)
            {
                sim.Immortal = false;
                float before = sim.Player.Hp;
                Step(sim);
                Assert.Equal(hurts, sim.Player.Hp < before);
            }
        }
    }
}
