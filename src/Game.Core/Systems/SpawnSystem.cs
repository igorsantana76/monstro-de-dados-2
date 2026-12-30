using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>The common enemies of a map, more by the minute. Its events are in <see cref="WaveSystem"/>.</summary>
public static class SpawnSystem
{
    public static void Run(Simulation sim)
    {
        Balance balance = sim.Balance;
        // Nobody new appears while a boss is on its way, and nothing of the timeline is lost.
        if (sim.SpawnsPaused || EntranceSystem.Waiting(sim)) return;
        if (sim.Victorious || sim.Surviving) return; // what follows is up to SurvivalSystem
        WaveSystem.Run(sim);
        if (EntranceSystem.Waiting(sim)) return;
        float time = sim.Time - sim.WaitedForBoss, dt = Simulation.StepSeconds;
        float progress = MathF.Min(1, time / sim.RunLength);

        bool horde = false;
        foreach (float at in balance.HordeTimes)
        {
            if (time >= at && time - dt < at && !sim.BossCalled)
            {
                // Each horde has a nano boss in it, and with it a chest.
                int more = More(sim, 1), group = 1 + more;
                SpawnNear(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true, group: group);
                for (int extra = 0; extra < more; extra++) SpawnNear(sim, sim.Content.EnemyIndex(sim.Area.Miniboss), miniboss: true, poor: true, group: group);
                sim.Messages.Add("challenge");
            }
            horde |= time >= at && time < at + balance.HordeSeconds;
        }

        float rate = balance.SpawnStart + (balance.SpawnEnd - balance.SpawnStart) * progress;
        rate *= sim.Foes.SpawnRate * sim.PerPlayer(sim.Content.Coop.SpawnPerPlayer);
        if (horde) rate *= balance.HordeMultiplier;
        if (sim.Formatting) rate *= balance.FormationSpawnMultiplier;
        if (sim.BossCalled) rate *= balance.BossSpawnMultiplier;
        WaveState state = sim.Waves;
        Style(sim, time);
        // A burst and then a breather of the same length: as many in all.
        if (state.Style == HordeStyle.Rhythm) rate *= 1 + ((int)(state.StyleAge / balance.RhythmSeconds) % 2 == 0 ? balance.RhythmSwing : -balance.RhythmSwing);

        if (sim.SpawnRng.NextFloat() >= rate * dt || sim.World.CountEntities(in GridSystem.Enemies) >= balance.EnemyCap * sim.PerPlayer(sim.Content.Coop.EnemyCapPerPlayer)) return;
        int Weight(int i)
        {
            EnemyDef def = sim.Content.Enemies[i];
            if (time < def.From) return 0;
            return state.Style == HordeStyle.Mix && i == state.StyleKind ? (int)(def.Weight * balance.MixWeight) : def.Weight;
        }
        int total = 0;
        foreach (string id in sim.Area.Enemies) total += Weight(sim.Content.EnemyIndex(id));
        if (total <= 0) return;
        int roll = sim.SpawnRng.Range(0, total);
        foreach (string id in sim.Area.Enemies)
        {
            int i = sim.Content.EnemyIndex(id);
            if ((roll -= Weight(i)) >= 0) continue;
            float? from = null;
            if (state.Style == HordeStyle.Sides && sim.SpawnRng.NextFloat() < balance.SideShare)
                from = state.StyleSide + (state.StyleBoth && sim.SpawnRng.NextFloat() < 0.5f ? MathF.PI : 0) + sim.SpawnRng.Range(-balance.SideArc, balance.SideArc) * MathF.PI / 180;
            SpawnNear(sim, i, elite: time > balance.EliteFromSeconds && sim.SpawnRng.NextFloat() < balance.EliteChance, from: from);
            return;
        }
    }

    /// <summary>From some minutes on, the way the enemies come changes every so often, never twice the same in a row (asked for by Igor).</summary>
    private static void Style(Simulation sim, float time)
    {
        Balance balance = sim.Balance;
        WaveState state = sim.Waves;
        if (balance.StyleFrom <= 0 || time < balance.StyleFrom || sim.BossCalled) { state.Style = HordeStyle.Plain; return; }
        state.StyleAge += Simulation.StepSeconds;
        if (state.Styles is not null && state.StyleAge < state.StyleSeconds) return;
        Rng rng = state.Styles ?? new Rng(sim.Seed * 0x9E3779B97F4A7C15UL + (ulong)sim.MapIndex + 1);
        int next = rng.Range(0, state.Styles is null ? 4 : 3);
        if (state.Styles is not null && next >= (int)state.Style) next++;
        state.Style = (HordeStyle)next;
        (state.StyleAge, state.StyleSeconds) = (0, rng.Range(balance.StyleMinSeconds, balance.StyleMaxSeconds));
        state.StyleSide = rng.Range(0, MathF.Tau);
        state.StyleBoth = rng.NextFloat() < 0.5f;
        int[] kinds = [.. sim.Area.Enemies.Select(sim.Content.EnemyIndex).Where(i => sim.Content.Enemies[i].Weight > 0 && time >= sim.Content.Enemies[i].From)];
        state.StyleKind = kinds.Length > 0 ? kinds[rng.Range(0, kinds.Length)] : -1;
        state.Styles = rng;
    }

