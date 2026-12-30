using System.Numerics;

namespace Game.Core.Systems;

/// <summary>What the timeline of the map is doing now. A new map starts with a new one.</summary>
public sealed class WaveState
{
    /// <summary>The event that began last; null before the first.</summary>
    public WaveDef? Now;
    /// <summary>Seconds since it began, and enemies of its horde still to come.</summary>
    public float Age;
    public int Left;
    /// <summary>Which side the horde comes from, and the life its captains had together.</summary>
    public float Side, CaptainHp;
    /// <summary>How long the captain that waits the longest for the floor has been ready, in the step before and in this one so far.</summary>
    public float Longest, Waiting;
    /// <summary>The style the common enemies come in now, how long it has been on and how long it lasts.</summary>
    public HordeStyle Style;
    public float StyleAge, StyleSeconds;
    /// <summary>Where the style of the sides comes from, whether the other side joins, and the kind of the style of the mix.</summary>
    public float StyleSide;
    public bool StyleBoth;
    public int StyleKind;
    /// <summary>Draws the styles: seeded by the run and the map, apart from everything the play changes.</summary>
    public Rng? Styles;
}

public enum HordeStyle : byte { Plain, Mix, Sides, Rhythm }

/// <summary>
/// The events that <c>waves.json</c> puts on the clock of each map, up to the boss, which comes by itself when the clock runs out.
/// </summary>
public static class WaveSystem
{
    public static void Run(Simulation sim)
    {
        WaveState state = sim.Waves;
        if (sim.BossCalled || sim.BossDefeated) { state.Left = 0; return; }
        float time = sim.Time - sim.WaitedForBoss;
        foreach (WaveDef wave in sim.Content.Waves)
            if (wave.Map == sim.Area.Id && time >= wave.At && time - Simulation.StepSeconds < wave.At) Begin(sim, wave);
        if (state.Now is { } now)
        {
            state.Age += Simulation.StepSeconds;
            Pour(sim, now);
        }
    }

    /// <summary>Starts an event now, whatever the clock says. What was left of the horde before it does not come any more.</summary>
    public static void Begin(Simulation sim, WaveDef wave)
    {
        WaveState state = sim.Waves;
        (state.Now, state.Age, state.CaptainHp) = (wave, 0, 0);
        state.Left = (int)DetMath.Round(wave.Count * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer));
        state.Side = sim.SpawnRng.Range(0, MathF.Tau);
        sim.Messages.Add("challenge");
        if (wave.Shape == "clump") Clump(sim, wave);
        else if (wave.Shape == "circle") Circle(sim, wave);

