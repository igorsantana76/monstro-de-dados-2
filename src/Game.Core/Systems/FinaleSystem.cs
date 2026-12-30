using System.Numerics;
using Arch.Core;

namespace Game.Core.Systems;

/// <summary>
/// The end of the clock. A boss that nobody called comes with every miniboss of the map while the inner walls fall;
/// with a boss called or here, survival simply begins. Asked for by Igor; the numbers are in <c>finale.json</c>.
/// </summary>
public static class FinaleSystem
{
    /// <summary>How much the life of a boss is worth when it is called at this moment of the map's clock.</summary>
    public static float Moment(Simulation sim, float clock)
    {
        Finale f = sim.Content.Finale;
        int steps = Math.Max(1, (int)(sim.RunLength / f.BossMomentStep));
        int done = Math.Clamp((int)((clock + 0.001f) / f.BossMomentStep), 0, steps);
        return f.BossMomentStart + (f.BossMomentEnd - f.BossMomentStart) * done / steps;
    }

    /// <summary>A value of the trip in course: the lists of <c>finale.json</c> have one for each.</summary>
    public static float Trip(Simulation sim, float[] values) => values[Math.Clamp(sim.Travels - 1, 0, values.Length - 1)];

    /// <summary>Strength over Easy after a trip: from the value of the arrival down to the last one.</summary>
    public static float Fade(Simulation sim, float[] from, float[] to)
    {
        if (sim.Travels == 0) return 1;
        float a = Trip(sim, from), k = MathF.Min(1, sim.MapClock / MathF.Max(1, sim.Content.Finale.TravelFadeSeconds));
        return a * DetMath.Pow(Trip(sim, to) / a, k);
    }

    public static void Run(Simulation sim)
    {
        if (sim.Surviving || sim.BossDefeated) return;
        float clock = sim.Time - sim.WaitedForBoss, warning = sim.Content.Finale.SiegeWarningSeconds;
        if (!sim.BossCalled && warning > 0 && clock >= sim.RunLength - warning && clock - Simulation.StepSeconds < sim.RunLength - warning)
            sim.Messages.Add("siegeSoon");
        if (clock < sim.RunLength) return;
        bool siege = !sim.BossCalled;
        if (siege) Siege(sim);
        sim.Survive(keepBoss: true);
        // Said last, so that it is the one read.
        if (siege) sim.Messages.Add("siege");
    }

    private static void Siege(Simulation sim)
    {
        Finale rules = sim.Content.Finale;
        sim.Shatter();
        sim.UseAny();
        float side = sim.SpawnRng.Range(0, MathF.Tau);
        SpawnSystem.CallBoss(sim, WaveSystem.Place(sim, side, sim.Combat.BossEntranceSafe + 30), now: true);
        foreach (Entity boss in sim.Bosses)
        {
            ref Enemy e = ref sim.World.Get<Enemy>(boss);
            e.Hp = e.MaxHp = e.MaxHp * rules.SiegeBossHp;
        }

        // Every captain of the map's events, each once, and one of the hordes' minibosses, all as one group.
        var types = new List<(int Type, float HpMul, bool Poor)>();
        var seen = new HashSet<string>();
        foreach (WaveDef wave in sim.Content.Waves)
        {
            if (wave.Map != sim.Area.Id) continue;
            string[] captains = WaveSystem.Captains(sim, wave);
            for (int i = 0; i < captains.Length; i++)
            {
                if (!seen.Add(captains[i])) continue;
                types.Add((sim.Content.EnemyIndex(captains[i]), wave.CaptainHp, i >= wave.Chests));
            }
        }
        types.Add((sim.Content.EnemyIndex(sim.Area.Miniboss), 1f, false));
        var coming = new List<Enemy>();
        foreach ((int type, float hpMul, bool poor) in types)
        {
            Enemy e = Spawning.Make(sim, type, miniboss: true, group: types.Count);
            e.Hp = e.MaxHp = e.MaxHp * hpMul;
            e.Poor = poor;
            coming.Add(e);
        }
        for (int i = 0; i < coming.Count; i++)
            WaveSystem.Bring(sim, coming[i], side + (i + 0.5f) * MathF.Tau / coming.Count, rules.SiegeDistance);
    }
}
