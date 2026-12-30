using System.Numerics;
using Arch.Core;
using Game.Core.Systems;

namespace Game.Core.Tests;

/// <summary>Asked for by Igor: something new every minute of a 7:30 run, added to the normal hordes, and a chest from every horde.</summary>
public sealed class WaveTests
{
    private static readonly Content Data = Content.Load(SimulationTests.FindContent());

    public static TheoryData<string> Everyone => [.. Data.Waves.Select(w => w.Id)];

    private static Simulation Start(string map, ulong seed = 3, int difficulty = 0) =>
        new(Data, Data.Monsters[0], seed, map: Array.FindIndex(Data.Maps, m => m.Id == map), difficulty: difficulty) { Immortal = true };

    private static void Step(Simulation sim)
    {
        sim.Player.PendingLevels = sim.Player.Xp = 0;
        sim.Decision = null;
        sim.Player.Powers.Clear();
        sim.Step(new InputSnapshot(default, false, false));
    }

    private static void Each(Simulation sim, Action<Entity, Enemy> act)
    {
        foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            for (int i = 0; i < chunk.Count; i++) act(chunk.Entity(i), chunk.GetSpan<Enemy>()[i]);
    }

    private static int Chests(Simulation sim)
    {
        int found = 0;
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
            for (int i = 0; i < chunk.Count; i++) if (chunk.GetSpan<Pickup>()[i].Kind == PickupKind.Chest) found++;
        return found;
    }

    [Fact]
    public void Every_map_has_its_own_order_of_seven_events_including_the_thousand_horde()
    {
        var orders = new HashSet<string>();
        foreach (MapDef map in Data.Maps)
        {
            WaveDef[] waves = [.. Data.Waves.Where(w => w.Map == map.Id).OrderBy(w => w.At)];
            Assert.Equal([90f, 150, 210, 270, 330, 360, 390], waves.Select(w => w.At));
            WaveDef thousand = waves.Single(w => w.At == 360);
            Assert.Equal(2000, thousand.Count);
            Assert.True(thousand.Random);
            Assert.Empty(thousand.Captains);
            Assert.Empty(thousand.Weak);
            Assert.All(thousand.Horde, id => Assert.Contains(id, map.Enemies));
            orders.Add(string.Join(' ', waves.Select(w => w.Id[(map.Id.Length + 1)..])));
        }
        Assert.Equal(Data.Maps.Length, orders.Count);
        Assert.Equal(450, Data.Balance.RunSeconds);
        // The normal hordes stay, and never at the same time as an event.
        Assert.NotEmpty(Data.Balance.HordeTimes);
        Assert.All(Data.Balance.HordeTimes, at => Assert.DoesNotContain(Data.Waves, w => MathF.Abs(w.At - at) < 25));
    }

    /// <summary>Whatever comes is killed at once: what it leaves is exactly one chest.</summary>
    [Theory]
    [MemberData(nameof(Everyone))]
    public void Every_event_leaves_a_chest(string id)
    {
        WaveDef wave = Data.Waves.First(w => w.Id == id);
        using Simulation sim = Start(wave.Map);
        WaveSystem.Begin(sim, wave);
        for (int i = 0; i < (wave.Seconds + 2) * 60; i++)
        {
            Step(sim);
            Each(sim, (entity, e) => sim.AddHit(entity, 1e9f, false, false));
        }
        Assert.Equal(0, sim.Waves.Left);
        Assert.Equal((wave.Count > 0 ? 1 : 0) + Math.Min(wave.Chests, wave.Captains.Length), Chests(sim));
    }

    [Fact]
    public void Every_normal_horde_brings_a_nano_boss_with_a_chest()
    {
        foreach (float at in Data.Balance.HordeTimes)
        {
            using Simulation sim = Start("cabos");
            sim.CheatSkipTime(at - 0.5f);
            for (int i = 0; i < 90; i++) Step(sim);
            Entity? nano = null;
            Each(sim, (entity, e) => { if (e.Miniboss) nano = entity; });
            Assert.NotNull(nano);
            sim.AddHit(nano.Value, 1e9f, false, false);
            Step(sim);
            Assert.Equal(1, Chests(sim));
        }
    }