        // The harder difficulties bring the second boss of the map, so other captains come before him.
        string[] captains = Captains(sim, wave);
        int all = captains.Length + SpawnSystem.More(sim, captains.Length);
        for (int i = 0; i < all; i++)
        {
            Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex(captains[i % captains.Length]), miniboss: true);
            e.Hp = e.MaxHp = e.MaxHp * wave.CaptainHp;
            e.Poor = i >= wave.Chests;
            e.NoLoot = !wave.Loot;
            state.CaptainHp += e.MaxHp;
            Bring(sim, e, state.Side + i * MathF.Tau / all, sim.Balance.CaptainDistance);
        }
        // Weak copies are part of the crowd: no bar of life, no chest.
        for (int i = 0; i < wave.Weak.Length; i++)
        {
            Enemy e = Spawning.Make(sim, sim.Content.EnemyIndex(wave.Weak[i]));
            e.Hp = e.MaxHp = e.MaxHp * wave.WeakHp;
            e.NoLoot = !wave.Loot;
            e.Damage *= wave.WeakDamage;
            e.Scale = wave.WeakSize;
            e.Radius *= wave.WeakSize;
            Bring(sim, e, state.Side + i * MathF.Tau / wave.Weak.Length, sim.Balance.SpawnMinDistance);
        }
    }

    /// <summary>The captains an event brings at this difficulty.</summary>
    public static string[] Captains(Simulation sim, WaveDef wave) =>
        sim.Foes.Boss2 != 0 && wave.CaptainsHard.Length > 0 ? wave.CaptainsHard : wave.Captains;

    /// <summary>One tight pack that arrives whole and walks together, all at the same pace.</summary>
    private static void Clump(Simulation sim, WaveDef wave)
    {
        WaveState state = sim.Waves;
        int total = state.Left;
        if (total <= 0) return;
        sim.UseAny();
        float gap = wave.ClumpGap > 0 ? wave.ClumpGap : sim.Balance.ClumpGap;
        float radius = gap * DetMath.Sqrt(total - 1);
        // Far enough that the front of the block starts outside the hero, even for a horde of thousands.
        Vector2 center = Place(sim, state.Side, sim.Balance.SpawnMinDistance + radius);
        float pace = CommonPace(sim, wave);
        for (int i = 0; i < total; i++)
        {
            // A sunflower: evenly packed from the middle out, every kind at the same pace.
            float a = i * 2.39996f, far = gap * DetMath.Sqrt(i);
            Vector2 at = center + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * far;
            Enemy e = Soldier(sim, wave, i, bearer: i == 0);
            e.Speed = pace;
            Spawning.At(sim, InsideBlock(sim, center, at, e.Radius * 0.7f), e);
        }
        state.Left = 0;
    }

    /// <summary>The whole horde arrives at once in tight rings all around the hero, closing in from every side.</summary>
    private static void Circle(Simulation sim, WaveDef wave)
    {
        WaveState state = sim.Waves;
        int total = state.Left;
        if (total <= 0) return;
        sim.UseAny();
        float gap = wave.ClumpGap > 0 ? wave.ClumpGap : sim.Balance.ClumpGap;
        float outer = sim.Balance.SpawnMinDistance;
        // How many rings fit around the hero at this spacing.
        var capacities = new List<int>();
        long capacity = 0;
        for (float radius = outer; capacity < total && radius > gap; radius -= gap)
        {
            int fits = Math.Max(1, (int)DetMath.Floor(DetMath.Tau * radius / gap));
            capacities.Add(fits);
            capacity += fits;
        }
        if (capacity <= 0) { capacities.Add(total); capacity = total; }
        int[] perRing = new int[capacities.Count];
        int assigned = 0;
        for (int k = 0; k < capacities.Count; k++)
        {
            perRing[k] = (int)((long)total * capacities[k] / capacity);
            assigned += perRing[k];
        }
        for (int k = 0; assigned < total; k = (k + 1) % perRing.Length, assigned++) perRing[k]++;
        float pace = CommonPace(sim, wave);
        int at = 0;
        for (int k = 0; k < perRing.Length; k++)
        {
            int count = perRing[k];
            if (count <= 0) continue;
            float radius = outer - k * gap;
            float turn = state.Side + k * MathF.PI / count;
            for (int j = 0; j < count; j++, at++)
            {
                float angle = turn + j * MathF.Tau / count;
                Enemy e = Soldier(sim, wave, at, bearer: at == 0);
                e.Speed = pace;
                Spawning.At(sim, CircleSpot(sim, sim.Player.Position, angle, radius, e.Radius * 0.7f), e);
            }
        }
        state.Left = 0;
    }

    private static float CommonPace(Simulation sim, WaveDef wave)
    {
        float pace = 0;
        foreach (string id in wave.Horde) pace += sim.Content.Enemies[sim.Content.EnemyIndex(id)].Speed;
        pace /= MathF.Max(1, wave.Horde.Length);
        return pace * wave.HordeSpeed * sim.Foes.EnemySpeed * (1 + sim.TeamStat("difficulty") * sim.Balance.DifficultySpeed);
    }

    /// <summary>A point of the circle, kept inside the floor: a wall pulls that enemy inward along its ray.</summary>
    private static Vector2 CircleSpot(Simulation sim, Vector2 center, float angle, float radius, float body)
    {
        Vector2 dir = new(DetMath.Cos(angle), DetMath.Sin(angle));
        for (float far = radius; far >= body + 1; far -= 2)
        {
            Vector2 at = center + dir * far;
            if (!sim.Map.Blocked(at, body)) return at;
        }
        return center + dir * (body + 1);
    }

    /// <summary>Pulls a point of the block towards its middle when a wall would be inside the body.</summary>
    private static Vector2 InsideBlock(Simulation sim, Vector2 center, Vector2 at, float radius)
    {
        if (!sim.Map.Blocked(at, radius)) return at;
        for (int step = 1; step <= 8; step++)
        {
            Vector2 inside = DetMath.Lerp(at, center, step / 8f);
            if (!sim.Map.Blocked(inside, radius)) return inside;
        }
        return center;
    }

    /// <summary>The horde comes in little by little, and waits outside while too many are alive.</summary>
    private static void Pour(Simulation sim, WaveDef wave)
    {
        WaveState state = sim.Waves;
        if (state.Left <= 0) return;
        float total = wave.Count * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
        int due = Math.Min(state.Left - (int)(total * (1 - MathF.Min(1, state.Age / wave.Seconds))), Room(sim, wave));
        for (; due > 0 && state.Left > 0; due--)
        {
            Enemy e = Soldier(sim, wave, state.Left, bearer: state.Left == (int)total / 2);
            state.Left--;
            float angle = wave.Shape switch
            {
                "sides" => state.Side + state.Left % 2 * MathF.PI + sim.SpawnRng.Range(-0.5f, 0.5f),
                _ => state.Side + state.Left * 2.39996f,
            };
            sim.UseAny();
            // Whoever jumps out of the ground does it near the player, after its warning.
            if (e.State == EnemySystem.Rising)
            {
                Vector2 at = Place(sim, angle, sim.SpawnRng.Range(sim.Combat.PopupMinDistance, sim.Combat.PopupMaxDistance));
                sim.Effect(EffectKind.Warning, at, at, 7, sim.Combat.PopupWarning);
                Spawning.At(sim, at, e);
            }
            else Bring(sim, e, angle, sim.SpawnRng.Range(sim.Balance.SpawnMinDistance, sim.Balance.SpawnMaxDistance));
        }
    }

    private static int Room(Simulation sim, WaveDef wave) =>
        (int)(Math.Min(wave.Alive, sim.Balance.EnemyCap) * sim.PerPlayer(sim.Content.Coop.EnemyCapPerPlayer)) - sim.World.CountEntities(in GridSystem.Enemies);

    /// <param name="bearer">Every horde has one that carries its chest: an elite, so it shows.</param>
    private static Enemy Soldier(Simulation sim, WaveDef wave, int i, bool bearer)
    {
        int type = sim.Content.EnemyIndex(wave.Random ? wave.Horde[sim.SpawnRng.Range(0, wave.Horde.Length)] : wave.Horde[i % wave.Horde.Length]);
        bool pack = wave.Shape is "clump" or "circle";
        // A pack stays together only if everybody has two legs.
        Enemy e = Spawning.Make(sim, type, elite: bearer, body: pack && sim.Content.Enemies[type].Behavior == Skeletons.Behavior ? new Frame { Size = 2 } : null);
        e.Hp = e.MaxHp = e.MaxHp * wave.HordeHp;
        e.Damage *= wave.HordeDamage;
        e.Speed *= wave.HordeSpeed;
        e.Bearer = bearer;
        e.NoLoot = !wave.Loot;
        if (bearer) e.RewardLevels = wave.ChestLevels;
        e.Tight = pack;
        return e;
    }

    public static void Bring(Simulation sim, Enemy e, float angle, float distance)
    {
        sim.UseAny();
        Spawning.At(sim, Place(sim, angle, distance), e);
    }

    /// <summary>Where somebody can walk from, as close as possible to this direction and distance from the player in use.</summary>
    public static Vector2 Place(Simulation sim, float angle, float distance)
    {
        for (int k = 0; k < 24; k++)
        {
            float a = angle + (k + 1) / 2 * (k % 2 == 0 ? -1 : 1) * MathF.Tau / 24;
            for (float far = distance; far >= distance * 0.7f; far -= 12)
            {
                Vector2 at = sim.Player.Position + new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * far;
                (int x, int y) = Map.TileOf(at);
                if (sim.Map[x, y] != Tile.Cable && sim.Player.Field.Reaches(x, y) && !sim.TeamSpawnBlocked(at)) return Map.Center(x, y); // a big body needs the middle, or it starts inside the wall
            }
        }
        return sim.Player.Position + new Vector2(0, -30);
    }
}