    /// <summary>How many minibosses come besides these, for the arenas won. The part that is not whole is left to chance.</summary>
    public static int More(Simulation sim, int count)
    {
        float more = count * sim.Quarantined * sim.World_.QuarantineMinibosses;
        int whole = (int)more;
        return more > whole && sim.SpawnRng.NextFloat() < more - whole ? whole + 1 : whole;
    }

    /// <summary>
    /// A miniboss of the survival rises out of the floor in sight of the hero, spread around where the hero faces,
    /// with a warning on the ground for as long as the rise takes (the rules are in <see cref="SurvivalSystem"/>).
    /// </summary>
    public static void SpawnEmerging(Simulation sim, int type, int index, int count)
    {
        Survival rules = sim.Content.Survival;
        sim.UseAny();
        Vector2 facing = sim.Player.Facing;
        float front = facing == Vector2.Zero ? 0 : DetMath.Atan2(facing.Y, facing.X);
        float side = rules.MinibossRiseAngle * MathF.PI / 180;
        float spread = (index - (count - 1) / 2f) * rules.MinibossRiseSpread * MathF.PI / 180;
        Vector2 at = WaveSystem.Place(sim, front + side + spread, rules.MinibossRiseDistance);
        Enemy e = Spawning.Make(sim, type, miniboss: true, group: count);
        e.State = EnemySystem.Rising;
        Spawning.At(sim, at, e);
        if (rules.MinibossRiseSeconds > 0) sim.Effect(EffectKind.Warning, at, at, MathF.Max(10, e.Radius * 1.4f), rules.MinibossRiseSeconds);
    }

    /// <summary>Just outside the screen; pop-ups instead appear close by, after a warning.</summary>
    public static void SpawnNear(Simulation sim, int type, bool elite = false, bool miniboss = false, float? from = null, bool poor = false, int group = 1)
    {
        sim.UseAny();
        bool popup = sim.Content.Enemies[type].Behavior == "popup";
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = from is { } side && attempt < 8 ? side + sim.SpawnRng.Range(-0.2f, 0.2f) : sim.SpawnRng.Range(0, MathF.Tau);
            float distance = popup ? sim.SpawnRng.Range(sim.Combat.PopupMinDistance, sim.Combat.PopupMaxDistance)
                : sim.SpawnRng.Range(sim.Balance.SpawnMinDistance, sim.Balance.SpawnMaxDistance);
            Vector2 at = sim.Player.Position + new Vector2(DetMath.Cos(angle), DetMath.Sin(angle)) * distance;
            (int x, int y) = Map.TileOf(at);
            if (sim.Map[x, y] == Tile.Cable || !sim.Player.Field.Reaches(x, y) || sim.TeamSpawnBlocked(at)) continue;
            if (popup) sim.Effect(EffectKind.Warning, at, at, 7, sim.Combat.PopupWarning);
            Spawning.At(sim, at, Spawning.Make(sim, type, elite, miniboss, group: group) with { Poor = poor });
            return;
        }
    }

    /// <summary>
    /// Normal brings the map's first boss, Desafio the second, Hardcore both. They come after the wait of the map (<see cref="EntranceSystem"/>),
    /// or at once when it has none.
    /// </summary>
    public static void CallBoss(Simulation sim, Vector2 at, bool now = false)
    {
        sim.BossCalled = true;
        MapDef map = sim.Area;
        DifficultyDef d = sim.Foes;
        sim.BossMoment = FinaleSystem.Moment(sim, sim.Time - sim.WaitedForBoss);
        now |= map.EntranceSeconds <= 0;
        if (now) sim.Messages.Add("bossComing");
        else sim.Entrance = new Entrance(map.Entrance, at, map.EntranceSeconds);
        var coming = new List<string>();
        if (d.Boss1 != 0) coming.Add(map.Boss1);
        if (d.Boss2 != 0) coming.Add(map.Boss2);
        // One more for each pirate tower, taking turns among those of the difficulty.
        int own = coming.Count;
        for (int i = 0; i < sim.Pirated && own > 0; i++) coming.Add(coming[i % own]);
        for (int i = 0; i < coming.Count; i++)
        {
            float a = MathF.PI + i * MathF.Tau / coming.Count, far = coming.Count == 1 ? 0 : 36 + 6 * (coming.Count - 2);
            Call(coming[i], new Vector2(DetMath.Cos(a), DetMath.Sin(a)) * far);
        }

        void Call(string id, Vector2 offset)
        {
            int type = sim.Content.EnemyIndex(id);
            Vector2 where = coming.Count > 2 && sim.Map.Solid(at + offset) ? at : at + offset;
            sim.BossesLeft++;
            if (now) sim.Bosses.Add(sim.World.Create(new Position { Value = where }, new PreviousPosition { Value = where }, Spawning.Make(sim, type)));
            else sim.Entrance!.Bosses.Add(new Coming(type, where, map.EntranceSeconds + sim.Entrance.Bosses.Count * sim.Combat.BossEntranceGap));
        }
    }
}