    [Fact]
    public void The_two_thousand_horde_gives_no_loot_and_its_chest_gives_one_level()
    {
        WaveDef wave = Data.Waves.First(w => w.Id == "cabos_mil");
        Assert.False(wave.Loot);
        Assert.Equal(1, wave.ChestLevels);
        using Simulation sim = Start("cabos");
        sim.SpawnsPaused = true; // only the horde of the event
        WaveSystem.Begin(sim, wave);
        sim.Commands.Playback(sim.World);
        Entity? bearer = null, plain = null;
        Each(sim, (entity, e) =>
        {
            if (!e.NoLoot) return;
            if (e.Bearer) { bearer = entity; Assert.Equal(1, e.RewardLevels); }
            else plain ??= entity;
        });
        Assert.NotNull(bearer);
        Assert.NotNull(plain);
        float xp = sim.Player.Xp;
        int bits = sim.Player.Bits;
        sim.AddHit(plain.Value, 1e9f, false, false);
        Step(sim);
        Assert.Equal(xp, sim.Player.Xp);
        Assert.Equal(bits, sim.Player.Bits);
        Assert.DoesNotContain(QueryPickups(sim), p => p.Kind is PickupKind.Xp or PickupKind.Bits);
        sim.AddHit(bearer.Value, 1e9f, false, false);
        Step(sim);
        Pickup chest = QueryPickups(sim).Single(p => p.Kind == PickupKind.Chest);
        Assert.Equal(1, chest.RewardLevels);
        Assert.Equal(bits, sim.Player.Bits); // no chest bits taken yet
        Vector2 at = QueryPickupsPositions(sim).First();
        sim.Player.Position = sim.Player.Previous = at;
        Step(sim);
        Assert.Equal(2, sim.Player.TotalLevel);
        Assert.True(sim.Decision is { Chest: true });
    }

    private static List<Pickup> QueryPickups(Simulation sim)
    {
        var list = new List<Pickup>();
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
            for (int i = 0; i < chunk.Count; i++) list.Add(chunk.GetSpan<Pickup>()[i]);
        return list;
    }

    private static List<Vector2> QueryPickupsPositions(Simulation sim)
    {
        var list = new List<Vector2>();
        foreach (ref Chunk chunk in sim.World.Query(in PickupSystem.Pickups))
            for (int i = 0; i < chunk.Count; i++) list.Add(chunk.GetSpan<Position>()[i].Value);
        return list;
    }

    [Fact]
    public void The_two_thousand_horde_comes_whole_in_a_tight_faster_circle()
    {
        foreach (WaveDef wave in Data.Waves.Where(w => w.Count == 2000))
        {
            Assert.Equal("circle", wave.Shape);
            Assert.True(wave.ClumpGap > 0 && wave.ClumpGap < Data.Balance.ClumpGap);
            Assert.True(wave.HordeSpeed > 1.2f);
            Assert.True(wave.HordeHp >= 1.5f);
            using Simulation sim = Start(wave.Map);
            sim.SpawnsPaused = true; // only the horde of the event
            sim.Player.Invulnerable = 1e9f;
            WaveSystem.Begin(sim, wave);
            sim.Commands.Playback(sim.World);
            var points = new List<Vector2>();
            float speed = 0;
            foreach (ref Chunk chunk in sim.World.Query(in GridSystem.Enemies))
            {
                Span<Position> positions = chunk.GetSpan<Position>();
                Span<Enemy> enemies = chunk.GetSpan<Enemy>();
                for (int i = 0; i < chunk.Count; i++)
                {
                    Assert.True(enemies[i].Tight);
                    Assert.True(enemies[i].NoLoot);
                    if (speed == 0) speed = enemies[i].Speed;
                    else Assert.Equal(speed, enemies[i].Speed, 3);
                    points.Add(positions[i].Value);
                }
            }
            Assert.Equal(wave.Count, points.Count);
            // Closed ring around the hero: every sector and every side has a share of the horde.
            Vector2 center = sim.Player.Position;
            int[] sectors = new int[12];
            int left = 0, right = 0, up = 0, down = 0;
            foreach (Vector2 p in points)
            {
                Vector2 d = p - center;
                int sector = (int)MathF.Floor((MathF.Atan2(d.Y, d.X) + MathF.PI) / MathF.Tau * sectors.Length) % sectors.Length;
                sectors[sector]++;
                if (d.X < -60) left++;
                if (d.X > 60) right++;
                if (d.Y < -60) up++;
                if (d.Y > 60) down++;
            }
            Assert.True(sectors.All(count => count > wave.Count / sectors.Length / 2), $"{wave.Id}: sectors {string.Join(',', sectors)}");
            Assert.True(left > 300 && right > 300 && up > 300 && down > 300, $"{wave.Id}: {left}/{right}/{up}/{down}");
            float average = points.Average(p => Vector2.Distance(p, center));
            Assert.InRange(average, 120, 230);
            // Every kind shares the faster pace.
            float basePace = wave.Horde.Average(id => Data.Enemies[Data.EnemyIndex(id)].Speed);
            Assert.True(speed > basePace * 1.3f, $"{wave.Id}: speed {speed} not faster than {basePace * 1.3f}");
        }
    }

