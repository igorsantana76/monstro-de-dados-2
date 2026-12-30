using System.Numerics;
using Arch.Core;
using Game.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: bosses that can be dodged. They touch less, and mark the floor before striking a cone or an area.</summary>
public class BossAreaTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());
    private static readonly string[] Marked = ["cone", "slam", "halo", "petals", "square", "plus", "spears", "fan"];
    /// <summary>Time to notice a warning.</summary>
    private const float Reaction = 0.4f;

    public static TheoryData<string> Everyone => [.. Data.Bosses.Select(b => b.Id)];

    /// <summary>The bosses of the maps; the others in the file are the minibosses of the events.</summary>
    private static bool OfMap(BossDef boss) => Data.Maps.Any(m => m.Boss1 == boss.Id || m.Boss2 == boss.Id);

    private static (Simulation Sim, Entity Boss) Fight(string id, float away = 60, ulong seed = 3)
    {
        if (!OfMap(Data.Bosses.First(b => b.Id == id))) return FightCaptain(id, away, seed);
        int map = Array.FindIndex(Data.Maps, m => m.Boss1 == id || m.Boss2 == id), difficulty = Data.Maps[map].Boss1 == id ? 0 : 1;
        var sim = new Simulation(Data, Data.Monsters[0], seed, map: map, difficulty: difficulty) { Immortal = true, SpawnsPaused = true };
        SpawnSystem.CallBoss(sim, sim.Player.Position + new Vector2(0, -away), now: true);
        return (sim, sim.Bosses[0]);
    }

    private static (Simulation Sim, Entity Boss) FightCaptain(string id, float away, ulong seed)
    {
        WaveDef wave = Data.Waves.First(w => w.Captains.Contains(id) || w.CaptainsHard.Contains(id));
        var sim = new Simulation(Data, Data.Monsters[0], seed, map: Array.FindIndex(Data.Maps, m => m.Id == wave.Map)) { Immortal = true, SpawnsPaused = true };
        Spawning.At(sim, sim.Player.Position + new Vector2(0, -away), Spawning.Make(sim, Data.EnemyIndex(id), miniboss: true));
        sim.Commands.Playback(sim.World);
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            for (int i = 0; i < chunk.Count; i++)
                if (chunk.GetSpan<Enemy>()[i].Miniboss) return (sim, chunk.Entity(i));
        throw new InvalidOperationException(id);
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
        foreach (BossDef boss in Data.Bosses.Where(OfMap))
        {
            Assert.True(boss.Attacks.Count(a => Marked.Contains(a) || a is "strikes" or "charge") * 2 > boss.Attacks.Length, boss.Id);
            Assert.True(boss.Attacks.Count(Marked.Contains) >= 2, boss.Id);
            Assert.True(boss.Attacks.Contains("cone"), boss.Id);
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
                // Circles around the player: out of all of them, just as late.
                if (sim.Strikes.Count > 0 && sim.Strikes.All(s => s.Life >= Data.Combat.BossStrikeDelay - 1.5f * Simulation.StepSeconds))
                {
                    rounds++;
                    float far = (Data.Combat.BossStrikeDelay - Reaction) * speed;
                    Assert.Contains(Enumerable.Range(0, 48 * 4), k => !sim.Strikes.Any(s =>
                        Vector2.Distance(s.Position, sim.Player.Position + Way(k * MathF.Tau / 48) * far * (1 - k / 48 / 4f)) < s.Radius));
                }
                Area[] fresh = [.. sim.Areas.Where(a => !a.Struck)];
                if (fresh.Length == 0 || fresh[0].Life < fresh[0].Warning - 1.5f * Simulation.StepSeconds) continue;
                rounds++;
                float walk = (fresh[0].Warning - Reaction - TurnWeightTests.LongestDelay(Data)) * speed;
                // It looks along its blow, the last one of a round being the one it aims.
                Enemy marking = sim.World.Get<Enemy>(boss);
                marking.Yaw = fresh[^1].Yaw;
                Body body = GridSystem.BodyOf(sim, marking, fresh[0].Position);
                float hitbox = Data.BossOf(Data.Enemies[marking.Type])!.Hitbox;
                bool Touched(Vector2 p) => body.Boxed ? body.Gap(p) < Data.Balance.PlayerRadius - 1 : Vector2.Distance(p, fresh[0].Position) < hitbox + Data.Balance.PlayerRadius;
                foreach (Area area in fresh) seen.Add(area.Kind);
                for (float far = 6; far < 130; far += 3)
                    for (int k = 0; k < 72; k++)
                    {
                        Vector2 at = fresh[0].Position + Way(k * MathF.Tau / 72) * far;
                        bool Free(Vector2 p) => !fresh.Any(a => a.Covers(p));
                        if (Touched(at)) continue;
                        bool saved = Free(at);
                        // Whoever is close to a safe spot stops there, instead of walking all the time there is.
                        for (int d = 0; d < 48 * 4 && !saved; d++)
                        {
                            Vector2 to = at + Way(d * MathF.Tau / 48) * walk * (1 - d / 48 / 4f);
                            saved = Free(to) && !Touched(to);
                        }
                        Assert.True(saved, $"{id}: {fresh[0].Kind} at {far}, {k * 5} degrees");
                    }
            }
            Assert.True(rounds >= 6, $"{id}: {rounds}");
            foreach ((string attack, AreaKind kind) in new[] { ("cone", AreaKind.Cone), ("petals", AreaKind.Cone), ("slam", AreaKind.Circle), ("halo", AreaKind.Halo), ("charge", AreaKind.Lane),
                ("square", AreaKind.Square), ("plus", AreaKind.Plus), ("spears", AreaKind.Spear), ("fan", AreaKind.Spear) })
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
            Assert.True(lane.Half >= GridSystem.BodyOf(sim, sim.World.Get<Enemy>(boss), default).Wide + Data.Balance.PlayerRadius - 1);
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

    [Theory]
    [InlineData("root"), InlineData("zero"), InlineData("titan_cabos"), InlineData("young_worm")]
    public void Touching_a_boss_hurts_only_close_to_its_body(string id)
    {
        float touch = new Body(default, 0, Data.Bosses.First(b => b.Id == id).Body, 1, 0).Long + Data.Balance.PlayerRadius - 1;
        foreach ((float far, bool hurts) in ((float, bool)[])[(touch - 2, true), (touch + 2, false)])
        {
            (Simulation sim, Entity boss) = Fight(id, far);
            using (sim)
            {
                ref Enemy e = ref sim.World.Get<Enemy>(boss);
                Vector2 way = sim.Player.Position - sim.World.Get<Position>(boss).Value;
                e.Yaw = MathF.Atan2(way.X, way.Y); // it looks at the player
                sim.Immortal = false;
                float before = sim.Player.Hp;
                Step(sim);
                Assert.Equal(hurts, sim.Player.Hp < before);
            }
        }
    }
}
