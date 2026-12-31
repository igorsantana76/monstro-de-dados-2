using System.Numerics;
using Game.Core.Systems;

namespace Game.Core;

/// <summary>
/// The busiest moment of a run, on demand and without end: the same crowd, bosses and powers for as long as it is needed. It is what the
/// graphics are tried on. Nobody plays it, nothing in it is kept, and the hero cannot fall.
/// </summary>
public sealed class LoadScene : IDisposable
{
    private const float Near = 30, Far = 170, UltEvery = 4;
    private const int PowerLevel = 6;
    private readonly int _crowd;
    private readonly float _health;
    private readonly int[] _kinds;
    private int _next;

    public Simulation Sim { get; }
    /// <summary>How many enemies the scene tries to keep alive.</summary>
    public int Crowd => _crowd;
    /// <summary>Life multiplier of the enemies that Fill brings.</summary>
    public float Health => _health;

    public LoadScene(Content content, MonsterDef monster, int? enemies = null, float health = 1, Workers? workers = null, int? minSeparationEnemies = null, int? map = null)
    {
        Graphics g = content.Graphics;
        _crowd = Math.Max(0, enemies ?? g.TrialEnemies);
        _health = MathF.Max(0.01f, health);
        Sim = new Simulation(content, monster, seed: 7, map: map ?? g.TrialMap - 1, difficulty: content.Difficulties.Length - 1, workers: workers, minSeparationEnemies: minSeparationEnemies) { Immortal = true };
        _kinds = [.. Sim.Area.Enemies.Select(content.EnemyIndex)];
        // Late enough for enemies that do not fall at the first blow, with no wave or final swarm on the way.
        Sim.CheatSkipTime(Sim.RunLength * 0.6f);
        Sim.FormatStart = float.MaxValue;
        foreach (PowerDef power in content.Powers)
        {
            if (Sim.Player.Powers.Count >= g.TrialPowers) break;
            if (Sim.Player.Powers.All(p => p.Def != power)) Sim.Player.Powers.Add(new PowerSlot { Def = power });
        }
        foreach (PowerSlot slot in Sim.Player.Powers)
        {
            slot.Level = PowerLevel;
            slot.Gain("damage", 1);
            slot.Gain("count", 1);
        }
        Sim.CheatUlt();
        Sim.CheatBoss();
        Sim.Commands.Playback(Sim.World);
        Fill();
    }

    /// <summary>One step of the simulation, with the hero walking in a circle.</summary>
    public void Step()
    {
        float turn = Sim.StepCount * Simulation.StepSeconds * 0.8f;
        bool ult = Sim.StepCount % (int)(UltEvery / Simulation.StepSeconds) == 0;
        if (ult) Sim.Player.UltCooldown = 0;
        Sim.Step(new InputSnapshot { Move = new Vector2(DetMath.Cos(turn), DetMath.Sin(turn)), Ult = ult });
        // No cards: they would stop everything.
        (Sim.Player.Xp, Sim.Player.PendingLevels, Sim.Decision) = (0, 0, null);
        Sim.Messages.Clear();
        Fill();
    }

    /// <summary>Whoever falls is replaced at once, around the hero and not out of sight, where runs bring them in.</summary>
    private void Fill()
    {
        for (int missing = _crowd - Sim.World.CountEntities(in GridSystem.Enemies); missing > 0; missing--)
        {
            float angle = Sim.Rng.Range(0, MathF.Tau), distance = Sim.Rng.Range(Near, Far);
            Vector2 at = Sim.Player.Position + new Vector2(DetMath.Cos(angle), DetMath.Sin(angle)) * distance;
            if (Sim.Map.Solid(at)) continue; // tried again in the next step
            int kind = _kinds[_next++ % _kinds.Length];
            Enemy enemy = Spawning.Make(Sim, kind, elite: _next % 12 == 0);
            if (_health != 1f) enemy.Hp = enemy.MaxHp = enemy.MaxHp * _health;
            Spawning.At(Sim, at, enemy);
        }
        Sim.Commands.Playback(Sim.World);
    }

    public void Dispose() => Sim.Dispose();
}