    [Fact]
    public void The_super_horde_waits_outside_while_too_many_are_alive()
    {
        foreach (WaveDef wave in Data.Waves.Where(w => w.Count >= 200 && w.Shape is not ("clump" or "circle")))
        {
            using Simulation sim = Start(wave.Map);
            WaveSystem.Begin(sim, wave);
            int most = 0;
            for (int i = 0; i < (wave.Seconds + 5) * 60; i++)
            {
                Step(sim);
                most = Math.Max(most, sim.World.CountEntities(in GridSystem.Enemies));
            }
            // The normal spawning may go on up to the limit of the game; whatever the event brings stops earlier.
            Assert.True(wave.Alive < Data.Balance.EnemyCap);
            Assert.InRange(most, 120, Data.Balance.EnemyCap);
        }
    }

    [Fact]
    public void The_five_mark_the_floor_one_at_a_time_and_all_get_their_turn()
    {
        foreach (WaveDef wave in Data.Waves.Where(w => w.Captains.Length >= 2))
        {
            using Simulation sim = Start(wave.Map);
            sim.SpawnsPaused = true; // only the captains of the event
            sim.Player.Invulnerable = 1e9f; // the hero stays in place, so every captain stays in reach
            WaveSystem.Begin(sim, wave);
            sim.Commands.Playback(sim.World);
            // Close to the hero: this test is about their turns, not walking across the map.
            int total = wave.Captains.Length, placed = 0;
            Each(sim, (entity, e) =>
            {
                if (!e.Miniboss) return;
                Vector2 at = WaveSystem.Place(sim, placed++ * MathF.Tau / Math.Max(1, total), 24);
                sim.World.Get<Position>(entity).Value = at;
                sim.World.Get<PreviousPosition>(entity).Value = at;
            });
            var struck = new Dictionary<Entity, int>();
            Entity last = default;
            for (int i = 0; i < 60 * 60; i++)
            {
                Step(sim);
                Entity[] marking = [.. sim.Areas.Where(a => !a.Struck).Select(a => a.Boss).Distinct()];
                Assert.True(marking.Length <= 1);
                if (marking.Length == 1 && marking[0] != last) struck[marking[0]] = struck.GetValueOrDefault(marking[0]) + 1;
                last = marking.Length == 1 ? marking[0] : default;
                Each(sim, (entity, e) => { if (e.Miniboss) sim.World.Get<Enemy>(entity).Hp = e.MaxHp; }); // nobody falls before its turn
            }
            // The rain falls around the player and has no owner.
            int expected = wave.Captains.Count(id => Data.Bosses.First(b => b.Id == id).Attacks.Any(a => a != "rain"));
            Assert.True(expected == struck.Count, $"{wave.Id}: {struck.Count} of {expected}");
            Assert.True(struck.Values.Min() >= 2, $"{wave.Id}: {string.Join(' ', struck.Values)}"); // and nobody is left out
        }
    }

    [Fact]
    public void The_boss_comes_by_itself_when_the_clock_runs_out_and_stops_the_events()
    {
        using Simulation sim = Start("cabos");
        sim.CheatSkipTime(Data.Balance.RunSeconds - 1);
        for (int i = 0; i < 30; i++) Step(sim);
        Assert.False(sim.BossCalled);
        for (int i = 0; i < 60; i++) Step(sim);
        Assert.True(sim.BossCalled);
        Assert.Equal(0, sim.Waves.Left);
    }

    [Fact]
    public void The_xp_table_is_fixed_for_every_level_up_to_the_cap()
    {
        Balance b = Data.Balance;
        Assert.Equal(b.MaxLevel, b.XpPerLevel.Length);
        Assert.All(b.XpPerLevel, value => Assert.True(value >= 1));
        for (int level = 1; level < b.MaxLevel; level++) Assert.True(LevelSystem.XpFor(b, level) <= LevelSystem.XpFor(b, level + 1));
        Assert.Equal(b.XpPerLevel[0], LevelSystem.XpFor(b, 1));
        Assert.Equal(b.XpPerLevel[^1], LevelSystem.XpFor(b, b.MaxLevel));
        Assert.Equal(b.XpPerLevel[^1], LevelSystem.XpFor(b, b.MaxLevel + 5));
    }

    [Fact]
    public void The_same_seed_brings_the_same_events()
    {
        ulong Sum()
        {
            using Simulation sim = Start("deserto", 11);
            sim.CheatSkipTime(209);
            for (int i = 0; i < 60 * 20; i++) Step(sim);
            Assert.NotNull(sim.Waves.Now);
            return sim.Checksum();
        }
        Assert.Equal(Sum(), Sum());
    }
}
